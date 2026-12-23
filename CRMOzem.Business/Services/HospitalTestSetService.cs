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
    public class HospitalTestSetService : IHospitalTestSetService
    {
        private readonly ApplicationDbContext _db;

        public HospitalTestSetService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<HospitalTestSetVm> GetAsync(int hospitalId)
        {
            var hospital = await _db.Hospitals.AsNoTracking()
                .FirstOrDefaultAsync(x => x.HospitalID == hospitalId);

            if (hospital == null)
                throw new InvalidOperationException("Hospital not found.");

            // Test seti test grubuna göre tanımlanır: gruptaki ürünler (ör. TSH altındaki 07P4830)
            // satır olmaz, referansları grubun satırında görünür. Lojistik ürünleri gruba göre eşler.
            var tumu = await _db.Tests.AsNoTracking()
                .Select(t => new { t.TestID, t.TestName, t.SutCode, t.GirisTipi, t.KutuBasinaAdet, t.Kategori, t.Platform, t.AnaTestID })
                .ToListAsync();
            var byId = tumu.ToDictionary(t => t.TestID);
            var altlar = tumu.Where(t => t.AnaTestID.HasValue).GroupBy(t => t.AnaTestID!.Value).ToDictionary(g => g.Key, g => g.ToList());
            int Ana(int id) => byId.TryGetValue(id, out var t) && t.AnaTestID.HasValue && byId.ContainsKey(t.AnaTestID.Value) ? t.AnaTestID.Value : id;

            var templates = await _db.TestTemplates.AsNoTracking()
                .Where(x => x.HospitalID == hospitalId)
                .Select(x => new { x.TestID, x.IsActive })
                .ToListAsync();
            // Gruptaki bir ürüne bağlı eski şablon kaydı grubun kaydı sayılır
            var templateMap = templates.GroupBy(x => Ana(x.TestID)).ToDictionary(g => g.Key, g => g.Any(x => x.IsActive));

            var sonAylar = (await _db.MonthlyStatistics.AsNoTracking()
                    .Where(m => m.HospitalID == hospitalId)
                    .GroupBy(m => m.TestID)
                    .Select(g => new { g.Key, Son = g.Max(x => x.Month) })
                    .ToListAsync())
                .GroupBy(x => Ana(x.Key)).ToDictionary(g => g.Key, g => g.Max(x => x.Son));

            var tr = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
            var rows = tumu.Where(t => t.AnaTestID == null).Select(t =>
            {
                var alt = altlar.TryGetValue(t.TestID, out var l) ? l : null;
                var grup = alt != null || t.Kategori == TestGrupService.AnaKategori;
                var tur = grup ? "grup" : TestGrupService.ReaktifMi(t.TestName, t.Kategori) ? "grupsuz" : "diger";
                var kaynak = alt ?? new() { t };
                return new HospitalTestSetRowVm
                {
                    TestID = t.TestID,
                    TestName = t.TestName,
                    SutCode = t.SutCode,
                    Kategori = t.Kategori,
                    Platform = t.Platform,
                    GirisTipi = t.GirisTipi,
                    KutuBasinaAdet = t.KutuBasinaAdet,
                    IsActive = templateMap.TryGetValue(t.TestID, out var active) && active,
                    IsLinked = templateMap.ContainsKey(t.TestID),
                    Tur = tur,
                    Referanslar = kaynak.Select(x => x.SutCode).Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c!).Distinct().ToList(),
                    Platformlar = kaynak.Select(x => x.Platform).Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!).Distinct().ToList(),
                    SonIstatistik = sonAylar.TryGetValue(t.TestID, out var son) ? son : null
                };
            })
            .OrderBy(r => r.Tur == "diger")
            .ThenBy(r => r.TestName, StringComparer.Create(tr, true))
            .ToList();

            return new HospitalTestSetVm
            {
                HospitalID = hospitalId,
                HospitalName = hospital.HospitalName,
                Rows = rows,
                Hastaneler = await HastaneOzetAsync()
            };
        }

        public async Task<List<HtsHastaneOzetVm>> HastaneOzetAsync()
        {
            var tr = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
            var hastaneler = await _db.Hospitals.AsNoTracking()
                .Select(h => new { h.HospitalID, h.HospitalName, h.Aktif })
                .ToListAsync();
            var aktif = (await _db.TestTemplates.AsNoTracking()
                    .Where(t => t.IsActive)
                    .Select(t => new { t.HospitalID, Id = t.Test.AnaTestID ?? t.TestID })
                    .ToListAsync())
                .GroupBy(x => x.HospitalID).ToDictionary(g => g.Key, g => g.Select(x => x.Id).Distinct().Count());
            var son = await _db.MonthlyStatistics.AsNoTracking()
                .GroupBy(m => m.HospitalID)
                .Select(g => new { g.Key, Son = g.Max(x => x.Month) })
                .ToDictionaryAsync(x => x.Key, x => x.Son);

            return hastaneler.Select(h => new HtsHastaneOzetVm
            {
                HospitalID = h.HospitalID,
                HospitalName = h.HospitalName,
                Aktif = h.Aktif,
                AktifTest = aktif.TryGetValue(h.HospitalID, out var n) ? n : 0,
                SonIstatistik = son.TryGetValue(h.HospitalID, out var s) ? s : null
            })
            .OrderByDescending(h => h.Aktif).ThenBy(h => h.HospitalName, StringComparer.Create(tr, true))
            .ToList();
        }

        // Standart set: istatistik girilen testlerin (test grupları + gruba alınmamış reaktifler) hepsini aktif bağla.
        // Gruptaki ürünler, sarf ve kalibratörler eklenmez.
        public async Task ApplyStandardSetAsync(int hospitalId)
        {
            var tumu = await _db.Tests.AsNoTracking()
                .Select(t => new { t.TestID, t.TestName, t.Kategori, t.AnaTestID })
                .ToListAsync();
            var grupIdleri = tumu.Where(t => t.AnaTestID.HasValue).Select(t => t.AnaTestID!.Value).ToHashSet();
            var istatistikTestleri = tumu
                .Where(t => t.AnaTestID == null
                         && (grupIdleri.Contains(t.TestID) || t.Kategori == TestGrupService.AnaKategori
                             || TestGrupService.ReaktifMi(t.TestName, t.Kategori)))
                .Select(t => t.TestID)
                .ToList();

            var mevcut = await _db.TestTemplates
                .Where(x => x.HospitalID == hospitalId)
                .ToListAsync();
            var mevcutMap = mevcut.GroupBy(x => x.TestID).ToDictionary(g => g.Key, g => g.First());

            foreach (var testId in istatistikTestleri)
            {
                if (mevcutMap.TryGetValue(testId, out var t)) t.IsActive = true;
                else _db.TestTemplates.Add(new TestTemplate { HospitalID = hospitalId, TestID = testId, IsActive = true });
            }

            await _db.SaveChangesAsync();
        }

        public async Task SetAllActiveAsync(int hospitalId, bool isActive)
        {
            var templates = await _db.TestTemplates
                .Where(x => x.HospitalID == hospitalId)
                .ToListAsync();

            foreach (var t in templates)
                t.IsActive = isActive;

            await _db.SaveChangesAsync();
        }

        // Checkbox'larla toplu güncelleme:
        // - Bağlı değilse ve aktif seçildiyse: yeni TestTemplate ekle
        // - Bağlıysa: IsActive güncelle. Grubun ürünlerine bağlı eski kayıtlar da aynı değeri alır,
        //   yoksa istatistik girişi ve lojistik ürün kaydı üzerinden grubu aktif saymaya devam eder.
        public async Task UpdateActiveFlagsAsync(int hospitalId, Dictionary<int, bool> activeByTestId)
        {
            var testIds = activeByTestId.Keys.ToList();

            var existing = await _db.TestTemplates
                .Where(x => x.HospitalID == hospitalId
                         && (testIds.Contains(x.TestID) || (x.Test.AnaTestID != null && testIds.Contains(x.Test.AnaTestID.Value))))
                .Select(x => new { Kayit = x, AnaID = x.Test.AnaTestID })
                .ToListAsync();

            var byTest = existing.ToLookup(x => testIds.Contains(x.Kayit.TestID) ? x.Kayit.TestID : x.AnaID!.Value, x => x.Kayit);

            foreach (var (testId, isActive) in activeByTestId)
            {
                var kayitlar = byTest[testId].ToList();
                if (kayitlar.Count > 0)
                {
                    foreach (var k in kayitlar) k.IsActive = isActive;
                }
                else if (isActive)
                {
                    _db.TestTemplates.Add(new TestTemplate
                    {
                        HospitalID = hospitalId,
                        TestID = testId,
                        IsActive = true
                    });
                }
            }

            await _db.SaveChangesAsync();
        }
    }
}
