using CRMOzem.Business.Interfaces;
using CRMOzem.Core.ViewModels;
using CRMOzem.DataAccess.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMOzem.Web.Areas.Istatistik.Controllers
{
    [Area("Istatistik")]
    [Authorize(Roles = "Yönetici,İstatistik,Aplikasyon")]
    public class HospitalTestSetController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly IHospitalTestSetService _service;

        public HospitalTestSetController(ApplicationDbContext db, IHospitalTestSetService service)
        {
            _db = db;
            _service = service;
        }

        // /Istatistik/HospitalTestSet?hospitalId=1
        public async Task<IActionResult> Index(int? hospitalId)
        {
            if (hospitalId is not > 0)
                return View(new HospitalTestSetVm { Hastaneler = await _service.HastaneOzetAsync() });

            if (!await _db.Hospitals.AnyAsync(h => h.HospitalID == hospitalId.Value))
            {
                TempData["Error"] = "Hastane bulunamadı.";
                return RedirectToAction(nameof(Index));
            }
            return View(await _service.GetAsync(hospitalId.Value));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApplyStandardSet(int hospitalId)
        {
            await _service.ApplyStandardSetAsync(hospitalId);
            TempData["SuccessMessage"] = "İstatistik testlerinin hepsi bu hastanede aktif edildi.";
            return RedirectToAction(nameof(Index), new { hospitalId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetAll(int hospitalId, bool isActive)
        {
            await _service.SetAllActiveAsync(hospitalId, isActive);
            return RedirectToAction(nameof(Index), new { hospitalId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save(HospitalTestSetSaveVm model)
        {
            if (model == null || model.Rows == null || model.Rows.Count == 0)
            {
                TempData["Error"] = "Kaydedilecek değişiklik yok.";
                return RedirectToAction(nameof(Index), new { hospitalId = model?.HospitalId });
            }

            try
            {
                var dict = model.Rows
                    .GroupBy(r => r.TestId)
                    .ToDictionary(g => g.Key, g => g.First().IsActive);

                await _service.UpdateActiveFlagsAsync(model.HospitalId, dict);
                TempData["SuccessMessage"] = $"Test seti güncellendi ({dict.Count} değişiklik).";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Kayıt sırasında hata: " + ex.Message;
            }
            return RedirectToAction(nameof(Index), new { hospitalId = model.HospitalId });
        }
    }
}
