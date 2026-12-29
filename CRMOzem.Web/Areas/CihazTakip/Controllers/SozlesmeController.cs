using CRMOzem.Business.Interfaces;
using CRMOzem.Business.Services;
using CRMOzem.Core.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace CRMOzem.Web.Areas.CihazTakip.Controllers
{
    /// <summary>Sözleşme (proforma) ve faturalama planı kalemleri.</summary>
    public class SozlesmeController : CtTemelController
    {
        private readonly ICihazTakipService _svc;
        public SozlesmeController(ICihazTakipService svc) => _svc = svc;

        [HttpGet]
        public async Task<IActionResult> Yeni(int dosyaId, CancellationToken ct)
        {
            var vm = await _svc.SozlesmeFormAsync(dosyaId, null, ct);
            return vm == null ? NotFound() : View("Form", vm);
        }

        [HttpGet]
        public async Task<IActionResult> Duzenle(int id, CancellationToken ct)
        {
            var vm = await _svc.SozlesmeFormAsync(0, id, ct);
            return vm == null ? NotFound() : View("Form", vm);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Kaydet(SozlesmeFormVm vm, CancellationToken ct)
        {
            vm.Kalemler ??= new();
            var s = await _svc.SozlesmeKaydetAsync(vm, await KullaniciAsync(), ct);
            if (!s.Basarili)
            {
                vm.Hatalar = s.Hatalar;
                if (!await _svc.SozlesmeSecenekleriAsync(vm, ct)) return NotFound();
                return View("Form", vm);
            }
            Bildir(s, vm.Yeni ? "Sözleşme kaydedildi." : "Sözleşme güncellendi.");
            return RedirectToAction("Detay", "Dosya", new { id = vm.TakipDosyasiID });
        }

        /// <summary>Kalemleri Excel'den forma doldurur; kaydetmez.</summary>
        [HttpPost, ValidateAntiForgeryToken]
        [RequestSizeLimit(MaksDosya + 1024 * 1024)]
        public async Task<IActionResult> ExcelOku(SozlesmeFormVm vm, IFormFile? dosya, CancellationToken ct)
        {
            vm.Kalemler ??= new();
            var hata = DosyaDenetle(dosya);
            if (hata != null)
            {
                vm.Hatalar.Add(hata);
            }
            else
            {
                await using var st = dosya!.OpenReadStream();
                await _svc.KalemExcelOkuAsync(vm, st, Path.GetFileName(dosya.FileName), ct);
            }
            if (!await _svc.SozlesmeSecenekleriAsync(vm, ct)) return NotFound();
            ModelState.Clear();
            return View("Form", vm);
        }

        [HttpGet]
        public IActionResult Sablon()
            => File(CihazTakipExcel.KalemSablonu(), XlsxTuru, "Sozlesme_Kalemleri_Sablon.xlsx");

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Sil(int id, int dosyaId, CancellationToken ct)
        {
            var s = await _svc.SozlesmeSilAsync(id, ct);
            Bildir(s, "Sözleşme ve kalemleri silindi.");
            return RedirectToAction("Detay", "Dosya", new { id = s.Id ?? dosyaId });
        }
    }
}
