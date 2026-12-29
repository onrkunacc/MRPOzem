using CRMOzem.Business.Interfaces;
using CRMOzem.Core.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace CRMOzem.Web.Areas.CihazTakip.Controllers
{
    /// <summary>Yüklenen faturalardan çıkarılan tanım önerileri (hastane, cihaz, sözleşme, beklenen bedel).</summary>
    public class OneriController : CtTemelController
    {
        private readonly IFaturaKontrolService _svc;
        public OneriController(IFaturaKontrolService svc) => _svc = svc;

        public async Task<IActionResult> Index(int? tedarikciId, CancellationToken ct)
            => View(await _svc.OnerilerAsync(tedarikciId, ct));

        [HttpPost, ValidateAntiForgeryToken]
        [RequestFormLimits(ValueCountLimit = 20000)]
        public async Task<IActionResult> Kaydet(FkOneriKartVm kart, CancellationToken ct)
        {
            var s = await _svc.OneriKaydetAsync(kart, await KullaniciAsync(), ct);
            if (s.Basarili) TempData["SuccessMessage"] = string.Join(" ", s.Uyarilar);
            else TempData["Error"] = $"{kart.MusteriAd ?? kart.MusteriNo}: {string.Join(" ", s.Hatalar.Take(5))}";
            return RedirectToAction(nameof(Index), new { tedarikciId = kart.TedarikciID });
        }

        /// <summary>Faturadan alınan fiyatların proformayla karşılaştırıldığını kaydeder.</summary>
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Dogrula(int sozlesmeId, bool dogrulandi, CancellationToken ct)
        {
            var s = await _svc.SozlesmeDogrulaAsync(sozlesmeId, dogrulandi, await KullaniciAsync(), ct);
            Bildir(s, dogrulandi ? "Sözleşme proformayla doğrulandı." : "Doğrulama geri alındı.");
            return s.Basarili ? RedirectToAction("Detay", "Dosya", new { id = s.Id }) : RedirectToAction("Index", "Dosya");
        }
    }
}
