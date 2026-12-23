using CRMOzem.Business.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace CRMOzem.Web.Areas.Istatistik.Controllers
{
    [Area("Istatistik")]
    public class SutPointController : Controller
    {
        private readonly ISutPointService _service;

        public SutPointController(ISutPointService service)
        {
            _service = service;
        }

        [HttpGet]
        public async Task<IActionResult> Index(int? year)
        {
            int y = year ?? DateTime.Now.Year;
            var vm = await _service.GetAsync(y);
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save(int year, int[] testId, string[] point, string[]? sgk)
        {
            var dict = new Dictionary<int, decimal?>();
            Dictionary<int, string?>? kodlar = sgk != null && sgk.Length == testId.Length ? new() : null;

            for (int i = 0; i < testId.Length; i++)
            {
                dict[testId[i]] = PuanOku(i < point.Length ? point[i] : null);
                if (kodlar != null) kodlar[testId[i]] = sgk![i];
            }

            await _service.SaveAsync(year, dict, kodlar);
            TempData["SuccessMessage"] = $"{year} SUT puanları ve SUT kodları kaydedildi.";
            return RedirectToAction(nameof(Index), new { year });
        }

        /// <summary>"65,61" · "1.234,56" · "65.61" → sayı; boş/hatalı → null.</summary>
        private static decimal? PuanOku(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var s = raw.Trim().Replace(" ", "");
            if (s.Contains(',')) s = s.Replace(".", "").Replace(',', '.');           // TR: 1.234,56
            else if (s.Count(c => c == '.') > 1) s = s.Replace(".", "");             // 1.234.567
            return decimal.TryParse(s, System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : null;
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CopyFrom(int fromYear, int toYear, bool overwrite = false)
        {
            await _service.CopyFromYearAsync(fromYear, toYear, overwrite);
            return RedirectToAction(nameof(Index), new { year = toYear });
        }
    }
}
