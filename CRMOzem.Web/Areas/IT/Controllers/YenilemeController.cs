using CRMOzem.Core.BilgiIslem;
using CRMOzem.DataAccess.Context;
using CRMOzem.Web.Areas.IT.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMOzem.Web.Areas.IT.Controllers
{
    /// <summary>Lisans, alan adı, SSL, abonelik… bitiş tarihi takibi.</summary>
    [Area("IT")]
    [Authorize(Roles = "IT")]
    public class YenilemeController : Controller
    {
        private readonly ApplicationDbContext _db;
        public YenilemeController(ApplicationDbContext db) => _db = db;

        public async Task<IActionResult> Index(string? tur, bool pasif = false)
        {
            var q = _db.ItYenilemeleri.AsNoTracking().AsQueryable();
            if (!pasif) q = q.Where(y => !y.Pasif);
            if (!string.IsNullOrEmpty(tur)) q = q.Where(y => y.Tur == tur);
            return View(new YenilemeListeVm
            {
                Tur = tur,
                PasifleriGoster = pasif,
                Kayitlar = await q.OrderBy(y => y.Pasif).ThenBy(y => y.BitisTarihi).ToListAsync()
            });
        }

        public IActionResult Ekle(string? tur) =>
            View("Form", new ItYenileme { Tur = tur ?? "Lisans", BitisTarihi = DateTime.Today.AddYears(1) });

        public async Task<IActionResult> Duzenle(int id)
        {
            var y = await _db.ItYenilemeleri.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            return y == null ? NotFound() : View("Form", y);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Kaydet(ItYenileme vm)
        {
            if (string.IsNullOrWhiteSpace(vm.Ad)) ModelState.AddModelError(nameof(vm.Ad), "Ad gerekli.");
            ModelState.Remove(nameof(vm.Tur));
            if (!ModelState.IsValid) return View("Form", vm);

            ItYenileme y;
            if (vm.Id > 0)
                y = await _db.ItYenilemeleri.FirstOrDefaultAsync(x => x.Id == vm.Id) ?? throw new KeyNotFoundException();
            else
            {
                y = new ItYenileme();
                _db.ItYenilemeleri.Add(y);
            }
            y.Tur = string.IsNullOrWhiteSpace(vm.Tur) ? "Diğer" : vm.Tur.Trim();
            y.Ad = vm.Ad.Trim();
            y.Saglayici = vm.Saglayici?.Trim();
            y.BitisTarihi = vm.BitisTarihi.Date;
            y.UyariGun = Math.Clamp(vm.UyariGun, 0, 365);
            y.Adet = vm.Adet;
            y.Tutar = vm.Tutar;
            y.ParaBirimi = vm.ParaBirimi;
            y.OtomatikYenileme = vm.OtomatikYenileme;
            y.Pasif = vm.Pasif;
            y.Notlar = vm.Notlar?.Trim();
            await _db.SaveChangesAsync();

            TempData["Basari"] = $"{y.Ad} kaydedildi.";
            return RedirectToAction(nameof(Index));
        }

        /// <summary>Yenilendi: bitiş tarihini 1 yıl (ya da verilen ay kadar) ileri al.</summary>
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Yenilendi(int id, int ay = 12)
        {
            var y = await _db.ItYenilemeleri.FirstOrDefaultAsync(x => x.Id == id);
            if (y == null) return NotFound();
            var bas = y.BitisTarihi < DateTime.Today ? DateTime.Today : y.BitisTarihi;
            y.BitisTarihi = bas.AddMonths(Math.Clamp(ay, 1, 60));
            await _db.SaveChangesAsync();
            TempData["Basari"] = $"{y.Ad} yenilendi — yeni bitiş {y.BitisTarihi:dd.MM.yyyy}.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Sil(int id)
        {
            var y = await _db.ItYenilemeleri.FirstOrDefaultAsync(x => x.Id == id);
            if (y != null) { _db.ItYenilemeleri.Remove(y); await _db.SaveChangesAsync(); TempData["Basari"] = $"{y.Ad} silindi."; }
            return RedirectToAction(nameof(Index));
        }
    }
}
