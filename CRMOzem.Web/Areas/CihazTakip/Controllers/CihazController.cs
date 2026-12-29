using CRMOzem.Business.Interfaces;
using CRMOzem.Business.Services;
using CRMOzem.Core.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace CRMOzem.Web.Areas.CihazTakip.Controllers
{
    /// <summary>Cihazlar (seri no), kurum yerleşimleri ve seri listesi içe aktarımı.</summary>
    public class CihazController : CtTemelController
    {
        private readonly ICihazTakipService _svc;
        public CihazController(ICihazTakipService svc) => _svc = svc;

        public async Task<IActionResult> Index(int? tedarikciId, int? hospitalId, CancellationToken ct)
            => View(await _svc.CihazlarAsync(tedarikciId, hospitalId, ct));

        [HttpGet]
        public async Task<IActionResult> Yeni(int? hospitalId, int? dosyaId, CancellationToken ct)
            => View("Form", await _svc.CihazFormAsync(null, hospitalId, dosyaId, ct));

        [HttpGet]
        public async Task<IActionResult> Duzenle(int id, CancellationToken ct)
        {
            var vm = await _svc.CihazFormAsync(id, null, null, ct);
            return vm == null ? NotFound() : View("Form", vm);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Kaydet(CtCihazFormVm vm, CancellationToken ct)
        {
            var s = await _svc.CihazKaydetAsync(vm, await KullaniciAsync(), ct);
            if (!s.Basarili)
            {
                vm.Hatalar = s.Hatalar;
                await _svc.SeceneklerDoldurAsync(vm, ct);
                return View("Form", vm);
            }
            Bildir(s, vm.Yeni ? "Cihaz kaydedildi." : "Cihaz güncellendi.");
            return RedirectToAction(nameof(Detay), new { id = s.Id });
        }

        public async Task<IActionResult> Detay(int id, CancellationToken ct)
        {
            var vm = await _svc.CihazDetayAsync(id, ct);
            return vm == null ? NotFound() : View(vm);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Yerlestir(CtYerlesimFormVm vm, CancellationToken ct)
        {
            var s = await _svc.YerlestirAsync(vm, await KullaniciAsync(), ct);
            Bildir(s, "Yerleşim kaydedildi.");
            return RedirectToAction(nameof(Detay), new { id = vm.CihazID });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> YerlesimKapat(int id, int cihazId, DateTime? bitis, CancellationToken ct)
        {
            var s = bitis.HasValue ? await _svc.YerlesimiKapatAsync(id, bitis.Value, ct) : CtSonuc.Hata("Bitiş tarihi seçin.");
            Bildir(s, "Yerleşim kapatıldı; cihaz artık bu kurumda görünmez.");
            return RedirectToAction(nameof(Detay), new { id = cihazId });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> YerlesimSil(int id, int cihazId, CancellationToken ct)
        {
            var s = await _svc.YerlesimSilAsync(id, ct);
            Bildir(s, "Yerleşim kaydı silindi.");
            return RedirectToAction(nameof(Detay), new { id = cihazId });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Sil(int id, CancellationToken ct)
        {
            var s = await _svc.CihazSilAsync(id, ct);
            Bildir(s, "Cihaz silindi.");
            return s.Basarili ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Detay), new { id });
        }

        [HttpGet]
        public IActionResult Sablon()
            => File(CihazTakipExcel.CihazSablonu(), XlsxTuru, "Cihaz_Listesi_Sablon.xlsx");

        [HttpPost, ValidateAntiForgeryToken]
        [RequestSizeLimit(MaksDosya + 1024 * 1024)]
        public async Task<IActionResult> ExcelYukle(IFormFile? dosya, int tedarikciId, CancellationToken ct)
        {
            var hata = DosyaDenetle(dosya);
            CtCihazAktarimSonucVm vm;
            if (hata != null)
            {
                vm = new CtCihazAktarimSonucVm { DosyaAdi = dosya?.FileName ?? "" };
                vm.Hatalar.Add(hata);
            }
            else
            {
                await using var st = dosya!.OpenReadStream();
                vm = await _svc.CihazExcelAktarAsync(st, Path.GetFileName(dosya.FileName), tedarikciId, await KullaniciAsync(), ct);
            }
            return View("Aktarim", vm);
        }
    }
}
