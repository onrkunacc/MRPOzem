using System.Diagnostics;
using CRMOzem.Business.Interfaces;
using CRMOzem.Core.Models;
using CRMOzem.DataAccess.Context;
using CRMOzem.Web.Egitim;
using CRMOzem.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMOzem.Web.Controllers
{
    /// <summary>
    /// Çalışan ana sayfası: bekleyen işler, izin, bu ayki masraf, zimmetteki
    /// cihazlar, duyurular. Bölümler kişinin açık sayfalarına göre gösterilir.
    /// Bir bölüm hata verirse sayfa yine açılır (o bölüm boş kalır).
    /// </summary>
    [Authorize(Roles = "Kullanıcı")]
    public class HomeController : Controller
    {
        private readonly IExpenseReportService _expenseService;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ApplicationDbContext _db;
        private readonly ILeaveService _izin;
        private readonly IYetkiService _yetki;
        private readonly ILogger<HomeController> _logger;

        public HomeController(IExpenseReportService expenseService, UserManager<ApplicationUser> userManager,
                              ApplicationDbContext db, ILeaveService izin, IYetkiService yetki, ILogger<HomeController> logger)
        {
            _expenseService = expenseService;
            _userManager = userManager;
            _db = db;
            _izin = izin;
            _yetki = yetki;
            _logger = logger;
        }

        public async Task<IActionResult> Index(CancellationToken ct)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login", "Account");

            var y = await _yetki.KullaniciAsync(user.Id, ct);
            var vm = new AnaSayfaVm
            {
                Ad = user.FullName,
                Unvan = user.Title,
                IzinAcik = y.Acik("kisisel.izin"),
                MasrafAcik = y.Acik("kisisel.masraf"),
                EgitimAcik = y.Acik("kisisel.egitim")
            };
            var bugun = DateTime.Today;

            // ── Eğitimler ──
            if (vm.EgitimAcik)
                await Guvenli("eğitim", async () =>
                {
                    var egitimler = await EgitimSorgu.KullaniciEgitimleriAsync(_db, user.Id, user.UserName!, ct);
                    foreach (var k in egitimler.Where(k => !k.Bitti && k.Durum != EgitimDurumu.YoklamaBekliyor)
                                               .OrderByDescending(k => k.Gecikti).ThenBy(k => k.Egitim.SonTarih ?? DateTime.MaxValue).Take(5))
                    {
                        var t = k.Egitim;
                        vm.BekleyenIsler.Add(new BekleyenIsVm
                        {
                            Ikon = EgitimTurleri.Ikon(t.Tur),
                            Metin = t.Tur == EgitimTurleri.Dokuman ? $"Okuyup onaylayın: {t.Title}"
                                  : t.Tur == EgitimTurleri.YuzYuze ? $"Eğitim: {t.Title}" : $"Eğitimi tamamlayın: {t.Title}",
                            Alt = t.Tur == EgitimTurleri.YuzYuze ? $"{t.TrainingDate:dd.MM.yyyy HH:mm} · {t.Yer}"
                                : k.Gecikti ? $"Son tarih geçti ({t.SonTarih:dd.MM.yyyy})"
                                : t.SonTarih.HasValue ? $"Son tarih {t.SonTarih:dd.MM.yyyy}" : EgitimTurleri.Ad(t.Tur),
                            Adres = Url.Action("Details", "Education", new { id = t.Id })!,
                            Oncelik = k.Gecikti ? 2 : (k.KalanGun is <= 3 ? 1 : 0)
                        });
                    }
                });

            // ── İzin ──
            if (vm.IzinAcik)
                await Guvenli("izin", async () =>
                {
                    vm.Bakiye = await _izin.GetBalanceAsync(user.Id, bugun.Year);

                    var benimkiler = await _db.LeaveRequests.AsNoTracking()
                        .Include(l => l.Status).Include(l => l.LeaveType)
                        .Where(l => l.UserId == user.Id && l.EndDate >= bugun)
                        .OrderBy(l => l.StartDate).ToListAsync(ct);

                    foreach (var l in benimkiler.Where(l => l.AcikMi))
                        vm.BekleyenIsler.Add(new BekleyenIsVm
                        {
                            Ikon = "fe-clock",
                            Metin = $"İzin talebiniz {(l.YoneticiOnayindaMi ? "yönetici" : "İK")} onayında",
                            Alt = $"{l.LeaveType?.Name} · {l.StartDate:dd.MM} – {l.EndDate:dd.MM.yyyy}",
                            Adres = Url.Action("MyLeaves", "LeaveRequest")!
                        });
                    vm.YaklasanIzinlerim = benimkiler.Where(l => l.Status?.Code == "Approved").Take(3).ToList();

                    // Ekibimden bu hafta izinde olanlar
                    var haftaBas = bugun.AddDays(-(((int)bugun.DayOfWeek + 6) % 7));
                    var haftaBit = haftaBas.AddDays(6);
                    var ekip = await EkipAsync(user, ct);
                    if (ekip.Count > 0)
                    {
                        var izinliler = await _db.LeaveRequests.AsNoTracking()
                            .Include(l => l.User).Include(l => l.LeaveType).Include(l => l.Status)
                            .Where(l => ekip.Contains(l.UserId) && l.Status.Code == "Approved"
                                     && l.StartDate <= haftaBit && l.EndDate >= haftaBas)
                            .OrderBy(l => l.StartDate).ToListAsync(ct);
                        vm.EkiptenIzinliler = izinliler.Select(l => (l.User.FullName, l.StartDate, l.EndDate, l.LeaveType?.Name ?? "")).ToList();
                    }

                    // Yöneticiyseniz: onayınızı bekleyen talepler
                    if (await _izin.YoneticiMiAsync(user.Id))
                    {
                        var n = await _izin.GetEkipBekleyenSayisiAsync(user.Id);
                        if (n > 0)
                            vm.BekleyenIsler.Insert(0, new BekleyenIsVm
                            {
                                Ikon = "fe-user-check",
                                Metin = $"Ekibinizden {n} izin talebi onayınızı bekliyor",
                                Adres = Url.Action("Index", "EkipIzin")!,
                                Oncelik = 1
                            });
                    }
                });

            // ── Masraf ──
            if (vm.MasrafAcik)
                await Guvenli("masraf", async () =>
                {
                    var ayBas = new DateTime(bugun.Year, bugun.Month, 1);
                    var raporlar = await _db.ExpenseReports.AsNoTracking().Include(r => r.ExpenseDetails)
                        .Where(r => r.UserId == user.Id && r.MonthYear >= ayBas.AddMonths(-1) && r.MonthYear < ayBas.AddMonths(1))
                        .ToListAsync(ct);
                    var buAy = raporlar.FirstOrDefault(r => r.MonthYear.Year == bugun.Year && r.MonthYear.Month == bugun.Month);
                    var gecen = raporlar.FirstOrDefault(r => r != buAy);
                    vm.BuAyRaporId = buAy?.Id;
                    vm.BuAyMasraf = buAy?.ExpenseDetails.Sum(e => e.Amount) ?? 0;
                    vm.BuAyKalem = buAy?.ExpenseDetails.Count ?? 0;
                    vm.GecenAyMasraf = gecen?.ExpenseDetails.Sum(e => e.Amount) ?? 0;
                    vm.SonMasraflar = buAy?.ExpenseDetails.OrderByDescending(e => e.Date).ThenByDescending(e => e.Id).Take(3).ToList() ?? new();

                    // Hesap kesim günü yaklaşıyorsa hatırlat
                    var kesim = user.BillingCutoffDay is >= 1 and <= 28 ? user.BillingCutoffDay : 0;
                    if (kesim > 0)
                    {
                        var kesimTarihi = new DateTime(bugun.Year, bugun.Month, kesim);
                        if (kesimTarihi < bugun) kesimTarihi = kesimTarihi.AddMonths(1);
                        var kalan = (kesimTarihi - bugun).Days;
                        if (kalan <= 3)
                            vm.BekleyenIsler.Add(new BekleyenIsVm
                            {
                                Ikon = "fe-file-text",
                                Metin = kalan == 0 ? "Masraf hesap kesimi bugün" : $"Masraf hesap kesimine {kalan} gün",
                                Alt = "Fişlerinizi girmeyi unutmayın",
                                Adres = Url.Action("HizliEkle", "ExpenseReport")!,
                                Oncelik = 1
                            });
                    }
                });

            // ── Zimmet ──
            await Guvenli("zimmet", async () =>
            {
                var kalemler = await _db.AssignmentItems.AsNoTracking()
                    .Include(i => i.Asset).Include(i => i.Assignment)
                    .Where(i => i.ReturnedAtUtc == null && i.Assignment!.Assignee!.UserId == user.Id)
                    .ToListAsync(ct);
                vm.Zimmetlerim = kalemler.Where(i => i.Asset != null)
                    .Select(i => (i.Asset!, i.Assignment!.AssignedAtUtc)).OrderBy(x => x.Item1.Category).ToList();
            });

            // ── Duyurular ──
            await Guvenli("duyuru", async () =>
            {
                var roller = y.Roller;
                vm.Duyurular = (await _db.Duyurular.AsNoTracking()
                        .Where(d => d.YayinBaslangic <= bugun && (d.YayinBitis == null || d.YayinBitis >= bugun))
                        .ToListAsync(ct))
                    .Where(d => d.HedefRol == null || roller.Contains(d.HedefRol))
                    .OrderByDescending(d => d.Onemli).ThenByDescending(d => d.YayinBaslangic).ThenByDescending(d => d.Id)
                    .Take(6).ToList();
            });

            vm.BekleyenIsler = vm.BekleyenIsler.OrderByDescending(b => b.Oncelik).ToList();
            return View(vm);
        }

        /// <summary>Ekip: aynı yöneticiye bağlı çalışma arkadaşları + astlarım. Yoksa aynı departman.</summary>
        private async Task<List<string>> EkipAsync(ApplicationUser user, CancellationToken ct)
        {
            var yoneticim = await _db.UserSupervisors.AsNoTracking().Where(s => s.UserId == user.Id).Select(s => s.SupervisorId).FirstOrDefaultAsync(ct);
            var ekip = await _db.UserSupervisors.AsNoTracking()
                .Where(s => (yoneticim != null && s.SupervisorId == yoneticim) || s.SupervisorId == user.Id)
                .Select(s => s.UserId).ToListAsync(ct);
            if (yoneticim != null) ekip.Add(yoneticim);
            if (ekip.Count == 0 && !string.IsNullOrWhiteSpace(user.Departman))
                ekip = await _db.Users.AsNoTracking().Where(u => u.Departman == user.Departman).Select(u => u.Id).ToListAsync(ct);
            return ekip.Where(id => id != user.Id).Distinct().ToList();
        }

        private async Task Guvenli(string bolum, Func<Task> is_)
        {
            try { await is_(); }
            catch (Exception ex) { _logger.LogWarning(ex, "Ana sayfa {Bolum} bölümü yüklenemedi", bolum); }
        }

        [HttpGet]
        public async Task<IActionResult> TestSyncStok(
            [FromServices] IFizikiSayimSyncService sync,
            [FromServices] IFizikiSayimApiClient api,
            int? hospitalId,
            CancellationToken ct)
        {
            // Önce ping
            var ping = await api.PingAsync(ct);
            if (!ping) return Json(new { success = false, message = "Ping başarısız — API key veya URL yanlış" });

            // Sync et
            var sonuc = await sync.SyncAsync(hospitalId, ct);
            return Json(sonuc);
        }

        [HttpGet]
        public async Task<IActionResult> TestEslesme(
            [FromServices] IFizikiSayimSyncService sync,
            CancellationToken ct)
        {
            var rapor = await sync.TestEslesmeAsync(ct);
            return Json(rapor);
        }

        [HttpGet]
        public async Task<IActionResult> GetTotalExpense()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction("Login", "Account");
            }
            var activeReport = await _expenseService.GetCurrentMonthExpenseAsync(user.Id);
            return Json(new { totalAmount = activeReport });
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
