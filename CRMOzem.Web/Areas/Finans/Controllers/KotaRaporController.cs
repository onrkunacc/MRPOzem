using CRMOzem.Business.Interfaces;
using CRMOzem.Core.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CRMOzem.Web.Areas.Finans.Controllers
{
    /// <summary>
    /// Kota Raporlama — yıllık/aylık karşılaştırma, iki dönem arasındaki farkın kaynakları,
    /// proforma birim fiyat değişiklikleri ve gider hesaplarının ay ay karşılaştırması.
    /// </summary>
    [Area("Finans")]
    [Authorize(Roles = "Yönetici,KotaTakip")]
    public class KotaRaporController : Controller
    {
        private readonly IKotaRaporService _svc;

        public KotaRaporController(IKotaRaporService svc) => _svc = svc;

        public async Task<IActionResult> Index([FromQuery] KotaRaporFiltre filtre, CancellationToken ct)
        {
            filtre.Para = filtre.Para == "TL" ? "TL" : "USD";
            var vm = await _svc.BuildAsync(filtre, ct);
            return View(vm);
        }
    }
}
