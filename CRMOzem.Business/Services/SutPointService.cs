using CRMOzem.Business.Interfaces;
using CRMOzem.Core.Models;
using CRMOzem.Core.ViewModels;
using CRMOzem.DataAccess.Context;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CRMOzem.Business.Services
{
    public class SutPointService : ISutPointService
    {
        private readonly ApplicationDbContext _db;

        public SutPointService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<SutPointVm> GetAsync(int year)
        {
            // SUT puanı istatistik girilen teste verilir: test grupları (ana test) ve henüz
            // gruba alınmamış reaktifler. Gruptaki ürünler, kalibratör/kontrol/sarf listelenmez.
            var tumu = await _db.Tests.AsNoTracking()
                .Select(t => new { t.TestID, t.TestName, t.SutCode, t.SgkSutKodu, t.Kategori, t.Platform, t.AnaTestID })
                .ToListAsync();

            var altlar = tumu.Where(t => t.AnaTestID.HasValue)
                             .GroupBy(t => t.AnaTestID!.Value)
                             .ToDictionary(g => g.Key, g => g.ToList());

            var tests = tumu
                .Where(t => t.AnaTestID == null)
                .Select(t => new
                {
                    T = t,
                    Grup = altlar.ContainsKey(t.TestID) || t.Kategori == TestGrupService.AnaKategori
                })
                .Where(x => x.Grup || TestGrupService.ReaktifMi(x.T.TestName, x.T.Kategori))
                .OrderBy(x => x.T.TestName, StringComparer.Create(new System.Globalization.CultureInfo("tr-TR"), true))
                .ToList();

            var points = await _db.TestSutPoints.AsNoTracking()
                .Where(p => p.Year == year)
                .Select(p => new { p.TestID, p.Point })
                .ToListAsync();

            var map = points.ToDictionary(x => x.TestID, x => x.Point);

            return new SutPointVm
            {
                Year = year,
                Rows = tests.Select(x => new SutPointRowVm
                {
                    TestID = x.T.TestID,
                    TestName = x.T.TestName,
                    SutCode = x.T.SutCode,
                    SgkSutKodu = x.T.SgkSutKodu,
                    Platform = x.Grup ? null : x.T.Platform,
                    Grup = x.Grup,
                    Referanslar = x.Grup
                        ? (altlar.TryGetValue(x.T.TestID, out var l) ? l : new())
                            .Select(u => u.SutCode).Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c!).Distinct().ToList()
                        : (string.IsNullOrWhiteSpace(x.T.SutCode) ? new() : new List<string> { x.T.SutCode! }),
                    Point = map.TryGetValue(x.T.TestID, out var pt) ? pt : (decimal?)null
                }).ToList()
            };
        }

        // Upsert: aynı (TestID, Year) varsa update, yoksa insert
        public async Task SaveAsync(int year, Dictionary<int, decimal?> pointsByTestId, Dictionary<int, string?>? sgkKodlari = null)
        {
            // SGK SUT kodları (yıldan bağımsız, testin kendisinde tutulur); yalnızca değişenler yazılır
            if (sgkKodlari != null && sgkKodlari.Count > 0)
            {
                var ids = sgkKodlari.Keys.ToList();
                var testler = await _db.Tests.Where(t => ids.Contains(t.TestID)).ToListAsync();
                foreach (var t in testler)
                {
                    var yeni = CRMOzem.Business.Helpers.SutKodu.Anahtar(sgkKodlari[t.TestID]);
                    var yeniDeger = yeni == "" ? null : (yeni.Length > 30 ? yeni[..30] : yeni);
                    if (CRMOzem.Business.Helpers.SutKodu.Anahtar(t.SgkSutKodu) != (yeniDeger ?? ""))
                        t.SgkSutKodu = yeniDeger;
                }
            }

            var testIds = pointsByTestId.Keys.ToList();

            var existing = await _db.TestSutPoints
                .Where(x => x.Year == year && testIds.Contains(x.TestID))
                .ToListAsync();

            var map = existing.ToDictionary(x => x.TestID, x => x);

            foreach (var kv in pointsByTestId)
            {
                var testId = kv.Key;
                var point = kv.Value;

                // boş bırakıldıysa kaydetmeyelim (isterseniz 0 yazdırabiliriz)
                if (!point.HasValue)
                    continue;

                if (map.TryGetValue(testId, out var row))
                {
                    row.Point = point.Value;
                }
                else
                {
                    _db.TestSutPoints.Add(new TestSutPoint
                    {
                        TestID = testId,
                        Year = year,
                        Point = point.Value
                    });
                }
            }

            await _db.SaveChangesAsync();
        }

        // Bir önceki yıldan yeni yıla kopyala
        public async Task CopyFromYearAsync(int fromYear, int toYear, bool overwrite)
        {
            var from = await _db.TestSutPoints.AsNoTracking()
                .Where(x => x.Year == fromYear)
                .Select(x => new { x.TestID, x.Point })
                .ToListAsync();

            if (!from.Any()) return;

            var toExisting = await _db.TestSutPoints
                .Where(x => x.Year == toYear)
                .ToListAsync();

            var toMap = toExisting.ToDictionary(x => x.TestID, x => x);

            foreach (var f in from)
            {
                if (toMap.TryGetValue(f.TestID, out var row))
                {
                    if (overwrite)
                        row.Point = f.Point;
                }
                else
                {
                    _db.TestSutPoints.Add(new TestSutPoint
                    {
                        TestID = f.TestID,
                        Year = toYear,
                        Point = f.Point
                    });
                }
            }

            await _db.SaveChangesAsync();
        }
    }
}
