using CRMOzem.Business.Interfaces;
using CRMOzem.Core.Models;
using CRMOzem.Core.Yetki;
using CRMOzem.DataAccess.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace CRMOzem.Business.Services
{
    /// <summary>
    /// Rol → sayfa yetkilerini okur/yazar. Kullanıcının rolleri her istekte
    /// oturum çerezinden değil VERİTABANINDAN okunur (1 dk önbellek): Yönetici
    /// bir kişiye rol verdiğinde ya da bir sayfanın işaretini kaldırdığında,
    /// kişinin yeniden giriş yapmasına gerek kalmadan etkisi görülür.
    /// </summary>
    public class YetkiService : IYetkiService
    {
        private static long _surum;   // değişiklikte artar → önbellek anahtarları eskir
        private static readonly TimeSpan Sure = TimeSpan.FromMinutes(1);

        private readonly ApplicationDbContext _db;
        private readonly IMemoryCache _cache;

        public YetkiService(ApplicationDbContext db, IMemoryCache cache)
        {
            _db = db;
            _cache = cache;
        }

        public void Gecersizlestir() => Interlocked.Increment(ref _surum);

        private static string Anahtar(string ad) => $"yetki:{Interlocked.Read(ref _surum)}:{ad}";

        public async Task<KullaniciYetkisi> KullaniciAsync(string? userId, CancellationToken ct = default)
        {
            if (string.IsNullOrEmpty(userId)) return KullaniciYetkisi.Bos;

            var key = Anahtar("u:" + userId);
            if (_cache.TryGetValue(key, out KullaniciYetkisi? hazir) && hazir != null) return hazir;

            var roller = await (from ur in _db.UserRoles.AsNoTracking()
                                join r in _db.Roles.AsNoTracking() on ur.RoleId equals r.Id
                                where ur.UserId == userId
                                select new { r.Id, r.Name }).ToListAsync(ct);

            var yonetici = roller.Any(r => r.Name == SayfaKatalogu.YoneticiRolu);

            HashSet<string> sayfalar;
            if (roller.Count == 0)
                sayfalar = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            else
            {
                var ids = roller.Select(r => r.Id).ToList();
                sayfalar = (await _db.RolSayfaYetkileri.AsNoTracking()
                        .Where(y => ids.Contains(y.RoleId))
                        .Select(y => y.SayfaAnahtari)
                        .ToListAsync(ct))
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
            }

            // Kişiye özel ayarlar rolden geleni ezer
            var ozel = await _db.KullaniciSayfaYetkileri.AsNoTracking()
                .Where(k => k.UserId == userId)
                .Select(k => new { k.SayfaAnahtari, k.Izin }).ToListAsync(ct);
            foreach (var o in ozel)
            {
                if (o.Izin) sayfalar.Add(o.SayfaAnahtari);
                else sayfalar.Remove(o.SayfaAnahtari);
            }

            // Yönetici rolündeki kişi kullanıcı ve yetki yönetimini her zaman açar
            if (yonetici)
                foreach (var k in SayfaKatalogu.YoneticiKilitliSayfalar) sayfalar.Add(k);

            var sonuc = new KullaniciYetkisi(
                roller.Select(r => r.Name ?? "").Where(n => n.Length > 0).OrderBy(n => n).ToList(),
                sayfalar, yonetici);

            _cache.Set(key, sonuc, Sure);
            return sonuc;
        }

        public async Task<Dictionary<string, HashSet<string>>> MatrisAsync(CancellationToken ct = default)
        {
            var satirlar = await _db.RolSayfaYetkileri.AsNoTracking()
                .Select(y => new { y.RoleId, y.SayfaAnahtari })
                .ToListAsync(ct);

            return satirlar
                .GroupBy(s => s.RoleId)
                .ToDictionary(g => g.Key,
                              g => g.Select(x => x.SayfaAnahtari).ToHashSet(StringComparer.OrdinalIgnoreCase));
        }

        public Task RolSayfalariniKaydetAsync(string roleId, IEnumerable<string> sayfaAnahtarlari, CancellationToken ct = default)
            => MatrisKaydetAsync(new Dictionary<string, HashSet<string>>
            {
                [roleId] = sayfaAnahtarlari.ToHashSet(StringComparer.OrdinalIgnoreCase)
            }, ct);

        public async Task MatrisKaydetAsync(IDictionary<string, HashSet<string>> rolSayfalari, CancellationToken ct = default)
        {
            var gecerli = SayfaKatalogu.Sayfalar.Select(s => s.Anahtar).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var roleIds = rolSayfalari.Keys.ToList();

            var mevcut = await _db.RolSayfaYetkileri
                .Where(y => roleIds.Contains(y.RoleId))
                .ToListAsync(ct);

            var yoneticiId = await _db.Roles.Where(r => r.Name == SayfaKatalogu.YoneticiRolu).Select(r => r.Id).FirstOrDefaultAsync(ct);

            foreach (var (roleId, istenen) in rolSayfalari)
            {
                var hedef = istenen.Where(gecerli.Contains).ToHashSet(StringComparer.OrdinalIgnoreCase);
                if (roleId == yoneticiId)
                    foreach (var k in SayfaKatalogu.YoneticiKilitliSayfalar) hedef.Add(k);
                var rolunki = mevcut.Where(y => y.RoleId == roleId).ToList();

                // Katalogda artık olmayan eski anahtarlar da temizlenir
                _db.RolSayfaYetkileri.RemoveRange(rolunki.Where(y => !hedef.Contains(y.SayfaAnahtari)));

                var olan = rolunki.Select(y => y.SayfaAnahtari).ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach (var a in hedef.Where(a => !olan.Contains(a)))
                    _db.RolSayfaYetkileri.Add(new RolSayfaYetkisi { RoleId = roleId, SayfaAnahtari = a });
            }

            await _db.SaveChangesAsync(ct);
            Gecersizlestir();
        }

        public async Task<Dictionary<string, bool>> KullaniciOzelAsync(string userId, CancellationToken ct = default) =>
            (await _db.KullaniciSayfaYetkileri.AsNoTracking().Where(k => k.UserId == userId)
                .Select(k => new { k.SayfaAnahtari, k.Izin }).ToListAsync(ct))
            .ToDictionary(k => k.SayfaAnahtari, k => k.Izin, StringComparer.OrdinalIgnoreCase);

        public async Task KullaniciOzelKaydetAsync(string userId, IDictionary<string, bool> ayarlar, CancellationToken ct = default)
        {
            var gecerli = SayfaKatalogu.Sayfalar.Select(s => s.Anahtar).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var mevcut = await _db.KullaniciSayfaYetkileri.Where(k => k.UserId == userId).ToListAsync(ct);

            foreach (var m in mevcut)
            {
                if (ayarlar.TryGetValue(m.SayfaAnahtari, out var izin) && gecerli.Contains(m.SayfaAnahtari)) m.Izin = izin;
                else _db.KullaniciSayfaYetkileri.Remove(m);
            }
            var olan = mevcut.Select(m => m.SayfaAnahtari).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var (anahtar, izin) in ayarlar)
                if (gecerli.Contains(anahtar) && !olan.Contains(anahtar))
                    _db.KullaniciSayfaYetkileri.Add(new KullaniciSayfaYetkisi { UserId = userId, SayfaAnahtari = anahtar, Izin = izin });

            await _db.SaveChangesAsync(ct);
            Gecersizlestir();
        }

        public async Task<Dictionary<string, (int Acik, int Kapali)>> KullaniciOzelSayilariAsync(CancellationToken ct = default) =>
            (await _db.KullaniciSayfaYetkileri.AsNoTracking()
                .GroupBy(k => k.UserId)
                .Select(g => new { g.Key, A = g.Count(x => x.Izin), K = g.Count(x => !x.Izin) })
                .ToListAsync(ct))
            .ToDictionary(x => x.Key, x => (x.A, x.K));

        public async Task<string> GirisAdresiAsync(string userId, CancellationToken ct = default)
        {
            var y = await KullaniciAsync(userId, ct);
            // Genel Bakış açık olan (Yönetici, patron, koordinatör…) oradan başlar
            if (y.Acik(SayfaKatalogu.GenelBakisSayfasi)) return "/Admin/Admin/Index";

            foreach (var (rol, sayfa) in SayfaKatalogu.GirisSirasi)
                if (y.Roller.Contains(rol) && y.Acik(sayfa))
                    return Adres(SayfaKatalogu.Bul(sayfa)?.AnaBaglanti);

            var ilk = SayfaKatalogu.Sayfalar.FirstOrDefault(s => y.Acik(s.Anahtar) && !s.YalnizSupervizor);
            return ilk != null ? Adres(ilk.AnaBaglanti) : "/Account/AccessDenied";
        }

        public static string Adres(SayfaBaglantisi? b)
        {
            if (b == null) return "/";
            return string.IsNullOrEmpty(b.Area)
                ? $"/{b.Controller}/{b.Action}"
                : $"/{b.Area}/{b.Controller}/{b.Action}";
        }
    }
}
