using CRMOzem.Business.Helpers;
using CRMOzem.Business.Interfaces;
using CRMOzem.Core.Models;
using CRMOzem.Core.ViewModels;
using CRMOzem.DataAccess.Context;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace CRMOzem.Business.Services
{
    public class MasrafYonetimService : IMasrafYonetimService
    {
        private static readonly CultureInfo TR = CultureInfo.GetCultureInfo("tr-TR");
        private readonly ApplicationDbContext _db;

        public MasrafYonetimService(ApplicationDbContext db) => _db = db;

        // ═════════════════════════════════════════════════════════════
        //  Kategoriler
        // ═════════════════════════════════════════════════════════════

        public async Task<List<MkKategoriVm>> KategoriAgaciAsync(CancellationToken ct = default)
        {
            await MasrafKategoriDeposu.StandartYukleAsync(_db, ct);
            var tumu = await _db.MasrafKategorileri.AsNoTracking().ToListAsync(ct);
            var kullanim = (await _db.ExpenseDetails.AsNoTracking()
                    .Where(d => d.KategoriId != null)
                    .Select(d => new { Id = d.KategoriId!.Value, d.Amount })
                    .ToListAsync(ct))
                .GroupBy(x => x.Id)
                .ToDictionary(g => g.Key, g => (Adet: g.Count(), Tutar: g.Sum(x => x.Amount)));

            MkKategoriVm Vm(MasrafKategori k, MasrafKategori? ust) => new()
            {
                Id = k.Id, Ad = k.Ad, UstKategoriId = k.UstKategoriId, Sira = k.Sira, Aktif = k.Aktif, Aciklama = k.Aciklama,
                TamAd = ust != null ? ust.Ad + " › " + k.Ad : k.Ad,
                KullanimSayisi = kullanim.TryGetValue(k.Id, out var u) ? u.Adet : 0,
                KullanimTutari = kullanim.TryGetValue(k.Id, out var u2) ? u2.Tutar : 0
            };

            return tumu.Where(k => k.UstKategoriId == null)
                .OrderBy(k => k.Sira).ThenBy(k => k.Ad, StringComparer.Create(TR, true))
                .Select(ana =>
                {
                    var vm = Vm(ana, null);
                    vm.Altlar = tumu.Where(k => k.UstKategoriId == ana.Id)
                        .OrderBy(k => k.Sira).ThenBy(k => k.Ad, StringComparer.Create(TR, true))
                        .Select(a => Vm(a, ana)).ToList();
                    vm.KullanimSayisi += vm.Altlar.Sum(a => a.KullanimSayisi);
                    vm.KullanimTutari += vm.Altlar.Sum(a => a.KullanimTutari);
                    return vm;
                }).ToList();
        }

        public Task<List<MkSecenekVm>> SeceneklerAsync(CancellationToken ct = default)
            => MasrafKategoriDeposu.SeceneklerAsync(_db, ct);

        public async Task<string?> KategoriKaydetAsync(MkKaydetVm vm, CancellationToken ct = default)
        {
            var ad = (vm.Ad ?? "").Trim();
            if (ad.Length == 0) return "Kategori adı boş olamaz.";
            if (ad.Length > 100) return "Kategori adı en fazla 100 karakter olabilir.";
            if (ad.Contains('›')) return "Kategori adında › işareti kullanılamaz.";

            if (vm.UstKategoriId.HasValue)
            {
                var ust = await _db.MasrafKategorileri.FirstOrDefaultAsync(k => k.Id == vm.UstKategoriId.Value, ct);
                if (ust == null) return "Ana kategori bulunamadı.";
                if (ust.UstKategoriId != null) return "Kategoriler en fazla iki seviye olabilir.";
                if (vm.Id == ust.Id) return "Kategori kendi altına taşınamaz.";
                // Altı olmayan, doğrudan kullanılmış bir ana kategoriye alt eklenirse eski kayıtlar ana kategoride kalır
            }

            var ayni = await _db.MasrafKategorileri.AnyAsync(k => k.Id != (vm.Id ?? 0) && k.UstKategoriId == vm.UstKategoriId && k.Ad == ad, ct);
            if (ayni) return $"\"{ad}\" adında bir kategori bu seviyede zaten var.";

            MasrafKategori kayit;
            if (vm.Id is > 0)
            {
                kayit = await _db.MasrafKategorileri.Include(k => k.AltKategoriler).FirstOrDefaultAsync(k => k.Id == vm.Id.Value, ct)
                        ?? throw new InvalidOperationException("Kategori bulunamadı.");
                if (vm.UstKategoriId.HasValue && kayit.AltKategoriler.Count > 0)
                    return "Alt kategorisi olan bir kategori başka bir kategorinin altına taşınamaz.";
                var adDegisti = kayit.Ad != ad || kayit.UstKategoriId != vm.UstKategoriId;
                kayit.Ad = ad;
                kayit.UstKategoriId = vm.UstKategoriId;
                kayit.Aciklama = string.IsNullOrWhiteSpace(vm.Aciklama) ? null : vm.Aciklama.Trim();
                kayit.Aktif = vm.Aktif;
                await _db.SaveChangesAsync(ct);
                if (adDegisti) await GorunenAdlariYenileAsync(kayit.Id, ct);
            }
            else
            {
                var sira = await _db.MasrafKategorileri.Where(k => k.UstKategoriId == vm.UstKategoriId).Select(k => (int?)k.Sira).MaxAsync(ct) ?? 0;
                kayit = new MasrafKategori
                {
                    Ad = ad, UstKategoriId = vm.UstKategoriId, Sira = sira + 1, Aktif = vm.Aktif,
                    Aciklama = string.IsNullOrWhiteSpace(vm.Aciklama) ? null : vm.Aciklama.Trim()
                };
                _db.MasrafKategorileri.Add(kayit);
                await _db.SaveChangesAsync(ct);
            }
            return null;
        }

        /// <summary>Kategori adı değişince masraflardaki görünen adı (Category) günceller.</summary>
        private async Task GorunenAdlariYenileAsync(int kategoriId, CancellationToken ct)
        {
            var etkilenen = await _db.MasrafKategorileri.AsNoTracking()
                .Where(k => k.Id == kategoriId || k.UstKategoriId == kategoriId)
                .Select(k => new { k.Id, k.Ad, UstAd = k.UstKategori != null ? k.UstKategori.Ad : null })
                .ToListAsync(ct);
            foreach (var k in etkilenen)
            {
                var tamAd = k.UstAd != null ? k.UstAd + " › " + k.Ad : k.Ad;
                var masraflar = await _db.ExpenseDetails.Where(d => d.KategoriId == k.Id && d.Category != tamAd).ToListAsync(ct);
                foreach (var m in masraflar) m.Category = tamAd;
            }
            await _db.SaveChangesAsync(ct);
        }

        public async Task<string?> KategoriSilAsync(int id, CancellationToken ct = default)
        {
            var k = await _db.MasrafKategorileri.Include(x => x.AltKategoriler).FirstOrDefaultAsync(x => x.Id == id, ct);
            if (k == null) return "Kategori bulunamadı.";
            if (k.AltKategoriler.Count > 0) return "Önce alt kategorilerini silin ya da pasife alın.";
            if (await _db.ExpenseDetails.AnyAsync(d => d.KategoriId == id, ct))
                return $"\"{k.Ad}\" masraflarda kullanılıyor; silmek yerine pasife alın (eski kayıtlar korunur, yeni girişte görünmez).";
            _db.MasrafKategorileri.Remove(k);
            await _db.SaveChangesAsync(ct);
            return null;
        }

        public async Task KategoriTasiAsync(int id, int yon, CancellationToken ct = default)
        {
            var k = await _db.MasrafKategorileri.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (k == null) return;
            var kardesler = await _db.MasrafKategorileri.Where(x => x.UstKategoriId == k.UstKategoriId)
                .OrderBy(x => x.Sira).ThenBy(x => x.Ad).ToListAsync(ct);
            var i = kardesler.FindIndex(x => x.Id == id);
            var j = i + Math.Sign(yon);
            if (j < 0 || j >= kardesler.Count) return;
            (kardesler[i], kardesler[j]) = (kardesler[j], kardesler[i]);
            for (var n = 0; n < kardesler.Count; n++) kardesler[n].Sira = n + 1;
            await _db.SaveChangesAsync(ct);
        }

        // ═════════════════════════════════════════════════════════════
        //  Eski kayıtları sınıflandırma
        // ═════════════════════════════════════════════════════════════

        public async Task<MsSayfaVm> SiniflandirmaAsync(string? guven, string? ara, CancellationToken ct = default)
        {
            var secenekler = await MasrafKategoriDeposu.SeceneklerAsync(_db, ct);
            var hedefId = secenekler.ToDictionary(s => s.TamAd, s => s.Id);

            var kalemler = await _db.ExpenseDetails.AsNoTracking()
                .Where(d => d.KategoriId == null)
                .Select(d => new
                {
                    d.Id, d.Date, d.Category, d.Description, d.Amount,
                    Kullanici = d.Report.User != null ? d.Report.User.FullName : ""
                })
                .ToListAsync(ct);

            var vm = new MsSayfaVm
            {
                ToplamKalem = await _db.ExpenseDetails.CountAsync(ct),
                Siniflandirilmamis = kalemler.Count,
                SiniflandirilmamisTutar = kalemler.Sum(k => k.Amount),
                Guven = string.IsNullOrWhiteSpace(guven) ? null : guven,
                Ara = string.IsNullOrWhiteSpace(ara) ? null : ara.Trim(),
                Secenekler = secenekler
            };

            var oneriler = kalemler.Select(k => new { K = k, O = MasrafSiniflandirici.Siniflandir(k.Category, k.Description) }).ToList();
            vm.GuvenSayilari = oneriler.GroupBy(x => x.O.Guven).ToDictionary(g => g.Key, g => g.Count());

            var q = MasrafSiniflandirici.Sadelestir(vm.Ara);
            var gruplar = oneriler
                .Where(x => vm.Guven == null || x.O.Guven == vm.Guven)
                .Where(x => q.Length == 0
                         || MasrafSiniflandirici.Sadelestir(x.K.Category).Contains(q)
                         || MasrafSiniflandirici.Sadelestir(x.K.Description).Contains(q)
                         || MasrafSiniflandirici.Sadelestir(x.O.Hedef).Contains(q))
                .GroupBy(x => (Eski: MasrafSiniflandirici.Sadelestir(x.K.Category), x.O.Hedef, x.O.Guven))
                .Select(g =>
                {
                    var yazimlar = g.Select(x => (x.K.Category ?? "").Trim()).GroupBy(x => x).OrderByDescending(x => x.Count()).Select(x => x.Key).ToList();
                    // Grubun güveni: en sık görülen; neden: en sık görülen
                    var enSik = g.GroupBy(x => (x.O.Guven, x.O.Neden)).OrderByDescending(x => x.Count()).First().Key;
                    return new MsGrupVm
                    {
                        Anahtar = g.Key.Eski + "|" + g.Key.Hedef + "|" + g.Key.Guven,
                        EskiKategori = yazimlar.FirstOrDefault() is { Length: > 0 } y ? y : "(boş)",
                        Yazimlar = yazimlar,
                        HedefAd = g.Key.Hedef,
                        HedefId = hedefId.TryGetValue(g.Key.Hedef, out var id) ? id : null,
                        Guven = enSik.Guven,
                        Neden = enSik.Neden,
                        Satirlar = g.OrderByDescending(x => x.K.Date).Select(x => new MsSatirVm
                        {
                            Id = x.K.Id, Tarih = x.K.Date, Aciklama = x.K.Description ?? "", Tutar = x.K.Amount, Kullanici = x.K.Kullanici ?? ""
                        }).ToList()
                    };
                })
                .OrderBy(g => g.Guven switch { "yuksek" => 0, "orta" => 1, _ => 2 })
                .ThenByDescending(g => g.Adet)
                .ToList();
            vm.Gruplar = gruplar;
            return vm;
        }

        public async Task<int> SiniflandirmaUygulaAsync(MsUygulaVm vm, CancellationToken ct = default)
        {
            var atama = new Dictionary<int, int>();
            foreach (var g in vm?.Gruplar ?? new())
            {
                if (!g.Secili || g.KategoriId is not > 0) continue;
                foreach (var parca in (g.Idler ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    if (int.TryParse(parca, out var id)) atama[id] = g.KategoriId.Value;
            }
            // İstisnalar grubun seçimini ezer (grup seçili olmasa bile uygulanır)
            foreach (var i in vm?.Istisnalar ?? new())
                if (i.Id > 0 && i.KategoriId is > 0) atama[i.Id] = i.KategoriId.Value;
            if (atama.Count == 0) return 0;

            var gecerli = new Dictionary<int, string>();
            foreach (var kid in atama.Values.Distinct())
                if (await MasrafKategoriDeposu.CozAsync(_db, kid, ct) is { } c) gecerli[kid] = c.TamAd;

            var toplam = 0;
            foreach (var parca in atama.Keys.Chunk(500))
            {
                var ids = parca.ToList();
                var kayitlar = await _db.ExpenseDetails.Where(d => ids.Contains(d.Id) && d.KategoriId == null).ToListAsync(ct);
                foreach (var d in kayitlar)
                {
                    var kid = atama[d.Id];
                    if (!gecerli.TryGetValue(kid, out var tamAd)) continue;
                    d.EskiKategori ??= d.Category?.Length > 128 ? d.Category[..128] : d.Category;
                    d.KategoriId = kid;
                    d.Category = tamAd;
                    toplam++;
                }
                await _db.SaveChangesAsync(ct);
            }
            return toplam;
        }

        // ═════════════════════════════════════════════════════════════
        //  Kart kullanıcıları
        // ═════════════════════════════════════════════════════════════

        public async Task<List<KartKullaniciVm>> KartKullanicilariAsync(CancellationToken ct = default)
        {
            var kullanicilar = await _db.Users.AsNoTracking()
                .Select(u => new { u.Id, u.FullName, u.Email, u.Departman, u.MasrafKartiVar, u.CardNumber, u.BillingCutoffDay, u.IstenCikisTarihi })
                .ToListAsync(ct);
            var yilOnce = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(-11);
            var raporlar = (await _db.ExpenseReports.AsNoTracking()
                    .Select(r => new { r.UserId, r.MonthYear, Toplam = r.ExpenseDetails.Select(d => d.Amount).ToList() })
                    .ToListAsync(ct))
                .GroupBy(r => r.UserId)
                .ToDictionary(g => g.Key, g => (
                    Sayi: g.Count(),
                    Son: g.Where(x => x.Toplam.Count > 0).Select(x => (DateTime?)x.MonthYear).Max(),
                    Yil: g.Where(x => x.MonthYear >= yilOnce).Sum(x => x.Toplam.Sum())));

            static string? Son4(string? kart)
            {
                var rakam = new string((kart ?? "").Where(char.IsDigit).ToArray());
                return rakam.Length >= 4 ? rakam[^4..] : null;
            }

            return kullanicilar.Select(u =>
            {
                raporlar.TryGetValue(u.Id, out var r);
                return new KartKullaniciVm
                {
                    UserId = u.Id,
                    FullName = string.IsNullOrWhiteSpace(u.FullName) ? (u.Email ?? u.Id) : u.FullName,
                    Email = u.Email,
                    Departman = u.Departman,
                    KartVar = u.MasrafKartiVar,
                    KartSon4 = Son4(u.CardNumber),
                    KesimGunu = u.BillingCutoffDay,
                    AktifCalisan = u.IstenCikisTarihi == null || u.IstenCikisTarihi.Value.Date > DateTime.Today,
                    RaporSayisi = r.Sayi,
                    SonMasrafAyi = r.Son,
                    Son12AyToplam = r.Yil
                };
            })
            .OrderByDescending(x => x.KartVar).ThenByDescending(x => x.RaporSayisi > 0).ThenByDescending(x => x.AktifCalisan)
            .ThenBy(x => x.FullName, StringComparer.Create(TR, true))
            .ToList();
        }

        public async Task KartAyarlaAsync(string userId, bool kartVar, int? kesimGunu, CancellationToken ct = default)
        {
            var u = await _db.Users.FirstOrDefaultAsync(x => x.Id == userId, ct) ?? throw new InvalidOperationException("Kullanıcı bulunamadı.");
            u.MasrafKartiVar = kartVar;
            if (kesimGunu is >= 1 and <= 31) u.BillingCutoffDay = kesimGunu.Value;
            await _db.SaveChangesAsync(ct);
        }

        public async Task<int> MasrafGirenleriKartliYapAsync(CancellationToken ct = default)
        {
            var idler = await _db.ExpenseReports.AsNoTracking().Where(r => r.ExpenseDetails.Any()).Select(r => r.UserId).Distinct().ToListAsync(ct);
            var kullanicilar = await _db.Users.Where(u => idler.Contains(u.Id) && !u.MasrafKartiVar).ToListAsync(ct);
            foreach (var u in kullanicilar) u.MasrafKartiVar = true;
            await _db.SaveChangesAsync(ct);
            return kullanicilar.Count;
        }
    }
}
