using CRMOzem.Core.Models;
using CRMOzem.DataAccess.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMOzem.Web.Areas.InsanKaynaklari.Controllers
{
    /// <summary>Şirket duyuruları — çalışanların ana sayfasında görünür.</summary>
    [Area("InsanKaynaklari")]
    [Authorize(Roles = "İnsan Kaynakları,Yönetici")]
    public class DuyuruController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;

        public DuyuruController(ApplicationDbContext db, UserManager<ApplicationUser> userManager, RoleManager<IdentityRole> roleManager)
        {
            _db = db; _userManager = userManager; _roleManager = roleManager;
        }

        public async Task<IActionResult> Index() =>
            View(await _db.Duyurular.AsNoTracking().OrderByDescending(d => d.YayinBaslangic).ThenByDescending(d => d.Id).ToListAsync());

        public async Task<IActionResult> Ekle()
        {
            ViewBag.Roller = await RollerAsync();
            return View("Form", new Duyuru());
        }

        public async Task<IActionResult> Duzenle(int id)
        {
            var d = await _db.Duyurular.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (d == null) return NotFound();
            ViewBag.Roller = await RollerAsync();
            return View("Form", d);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Kaydet(Duyuru vm)
        {
            if (string.IsNullOrWhiteSpace(vm.Baslik)) ModelState.AddModelError(nameof(vm.Baslik), "Başlık gerekli.");
            if (vm.YayinBitis.HasValue && vm.YayinBitis.Value.Date < vm.YayinBaslangic.Date)
                ModelState.AddModelError(nameof(vm.YayinBitis), "Bitiş, başlangıçtan önce olamaz.");
            if (!ModelState.IsValid) { ViewBag.Roller = await RollerAsync(); return View("Form", vm); }

            Duyuru d;
            if (vm.Id > 0)
                d = await _db.Duyurular.FirstOrDefaultAsync(x => x.Id == vm.Id) ?? throw new KeyNotFoundException();
            else
            {
                var u = await _userManager.GetUserAsync(User);
                d = new Duyuru { OlusturanUserId = u?.Id, OlusturanAd = u?.FullName };
                _db.Duyurular.Add(d);
            }
            d.Baslik = vm.Baslik.Trim();
            d.Icerik = string.IsNullOrWhiteSpace(vm.Icerik) ? null : vm.Icerik.Trim();
            d.Onemli = vm.Onemli;
            d.HedefRol = string.IsNullOrWhiteSpace(vm.HedefRol) ? null : vm.HedefRol;
            d.YayinBaslangic = vm.YayinBaslangic.Date;
            d.YayinBitis = vm.YayinBitis?.Date;
            await _db.SaveChangesAsync();
            TempData["Success"] = $"\"{d.Baslik}\" kaydedildi.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Sil(int id)
        {
            var d = await _db.Duyurular.FirstOrDefaultAsync(x => x.Id == id);
            if (d != null) { _db.Duyurular.Remove(d); await _db.SaveChangesAsync(); TempData["Success"] = "Duyuru silindi."; }
            return RedirectToAction(nameof(Index));
        }

        /// <summary>Hemen yayından kaldır (bitişi dün yapar).</summary>
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Kaldir(int id)
        {
            var d = await _db.Duyurular.FirstOrDefaultAsync(x => x.Id == id);
            if (d != null) { d.YayinBitis = DateTime.Today.AddDays(-1); if (d.YayinBaslangic > d.YayinBitis) d.YayinBaslangic = d.YayinBitis.Value; await _db.SaveChangesAsync(); TempData["Success"] = "Duyuru yayından kaldırıldı."; }
            return RedirectToAction(nameof(Index));
        }

        private async Task<List<string>> RollerAsync() =>
            await _roleManager.Roles.Select(r => r.Name!).OrderBy(n => n).ToListAsync();
    }
}
