using CRMOzem.Core.Models;
using CRMOzem.Core.ViewModels;
using CRMOzem.DataAccess.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMOzem.Web.Areas.Istatistik.Controllers
{
    [Area("Istatistik")]
    [Authorize(Roles = "Yönetici,İstatistik,Aplikasyon,Lojistik")]
    public class HospitalController : Controller
    {
        private readonly ApplicationDbContext _context;

        public HospitalController(ApplicationDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> Index(CancellationToken ct)
        {
            var hospitals = await _context.Hospitals
                .AsNoTracking()
                .Include(h => h.HospitalBirimler)
                    .ThenInclude(hb => hb.Birim)
                .OrderBy(x => x.HospitalName)
                .ToListAsync(ct);

            // Aktif test: grup bazında (gruptaki ürüne bağlı eski kayıt grubun sayılır)
            var aktifTest = (await _context.TestTemplates.AsNoTracking()
                    .Where(t => t.IsActive)
                    .Select(t => new { t.HospitalID, Id = t.Test.AnaTestID ?? t.TestID })
                    .ToListAsync(ct))
                .GroupBy(x => x.HospitalID)
                .ToDictionary(g => g.Key, g => g.Select(x => x.Id).Distinct().Count());

            var yilOnce = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(-12);
            var istatistik = await _context.MonthlyStatistics.AsNoTracking()
                .GroupBy(m => m.HospitalID)
                .Select(g => new
                {
                    g.Key,
                    Son = g.Max(x => x.Month),
                    Yil = g.Where(x => x.Month >= yilOnce).Sum(x => (int?)x.TestCount) ?? 0
                })
                .ToDictionaryAsync(x => x.Key, ct);

            var rows = hospitals.Select(h => new HospitalRowVm
            {
                HospitalID = h.HospitalID,
                HospitalName = h.HospitalName,
                Address = h.Address,
                Phone = h.Phone,
                Aktif = h.Aktif,
                IhaleTarihi = h.IhaleTarihi,
                IhaleNumarasi = h.IhaleNumarasi,
                AktifBirimSayisi = h.HospitalBirimler.Count(x => x.Aktif),
                ToplamBirimKaydi = h.HospitalBirimler.Count,
                AktifBirimAdlari = h.HospitalBirimler
                    .Where(x => x.Aktif && x.Birim != null)
                    .Select(x => x.Birim!.BirimAdi)
                    .Distinct()
                    .OrderBy(x => x)
                    .ToList(),
                TestTemplateSayisi = aktifTest.TryGetValue(h.HospitalID, out var n) ? n : 0,
                SonVeriTarihi = istatistik.TryGetValue(h.HospitalID, out var ist) ? ist.Son : null,
                Son12AyKullanim = ist?.Yil ?? 0
            }).ToList();

            var vm = new HospitalListVm
            {
                Hospitals = rows,
                Summary = new HospitalListSummaryVm
                {
                    ToplamHastane = rows.Count,
                    AktifBirimToplam = rows.Sum(x => x.AktifBirimSayisi),
                    VerisiOlanHastane = rows.Count(x => x.SonVeriTarihi != null),
                    TestTanimliHastane = rows.Count(x => x.TestTemplateSayisi > 0)
                }
            };

            return View(vm);
        }

        [HttpGet]
        public IActionResult Create() => View(new HospitalCreateViewModel());

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(HospitalCreateViewModel model, CancellationToken ct)
        {
            if (!ModelState.IsValid) return View(model);

            try
            {
                var hospital = new Hospital { HospitalName = model.HospitalName.Trim() };
                Uygula(hospital, model.Aktif, model.Address, model.Phone, model.IhaleTarihi, model.IhaleNumarasi);
                _context.Hospitals.Add(hospital);
                await _context.SaveChangesAsync(ct);
                TempData["SuccessMessage"] = "Hastane eklendi.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", $"Hata: {ex.Message}");
                return View(model);
            }
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id, CancellationToken ct)
        {
            var hospital = await _context.Hospitals.FindAsync(new object?[] { id }, ct);
            if (hospital == null)
            {
                TempData["Error"] = "Hastane bulunamadı.";
                return RedirectToAction(nameof(Index));
            }

            return View(new HospitalEditViewModel
            {
                HospitalID = hospital.HospitalID,
                HospitalName = hospital.HospitalName,
                Aktif = hospital.Aktif,
                Address = hospital.Address,
                Phone = hospital.Phone,
                IhaleTarihi = hospital.IhaleTarihi,
                IhaleNumarasi = hospital.IhaleNumarasi
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(HospitalEditViewModel model, CancellationToken ct)
        {
            if (!ModelState.IsValid) return View(model);

            try
            {
                var hospital = await _context.Hospitals.FindAsync(new object?[] { model.HospitalID }, ct);
                if (hospital == null)
                {
                    TempData["Error"] = "Hastane bulunamadı.";
                    return RedirectToAction(nameof(Index));
                }

                hospital.HospitalName = model.HospitalName.Trim();
                Uygula(hospital, model.Aktif, model.Address, model.Phone, model.IhaleTarihi, model.IhaleNumarasi);
                await _context.SaveChangesAsync(ct);

                TempData["SuccessMessage"] = "Hastane güncellendi.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", $"Hata: {ex.Message}");
                return View(model);
            }
        }

        private static void Uygula(Hospital h, bool aktif, string? adres, string? telefon, DateTime? ihaleTarihi, string? ihaleNo)
        {
            static string? Bos(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
            h.Aktif = aktif;
            h.Address = Bos(adres);
            h.Phone = Bos(telefon);
            h.IhaleTarihi = ihaleTarihi?.Date;
            h.IhaleNumarasi = Bos(ihaleNo);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id, CancellationToken ct)
        {
            try
            {
                var hospital = await _context.Hospitals.FindAsync(new object?[] { id }, ct);
                if (hospital == null)
                {
                    TempData["Error"] = "Hastane bulunamadı.";
                    return RedirectToAction(nameof(Index));
                }

                _context.Hospitals.Remove(hospital);
                await _context.SaveChangesAsync(ct);

                TempData["SuccessMessage"] = "Hastane başarıyla silindi.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"Hata: {ex.Message}";
                return RedirectToAction(nameof(Index));
            }
        }
    }
}
