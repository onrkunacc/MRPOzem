using CRMOzem.Business.Interfaces;
using CRMOzem.Core.ViewModels;
using CRMOzem.Core.ViewModels.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CRMOzem.Web.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Yönetici,Muhasebe,Finans")]
    public class AdminExpenseReportController : Controller
    {
        private readonly IReportService _reportService;
        private readonly IMasrafYonetimService _masraf;

        public AdminExpenseReportController(IReportService reportService, IMasrafYonetimService masraf)
        {
            _reportService = reportService;
            _masraf = masraf;
        }

        public async Task<IActionResult> Index(AdminExpenseFilterVm filter, CancellationToken ct)
        {
            filter ??= new AdminExpenseFilterVm();
            if (filter.Page < 1) filter.Page = 1;

            var vm = await _reportService.GetAdminIndexAsync(filter, pageSize: 20, ct: ct);
            return View(vm);
        }

        public async Task<IActionResult> Details(int id, CancellationToken ct)
        {
            var vm = await _reportService.GetAdminDetailsAsync(id, ct);
            if (vm == null)
            {
                TempData["Error"] = "Rapor bulunamadı.";
                return RedirectToAction(nameof(Index));
            }
            return View(vm);
        }

        public async Task<IActionResult> Charts(string? userId, int? year, int? kategoriId, CancellationToken ct)
        {
            var vm = await _reportService.GetAdminChartsAsync(userId, year, kategoriId, ct);
            return View(vm);
        }

        // ═════════════════════════ Kategoriler ═════════════════════════

        public async Task<IActionResult> Kategoriler(CancellationToken ct)
            => View(await _masraf.KategoriAgaciAsync(ct));

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> KategoriKaydet(MkKaydetVm vm, CancellationToken ct)
        {
            var hata = await _masraf.KategoriKaydetAsync(vm, ct);
            if (hata != null) TempData["Error"] = hata;
            else TempData["SuccessMessage"] = vm.Id is > 0 ? "Kategori güncellendi." : "Kategori eklendi.";
            return RedirectToAction(nameof(Kategoriler));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> KategoriSil(int id, CancellationToken ct)
        {
            var hata = await _masraf.KategoriSilAsync(id, ct);
            if (hata != null) TempData["Error"] = hata;
            else TempData["SuccessMessage"] = "Kategori silindi.";
            return RedirectToAction(nameof(Kategoriler));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> KategoriTasi(int id, int yon, CancellationToken ct)
        {
            await _masraf.KategoriTasiAsync(id, yon, ct);
            return RedirectToAction(nameof(Kategoriler));
        }

        // ═════════════════════ Eski kayıtları sınıflandır ═════════════════════

        public async Task<IActionResult> Siniflandir(string? guven, string? ara, CancellationToken ct)
            => View(await _masraf.SiniflandirmaAsync(guven, ara, ct));

        [HttpPost, ValidateAntiForgeryToken]
        [RequestFormLimits(ValueCountLimit = 20000)]
        public async Task<IActionResult> SiniflandirUygula(MsUygulaVm vm, string? guven, string? ara, CancellationToken ct)
        {
            var n = await _masraf.SiniflandirmaUygulaAsync(vm, ct);
            if (n > 0) TempData["SuccessMessage"] = $"{n:N0} masraf kalemi sınıflandırıldı.";
            else TempData["Error"] = "Uygulanacak seçim yok.";
            return RedirectToAction(nameof(Siniflandir), new { guven, ara });
        }

        // ═════════════════════════ Kart kullanıcıları ═════════════════════════

        public async Task<IActionResult> Kartlar(CancellationToken ct)
            => View(await _masraf.KartKullanicilariAsync(ct));

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> KartAyarla(string userId, bool kartVar, int? kesimGunu, CancellationToken ct)
        {
            try
            {
                await _masraf.KartAyarlaAsync(userId, kartVar, kesimGunu, ct);
                if (Request.Headers["X-Requested-With"] == "fetch") return Json(new { ok = true });
                TempData["SuccessMessage"] = "Kart bilgisi güncellendi.";
            }
            catch (Exception ex)
            {
                if (Request.Headers["X-Requested-With"] == "fetch") return Json(new { ok = false, message = ex.Message });
                TempData["Error"] = ex.Message;
            }
            return RedirectToAction(nameof(Kartlar));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> MasrafGirenleriKartliYap(CancellationToken ct)
        {
            var n = await _masraf.MasrafGirenleriKartliYapAsync(ct);
            TempData["SuccessMessage"] = n > 0 ? $"{n} kişi kartlı olarak işaretlendi." : "İşaretlenecek yeni kişi yok.";
            return RedirectToAction(nameof(Kartlar));
        }
    }
}
