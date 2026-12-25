using CRMOzem.Business.Interfaces;
using CRMOzem.Core.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CRMOzem.Web.Areas.Istatistik.Controllers
{
    /// <summary>
    /// Test grupları: istatistik testi (TSH) altında ürünler/referanslar
    /// (Alinity/Architect, büyük/küçük kutu). İstatistik yalnızca gruba girilir.
    /// </summary>
    [Area("Istatistik")]
    [Authorize(Roles = "Yönetici,İstatistik,Lojistik")]
    public class TestGrupController : Controller
    {
        private readonly ITestGrupService _svc;
        public TestGrupController(ITestGrupService svc) => _svc = svc;

        public async Task<IActionResult> Index(string? ara, CancellationToken ct)
            => View(await _svc.SayfaAsync(ara, ct));

        /// <summary>Gruba almadan önce ne taşınacağını gösterir; hiçbir şeyi değiştirmez.</summary>
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Onizle(TgIstekVm istek, CancellationToken ct)
            => View(await _svc.OnizleAsync(istek ?? new TgIstekVm(), ct));

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> GrubaAl(TgIstekVm istek, CancellationToken ct)
        {
            var s = await _svc.GrubaAlAsync(istek ?? new TgIstekVm(), ct);
            if (!s.Basarili)
            {
                TempData["Error"] = string.Join(" ", s.Hatalar);
                return RedirectToAction(nameof(Index));
            }
            TempData["SuccessMessage"] = s.Mesaj;
            return RedirectToAction(nameof(Index), null, $"grup-{s.AnaTestID}");
        }

        /// <summary>İşaretli önerilerin hepsini tek sayfada özetler; hiçbir şeyi değiştirmez.</summary>
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> TopluOnizle(TgTopluIstekVm istek, CancellationToken ct)
        {
            var secili = Secilenler(istek);
            if (secili.Count == 0)
            {
                TempData["Error"] = "Gruba alınacak öneri seçin.";
                return RedirectToAction(nameof(Index));
            }
            return View(await _svc.TopluOnizleAsync(secili, ct));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> TopluGrubaAl(TgTopluIstekVm istek, CancellationToken ct)
        {
            var secili = Secilenler(istek);
            if (secili.Count == 0)
            {
                TempData["Error"] = "Gruba alınacak grup yok.";
                return RedirectToAction(nameof(Index));
            }
            var s = await _svc.TopluGrubaAlAsync(secili, ct);
            var tamam = s.Sonuclar.Where(x => x.Basarili).ToList();
            if (tamam.Count > 0)
                TempData["SuccessMessage"] = $"{tamam.Count} grup işlendi: {tamam.Sum(x => x.UrunSayisi)} ürün gruba alındı"
                    + (tamam.Sum(x => x.TasinanIstatistik) is var n && n > 0 ? $", {n} istatistik satırı taşındı." : ".");
            var hatalar = s.Sonuclar.SelectMany(x => x.Hatalar).ToList();
            if (hatalar.Count > 0)
                TempData["Error"] = $"{s.Sonuclar.Count - tamam.Count} grup alınamadı: " + string.Join(" ", hatalar);
            return RedirectToAction(nameof(Index));
        }

        private static List<TgIstekVm> Secilenler(TgTopluIstekVm? istek) =>
            (istek?.Gruplar ?? new())
                .Where(g => g.Secili && g.UrunIdler.Count > 0)
                .Select(g => new TgIstekVm { Ad = g.Ad, AnaTestID = g.AnaTestID, UrunIdler = g.UrunIdler })
                .ToList();

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> GruptanCikar(int id, CancellationToken ct)
        {
            var s = await _svc.GruptanCikarAsync(id, ct);
            if (s.Basarili) TempData["SuccessMessage"] = s.Mesaj; else TempData["Error"] = string.Join(" ", s.Hatalar);
            return RedirectToAction(nameof(Index), null, s.AnaTestID.HasValue ? $"grup-{s.AnaTestID}" : null);
        }

        /// <summary>Sürükle-bırak taşıma. Sonuç mesajı TempData'ya da yazılır; sayfa yenilenince görünür.</summary>
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Tasi(int urunId, int? hedefId, CancellationToken ct)
        {
            var s = await _svc.TasiAsync(urunId, hedefId, ct);
            if (s.Basarili) TempData["SuccessMessage"] = s.Mesaj; else TempData["Error"] = string.Join(" ", s.Hatalar);
            return Json(new { basarili = s.Basarili, mesaj = s.Basarili ? s.Mesaj : string.Join(" ", s.Hatalar), grupId = s.AnaTestID });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> GrupSil(int id, int? hedefUrunId, CancellationToken ct)
        {
            var s = await _svc.GrupSilAsync(id, hedefUrunId, ct);
            if (s.Basarili)
            {
                TempData["SuccessMessage"] = s.Mesaj;
                return RedirectToAction(nameof(Index));
            }
            TempData["Error"] = string.Join(" ", s.Hatalar);
            return RedirectToAction(nameof(Index), null, $"grup-{id}");
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> AdDegistir(int id, string? ad, CancellationToken ct)
        {
            var s = await _svc.AdDegistirAsync(id, ad, ct);
            if (s.Basarili) TempData["SuccessMessage"] = s.Mesaj; else TempData["Error"] = string.Join(" ", s.Hatalar);
            return RedirectToAction(nameof(Index), null, $"grup-{id}");
        }
    }
}
