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
    /// <summary>
    /// Girilen aylık istatistikten kullanım raporu. Gönderim ve stok kullanılmaz.
    /// Gruptaki bir ürüne girilmiş eski kayıtlar ana teste (test grubuna) sayılır.
    /// DI kaydı gerektirmez: <c>new KullanimRaporService(db)</c>.
    /// </summary>
    public class KullanimRaporService
    {
        public const int EnFazlaAy = 24;
        private static readonly CultureInfo TR = CultureInfo.GetCultureInfo("tr-TR");
        private readonly ApplicationDbContext _db;

        public KullanimRaporService(ApplicationDbContext db) => _db = db;

        public async Task<KullanimRaporVm> HesaplaAsync(int? hastaneId, int? testId, DateTime? baslangic, DateTime? bitis,
                                                         string? gorunum, CancellationToken ct = default)
        {
            var buAy = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            var bit = Ay(bitis) ?? buAy.AddMonths(-1);
            var bas = Ay(baslangic) ?? bit.AddMonths(-11);
            if (bas > bit) (bas, bit) = (bit, bas);

            var vm = new KullanimRaporVm
            {
                HastaneID = hastaneId > 0 ? hastaneId : null,
                TestID = testId > 0 ? testId : null,
                Gorunum = gorunum == "hastane" ? "hastane" : "test"
            };
            var aySayisi = (bit.Year - bas.Year) * 12 + bit.Month - bas.Month + 1;
            if (aySayisi > EnFazlaAy) { bas = bit.AddMonths(-(EnFazlaAy - 1)); aySayisi = EnFazlaAy; vm.Kirpildi = true; }
            vm.Baslangic = bas;
            vm.Bitis = bit;
            vm.Aylar = Enumerable.Range(0, aySayisi).Select(i => bas.AddMonths(i)).ToList();

            var testler = await _db.Tests.AsNoTracking()
                .Select(t => new { t.TestID, t.TestName, t.AnaTestID, t.Kategori })
                .ToListAsync(ct);
            var byId = testler.ToDictionary(t => t.TestID);
            int Ana(int id) => byId.TryGetValue(id, out var t) && t.AnaTestID.HasValue && byId.ContainsKey(t.AnaTestID.Value) ? t.AnaTestID.Value : id;

            var hastaneler = await _db.Hospitals.AsNoTracking()
                .Select(h => new { h.HospitalID, h.HospitalName, h.Aktif })
                .ToListAsync(ct);
            var hastaneAd = hastaneler.ToDictionary(h => h.HospitalID, h => h.HospitalName);

            var sonAyHaric = bit.AddMonths(1);
            var q = _db.MonthlyStatistics.AsNoTracking().Where(m => m.Month >= bas && m.Month < sonAyHaric);
            if (vm.HastaneID.HasValue) q = q.Where(m => m.HospitalID == vm.HastaneID.Value);
            var kayitlar = (await q.Select(m => new { m.HospitalID, m.TestID, m.Month, m.TestCount }).ToListAsync(ct))
                .Select(m => new { m.HospitalID, TestID = Ana(m.TestID), Ay = (m.Month.Year - bas.Year) * 12 + m.Month.Month - bas.Month, m.TestCount })
                .Where(m => m.Ay >= 0 && m.Ay < aySayisi)
                .ToList();

            if (vm.TestID.HasValue)
            {
                var ana = Ana(vm.TestID.Value);
                vm.TestID = ana;
                kayitlar = kayitlar.Where(k => k.TestID == ana).ToList();
            }

            vm.HastaneAdi = vm.HastaneID.HasValue && hastaneAd.TryGetValue(vm.HastaneID.Value, out var ha) ? ha : null;
            vm.TestAdi = vm.TestID.HasValue && byId.TryGetValue(vm.TestID.Value, out var ta) ? ta.TestName : null;
            vm.HastaneSayisi = kayitlar.Select(k => k.HospitalID).Distinct().Count();

            if (vm.Gorunum == "hastane")
            {
                vm.Satirlar = kayitlar.GroupBy(k => k.HospitalID).Select(g => new KrSatir
                {
                    Id = g.Key,
                    Ad = hastaneAd.TryGetValue(g.Key, out var a) ? a : "#" + g.Key,
                    Alt = $"{g.Select(x => x.TestID).Distinct().Count()} test",
                    Aylik = Diz(g.Select(x => (x.Ay, x.TestCount)), aySayisi)
                }).ToList();
            }
            else
            {
                vm.Satirlar = kayitlar.GroupBy(k => k.TestID).Select(g => new KrSatir
                {
                    Id = g.Key,
                    Ad = byId.TryGetValue(g.Key, out var t) ? t.TestName : "#" + g.Key,
                    Alt = vm.HastaneID.HasValue ? null : $"{g.Select(x => x.HospitalID).Distinct().Count()} hastane",
                    Aylik = Diz(g.Select(x => (x.Ay, x.TestCount)), aySayisi)
                }).ToList();
            }
            vm.Satirlar = vm.Satirlar.OrderByDescending(s => s.Toplam).ThenBy(s => s.Ad, StringComparer.Create(TR, true)).ToList();
            vm.AyToplamlari = Enumerable.Range(0, aySayisi).Select(i => vm.Satirlar.Sum(s => s.Aylik[i])).ToArray();

            // Seçenekler: hastaneler (aktifler önce) ve istatistik girilen testler (gruptaki ürünler hariç)
            vm.Hastaneler = hastaneler.OrderByDescending(h => h.Aktif).ThenBy(h => h.HospitalName, StringComparer.Create(TR, true))
                .Select(h => new KrSecenek { Id = h.HospitalID, Ad = h.HospitalName + (h.Aktif ? "" : " (pasif)") }).ToList();
            var istatistikliIdler = (await _db.MonthlyStatistics.AsNoTracking().Select(m => m.TestID).Distinct().ToListAsync(ct))
                .Select(Ana).ToHashSet();
            vm.Testler = testler.Where(t => istatistikliIdler.Contains(t.TestID) || t.Kategori == TestGrupService.AnaKategori)
                .Where(t => t.AnaTestID == null)
                .OrderBy(t => t.TestName, StringComparer.Create(TR, true))
                .Select(t => new KrSecenek { Id = t.TestID, Ad = t.TestName }).ToList();
            return vm;
        }

        private static int[] Diz(IEnumerable<(int Ay, int Adet)> l, int n)
        {
            var d = new int[n];
            foreach (var (ay, adet) in l) d[ay] += adet;
            return d;
        }

        private static DateTime? Ay(DateTime? d) => d.HasValue ? new DateTime(d.Value.Year, d.Value.Month, 1) : null;
    }
}
