using CRMOzem.Business.Interfaces;
using CRMOzem.Core.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace CRMOzem.Web.Areas.CihazTakip.Controllers
{
    /// <summary>Tedarikçi müşteri numarası (Abbott Ship-to) ↔ hastane eşleşmeleri.</summary>
    public class MusteriNoController : CtTemelController
    {
        private readonly ICihazTakipService _svc;
        public MusteriNoController(ICihazTakipService svc) => _svc = svc;

        public async Task<IActionResult> Index(int? tedarikciId, int? hospitalId, CancellationToken ct)
        {
            var vm = await _svc.MusteriNolarAsync(tedarikciId, ct);
            if (hospitalId.HasValue) vm.Form.HospitalID = hospitalId;   // dosya ekranındaki "tanımla" bağlantısından
            return View(vm);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Kaydet(MusteriNoFormVm form, int? listeTedarikciId, CancellationToken ct)
        {
            var s = await _svc.MusteriNoKaydetAsync(form, await KullaniciAsync(), ct);
            if (!s.Basarili)
            {
                var vm = await _svc.MusteriNolarAsync(listeTedarikciId, ct);
                vm.Form = form;
                vm.Hatalar = s.Hatalar;
                return View("Index", vm);
            }
            Bildir(s, form.TedarikciMusteriNoID > 0 ? "Eşleşme güncellendi." : "Müşteri numarası eklendi.");
            return RedirectToAction(nameof(Index), new { tedarikciId = listeTedarikciId });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Sil(int id, int? listeTedarikciId, CancellationToken ct)
        {
            var s = await _svc.MusteriNoSilAsync(id, ct);
            Bildir(s, "Müşteri numarası silindi.");
            return RedirectToAction(nameof(Index), new { tedarikciId = listeTedarikciId });
        }
    }
}
