using CRMOzem.Business.Interfaces;
using CRMOzem.Business.Services;
using Microsoft.AspNetCore.Mvc;

namespace CRMOzem.Web.Areas.CihazTakip.Controllers
{
    /// <summary>Faturalama planı: tüm takip dosyalarından ay ay beklenen faturalar.</summary>
    public class PlanController : CtTemelController
    {
        private readonly ICihazTakipService _svc;
        public PlanController(ICihazTakipService svc) => _svc = svc;

        public async Task<IActionResult> Index(int? yil, int? tedarikciId, int? hospitalId, bool kalemli = false, CancellationToken ct = default)
            => View(await _svc.PlanAsync(yil ?? DateTime.Today.Year, tedarikciId, hospitalId, kalemli, ct));

        public async Task<IActionResult> Excel(int? yil, int? tedarikciId, int? hospitalId, bool kalemli = true, CancellationToken ct = default)
        {
            var vm = await _svc.PlanAsync(yil ?? DateTime.Today.Year, tedarikciId, hospitalId, kalemli, ct);
            var filtre = new List<string> { $"{vm.Yil} yılı" };
            if (vm.TedarikciID.HasValue) filtre.Add(vm.Tedarikciler.FirstOrDefault(t => t.Id == vm.TedarikciID)?.Ad ?? "");
            if (vm.HospitalID.HasValue) filtre.Add(vm.Hastaneler.FirstOrDefault(h => h.Id == vm.HospitalID)?.Ad ?? "");
            filtre.Add($"oluşturma {DateTime.Now:dd.MM.yyyy HH:mm}");
            var bytes = CihazTakipExcel.PlanExcel(vm.Tablo, "Faturalama Planı — beklenen faturalar", string.Join(" · ", filtre.Where(f => f != "")));
            return File(bytes, XlsxTuru, $"Faturalama_Plani_{vm.Yil}.xlsx");
        }
    }
}
