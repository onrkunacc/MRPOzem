using CRMOzem.Core.Enums;
using CRMOzem.Core.Models;
using CRMOzem.DataAccess.Context;
using CRMOzem.Web.Areas.IT.Models;
using CRMOzem.Web.Areas.IT.Yardimci;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMOzem.Web.Areas.IT.Controllers
{
    /// <summary>IT Genel Bakış: cihaz durumu, yaklaşan yenilemeler, garanti, son hareketler.</summary>
    [Area("IT")]
    [Authorize(Roles = "IT")]
    public class PanelController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IConfiguration _config;

        public PanelController(ApplicationDbContext db, UserManager<ApplicationUser> userManager, IConfiguration config)
        {
            _db = db; _userManager = userManager; _config = config;
        }

        public async Task<IActionResult> Index()
        {
            var bugun = DateTime.Today;
            var durumlar = await _db.Assets.AsNoTracking().GroupBy(a => a.Status).Select(g => new { g.Key, N = g.Count() }).ToListAsync();
            int N(AssetStatus s) => durumlar.FirstOrDefault(x => x.Key == s)?.N ?? 0;
            var ben = _userManager.GetUserId(User);

            var vm = new ItPanelVm
            {
                CihazToplam = durumlar.Sum(x => x.N),
                Zimmette = await _db.AssignmentItems.CountAsync(i => i.ReturnedAtUtc == null),
                Bosta = N(AssetStatus.Available),
                Arizali = N(AssetStatus.Repair),
                ZimmetliKisi = await _db.AssignmentItems.Where(i => i.ReturnedAtUtc == null).Select(i => i.Assignment!.AssigneeId).Distinct().CountAsync(),
                KasaKayit = await _db.KasaKayitlari.CountAsync(k => k.SahipUserId == ben),
                KasaHazir = new KasaSifreleme(_config).Hazir
            };

            var yenilemeler = await _db.ItYenilemeleri.AsNoTracking().Where(y => !y.Pasif).ToListAsync();
            vm.YaklasanYenilemeler = yenilemeler
                .Where(y => y.KalanGun(bugun) <= Math.Max(y.UyariGun, 7))
                .OrderBy(y => y.BitisTarihi).Take(10).ToList();

            var sinir = bugun.AddDays(60);
            vm.GarantisiBitenler = await _db.Assets.AsNoTracking()
                .Where(a => a.Status != AssetStatus.Retired && a.GarantiBitis != null && a.GarantiBitis <= sinir && a.GarantiBitis >= bugun.AddDays(-30))
                .OrderBy(a => a.GarantiBitis).Take(8).ToListAsync();

            var kategoriler = await _db.Assets.AsNoTracking().Where(a => a.Status != AssetStatus.Retired)
                .GroupBy(a => a.Category).Select(g => new { g.Key, N = g.Count(), Z = g.Count(a => a.Status == AssetStatus.InUse) })
                .OrderByDescending(x => x.N).ToListAsync();
            vm.Kategoriler = kategoriler.Select(k => (k.Key, k.N, k.Z)).ToList();

            var otuzGun = DateTime.UtcNow.AddDays(-30);
            var son = await _db.AssignmentItems.AsNoTracking()
                .Include(i => i.Asset).Include(i => i.Assignment).ThenInclude(a => a!.Assignee)
                .Where(i => i.Assignment!.AssignedAtUtc >= otuzGun || i.ReturnedAtUtc >= otuzGun)
                .ToListAsync();
            foreach (var i in son)
            {
                if (i.Assignment!.AssignedAtUtc >= otuzGun)
                    vm.SonHareketler.Add(new ZimmetHareketVm { ZamanUtc = i.Assignment.AssignedAtUtc, AssigneeId = i.Assignment.AssigneeId, Kisi = i.Assignment.Assignee!.FullName, Cihaz = i.Asset! });
                if (i.ReturnedAtUtc is DateTime r && r >= otuzGun)
                    vm.SonHareketler.Add(new ZimmetHareketVm { ZamanUtc = r, Iade = true, AssigneeId = i.Assignment.AssigneeId, Kisi = i.Assignment.Assignee!.FullName, Cihaz = i.Asset! });
            }
            vm.SonHareketler = vm.SonHareketler.OrderByDescending(h => h.ZamanUtc).Take(8).ToList();

            return View(vm);
        }
    }
}
