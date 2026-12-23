using CRMOzem.Core.Models;
using CRMOzem.Core.ViewModels;
using CRMOzem.DataAccess.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMOzem.Web.Areas.Istatistik.Controllers
{
    [Area("Istatistik")]

    [Authorize(Roles = "Yönetici,İstatistik,Lojistik")]
    public class TestController : Controller
    {
        /// <summary>SGK SUT kodu: boşluksuz, büyük harf; boşsa null.</summary>
        private static string? SgkKod(string? kod)
        {
            var a = CRMOzem.Business.Helpers.SutKodu.Anahtar(kod);
            return a == "" ? null : a;
        }

        private readonly ApplicationDbContext _context;

        public TestController(ApplicationDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> Index(
            string? search,
            string? kategori,
            string? platform,
            string? girisTipi,
            CancellationToken ct)
        {
            try
            {
                var query = _context.Tests.AsNoTracking().AsQueryable();

                if (!string.IsNullOrWhiteSpace(search))
                {
                    var s = search.Trim();
                    query = query.Where(t =>
                        t.TestName.Contains(s) ||
                        (t.SutCode != null && t.SutCode.Contains(s)) ||
                        (t.SgkSutKodu != null && t.SgkSutKodu.Contains(s)));
                }

                if (!string.IsNullOrWhiteSpace(kategori))
                    query = query.Where(t => t.Kategori == kategori);

                if (!string.IsNullOrWhiteSpace(platform))
                    query = query.Where(t => t.Platform == platform);

                if (!string.IsNullOrWhiteSpace(girisTipi))
                {
                    if (Enum.TryParse<TestGirisTipi>(girisTipi, out var tipi))
                        query = query.Where(t => t.GirisTipi == tipi);
                }

                var tests = await query
                    .OrderBy(t => t.Platform)
                    .ThenBy(t => t.Kategori)
                    .ThenBy(t => t.TestName)
                    .Select(t => new TestViewModel
                    {
                        TestID = t.TestID,
                        TestName = t.TestName,
                        SutCode = t.SutCode,
                        SgkSutKodu = t.SgkSutKodu,
                        Kategori = t.Kategori,
                        Platform = t.Platform,
                        GirisTipi = t.GirisTipi,
                        KutuBasinaAdet = t.KutuBasinaAdet,
                        GrupAdi = t.AnaTest != null ? t.AnaTest.TestName : null,
                        AltUrunSayisi = t.AltUrunler.Count,
                        AnaTestID = t.AnaTestID
                    })
                    .ToListAsync(ct);

                var istatistik = await _context.MonthlyStatistics.AsNoTracking()
                    .GroupBy(m => m.TestID)
                    .Select(g => new { g.Key, N = g.Count() })
                    .ToDictionaryAsync(x => x.Key, x => x.N, ct);
                foreach (var t in tests)
                {
                    t.Tur = t.AnaTestID.HasValue ? "urun"
                          : t.AltUrunSayisi > 0 || t.Kategori == CRMOzem.Business.Services.TestGrupService.AnaKategori ? "grup"
                          : CRMOzem.Business.Services.TestGrupService.ReaktifMi(t.TestName, t.Kategori) ? "grupsuz"
                          : "diger";
                    t.IstatistikSatir = istatistik.TryGetValue(t.TestID, out var n) ? n : 0;
                }

                ViewBag.Kategoriler = await _context.Tests.AsNoTracking()
                    .Where(t => t.Kategori != null)
                    .Select(t => t.Kategori!)
                    .Distinct()
                    .OrderBy(x => x)
                    .ToListAsync(ct);

                ViewBag.Platformlar = await _context.Tests.AsNoTracking()
                    .Where(t => t.Platform != null)
                    .Select(t => t.Platform!)
                    .Distinct()
                    .OrderBy(x => x)
                    .ToListAsync(ct);

                ViewBag.SelectedSearch = search;
                ViewBag.SelectedKategori = kategori;
                ViewBag.SelectedPlatform = platform;
                ViewBag.SelectedGirisTipi = girisTipi;

                return View(tests);
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Test listesi yüklenemedi: " + ex.Message;
                return View(new List<TestViewModel>());
            }
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View(new TestCreateViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(TestCreateViewModel model, CancellationToken ct)
        {
            try
            {
                if (model.GirisTipi == TestGirisTipi.Kutu &&
                    (!model.KutuBasinaAdet.HasValue || model.KutuBasinaAdet.Value <= 0))
                {
                    ModelState.AddModelError(nameof(model.KutuBasinaAdet),
                        "Kutu tipinde giriş için 'Kutu Başına Adet' zorunludur.");
                }

                if (!ModelState.IsValid)
                    return View(model);

                var test = new Test
                {
                    TestName = model.TestName?.Trim() ?? "",
                    SutCode = model.SutCode?.Trim(),
                    SgkSutKodu = SgkKod(model.SgkSutKodu),
                    Kategori = string.IsNullOrWhiteSpace(model.Kategori) ? null : model.Kategori.Trim(),
                    Platform = string.IsNullOrWhiteSpace(model.Platform) ? null : model.Platform.Trim(),
                    GirisTipi = model.GirisTipi,
                    KutuBasinaAdet = model.GirisTipi == TestGirisTipi.Kutu ? model.KutuBasinaAdet : null
                };

                _context.Tests.Add(test);
                await _context.SaveChangesAsync(ct);

                TempData["SuccessMessage"] = "Test başarıyla eklendi.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Hata oluştu: " + ex.Message;
                return View(model);
            }
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id, CancellationToken ct)
        {
            try
            {
                var test = await _context.Tests.AsNoTracking()
                    .FirstOrDefaultAsync(t => t.TestID == id, ct);

                if (test == null)
                {
                    TempData["Error"] = "Test bulunamadı.";
                    return RedirectToAction(nameof(Index));
                }

                var model = new TestEditViewModel
                {
                    TestID = test.TestID,
                    TestName = test.TestName,
                    SutCode = test.SutCode,
                    SgkSutKodu = test.SgkSutKodu,
                    Kategori = test.Kategori,
                    Platform = test.Platform,
                    GirisTipi = test.GirisTipi,
                    KutuBasinaAdet = test.KutuBasinaAdet
                };

                return View(model);
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Hata oluştu: " + ex.Message;
                return RedirectToAction(nameof(Index));
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(TestEditViewModel model, CancellationToken ct)
        {
            try
            {
                if (model.GirisTipi == TestGirisTipi.Kutu &&
                    (!model.KutuBasinaAdet.HasValue || model.KutuBasinaAdet.Value <= 0))
                {
                    ModelState.AddModelError(nameof(model.KutuBasinaAdet),
                        "Kutu tipinde giriş için 'Kutu Başına Adet' zorunludur.");
                }

                if (!ModelState.IsValid)
                    return View(model);

                var existing = await _context.Tests.FirstOrDefaultAsync(t => t.TestID == model.TestID, ct);
                if (existing == null)
                {
                    TempData["Error"] = "Test bulunamadı.";
                    return RedirectToAction(nameof(Index));
                }

                existing.TestName = model.TestName?.Trim() ?? "";
                existing.SutCode = model.SutCode?.Trim();
                existing.SgkSutKodu = SgkKod(model.SgkSutKodu);
                existing.Kategori = string.IsNullOrWhiteSpace(model.Kategori) ? null : model.Kategori.Trim();
                existing.Platform = string.IsNullOrWhiteSpace(model.Platform) ? null : model.Platform.Trim();
                existing.GirisTipi = model.GirisTipi;
                existing.KutuBasinaAdet = model.GirisTipi == TestGirisTipi.Kutu ? model.KutuBasinaAdet : null;

                await _context.SaveChangesAsync(ct);

                TempData["SuccessMessage"] = "Test başarıyla güncellendi.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Hata oluştu: " + ex.Message;
                return View(model);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id, CancellationToken ct)
        {
            try
            {
                var test = await _context.Tests.FindAsync(new object?[] { id }, ct);
                if (test == null)
                {
                    TempData["Error"] = "Test bulunamadı.";
                    return RedirectToAction(nameof(Index));
                }

                var altUrun = await _context.Tests.CountAsync(t => t.AnaTestID == id, ct);
                if (altUrun > 0)
                {
                    TempData["Error"] = $"Bu test {altUrun} ürünün grubu. Önce Test Grupları ekranından ürünleri gruptan çıkarın.";
                    return RedirectToAction(nameof(Index));
                }

                _context.Tests.Remove(test);
                await _context.SaveChangesAsync(ct);

                TempData["SuccessMessage"] = "Test silindi.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Silme hatası: " + ex.Message;
                return RedirectToAction(nameof(Index));
            }
        }
    }
}