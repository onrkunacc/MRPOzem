using CRMOzem.Business.Interfaces;
using CRMOzem.Core.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace CRMOzem.Web.Areas.CihazTakip.Controllers
{
    /// <summary>Takip dosyaları: hangi tedarikçiyle, hangi kurumlarda, hangi sözleşmelerle.</summary>
    public class DosyaController : CtTemelController
    {
        private readonly ICihazTakipService _svc;
        public DosyaController(ICihazTakipService svc) => _svc = svc;

        public async Task<IActionResult> Index(int? tedarikciId, string? durum, CancellationToken ct)
            => View(await _svc.DosyalarAsync(tedarikciId, durum, ct));

        [HttpGet]
        public async Task<IActionResult> Yeni(CancellationToken ct)
            => View("Form", await _svc.DosyaFormAsync(null, ct));

        [HttpGet]
        public async Task<IActionResult> Duzenle(int id, CancellationToken ct)
        {
            var vm = await _svc.DosyaFormAsync(id, ct);
            return vm == null ? NotFound() : View("Form", vm);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Kaydet(TakipDosyasiFormVm vm, CancellationToken ct)
        {
            vm.HospitalIDler ??= new();
            var s = await _svc.DosyaKaydetAsync(vm, await KullaniciAsync(), ct);
            if (!s.Basarili)
            {
                vm.Hatalar = s.Hatalar;
                await _svc.SeceneklerDoldurAsync(vm, ct);
                return View("Form", vm);
            }
            Bildir(s, vm.Yeni ? "Takip dosyası oluşturuldu." : "Takip dosyası güncellendi.");
            return RedirectToAction(nameof(Detay), new { id = s.Id });
        }

        public async Task<IActionResult> Detay(int id, string? ay, CancellationToken ct)
        {
            DateTime? bas = null;
            if (!string.IsNullOrEmpty(ay) && DateTime.TryParseExact(ay + "-01", "yyyy-MM-dd",
                    System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d))
                bas = d;
            var vm = await _svc.DosyaDetayAsync(id, bas, ct);
            return vm == null ? NotFound() : View(vm);
        }

        /// <summary>Dosyadaki bir hastaneye toplu cihaz ekler.</summary>
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> CihazEkle(CtCihazTopluVm vm, CancellationToken ct)
        {
            var s = await _svc.CihazTopluEkleAsync(vm, await KullaniciAsync(), ct);
            Bildir(s, $"{s.Id} cihaz eklendi.");
            return RedirectToAction(nameof(Detay), null, new { id = vm.TakipDosyasiID }, "hastane-" + vm.HospitalID);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Sil(int id, CancellationToken ct)
        {
            var s = await _svc.DosyaSilAsync(id, ct);
            Bildir(s, "Takip dosyası silindi.");
            return s.Basarili ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Detay), new { id });
        }
    }
}
