using CRMOzem.Core.Models;
using CRMOzem.Core.Yetki;
using CRMOzem.DataAccess.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace CRMOzem.DataAccess.Seeders
{
    /// <summary>
    /// Rol → sayfa yetki tablosunun varsayılanlarını yazar — her sayfa için
    /// YALNIZCA BİR KEZ (ilk kurulumda hepsi, sonra katalog'a yeni eklenenler).
    /// Yönetici'nin kaldırdığı işaretler geri gelmez. Hangi sayfanın tohumlandığı
    /// ozem.YetkiTohumlari tablosunda tutulur.
    ///
    /// Her sayfa varsayılan rollerine ek olarak Yönetici rolüne de açılır
    /// (Yönetici bugüne kadar her şeyi görüyordu — ilk durumda değişiklik yok).
    /// </summary>
    public static class YetkiSeeder
    {
        public static async Task SeedAsync(IServiceProvider services)
        {
            var db = services.GetRequiredService<ApplicationDbContext>();

            var roller = await db.Roles.Select(r => new { r.Id, r.Name }).ToListAsync();
            var idByName = roller.Where(r => r.Name != null)
                                 .ToDictionary(r => r.Name!, r => r.Id, StringComparer.OrdinalIgnoreCase);
            if (!idByName.TryGetValue(SayfaKatalogu.YoneticiRolu, out var yoneticiId)) return;

            var tohumlu = (await db.YetkiTohumlari.Select(t => t.SayfaAnahtari).ToListAsync())
                          .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var mevcut = (await db.RolSayfaYetkileri.Select(y => new { y.RoleId, y.SayfaAnahtari }).ToListAsync())
                         .Select(x => x.RoleId + "|" + x.SayfaAnahtari).ToHashSet(StringComparer.OrdinalIgnoreCase);

            // Önceki sürümden yükseltme (tohum tablosu boş ama yetki satırları var):
            // tabloda geçen sayfalar zaten tohumlanmıştır. O sürümde Yönetici her şeyi
            // görüyordu; aynısı sürsün diye bu sayfalar Yönetici rolüne de açılır.
            if (tohumlu.Count == 0 && mevcut.Count > 0)
            {
                var eskiSayfalar = await db.RolSayfaYetkileri.Select(y => y.SayfaAnahtari).Distinct().ToListAsync();
                foreach (var a in eskiSayfalar.Concat(EskiSurumSayfalari).Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    tohumlu.Add(a);
                    db.YetkiTohumlari.Add(new YetkiTohumu { SayfaAnahtari = a });
                    if (SayfaKatalogu.Bul(a) != null && mevcut.Add(yoneticiId + "|" + a))
                        db.RolSayfaYetkileri.Add(new RolSayfaYetkisi { RoleId = yoneticiId, SayfaAnahtari = a });
                }
            }

            foreach (var sayfa in SayfaKatalogu.Sayfalar)
            {
                if (tohumlu.Contains(sayfa.Anahtar)) continue;

                foreach (var rol in sayfa.VarsayilanRoller.Append(SayfaKatalogu.YoneticiRolu).Distinct())
                    if (idByName.TryGetValue(rol, out var roleId) && mevcut.Add(roleId + "|" + sayfa.Anahtar))
                        db.RolSayfaYetkileri.Add(new RolSayfaYetkisi { RoleId = roleId, SayfaAnahtari = sayfa.Anahtar });

                db.YetkiTohumlari.Add(new YetkiTohumu { SayfaAnahtari = sayfa.Anahtar });
            }

            // Yönetici'nin kilitli sayfaları (kullanıcı ve yetki yönetimi) her zaman yerinde
            foreach (var k in SayfaKatalogu.YoneticiKilitliSayfalar)
                if (mevcut.Add(yoneticiId + "|" + k))
                    db.RolSayfaYetkileri.Add(new RolSayfaYetkisi { RoleId = yoneticiId, SayfaAnahtari = k });

            await db.SaveChangesAsync();
        }

        /// <summary>İlk yetki sürümünün (v1) katalogundaki sayfalar — o sürüm hiç işaret tutmuyordu.</summary>
        private static readonly string[] EskiSurumSayfalari =
        {
            "kisisel.anasayfa", "kisisel.masraf", "kisisel.izin", "kisisel.ekipizin", "kisisel.egitim",
            "lojistik.dashboard", "lojistik.dogrulama", "lojistik.stokoneri", "lojistik.rapor", "lojistik.eslesme",
            "istatistik.dashboard", "istatistik.takip", "istatistik.kullanim", "istatistik.kullanimtoplu",
            "istatistik.gonderim", "istatistik.gonderimtoplu", "istatistik.test", "istatistik.hastane",
            "istatistik.birim", "istatistik.testset", "istatistik.rapor",
            "kota.dashboard", "kota.kota", "kota.tedarikci", "fiyat.birimfiyat", "ihale.ihale",
            "muhasebe.cari", "muhasebe.fatura", "muhasebe.masraf", "evrak.evrak", "ik.izin", "ik.egitim",
            "it.envanter"
        };
    }
}
