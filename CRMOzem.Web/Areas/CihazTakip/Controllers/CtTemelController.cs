using CRMOzem.Core.Models;
using CRMOzem.Core.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace CRMOzem.Web.Areas.CihazTakip.Controllers
{
    /// <summary>
    /// Cihaz Takip controller'larının ortak tabanı. Sayfa yetkisi ayrıca SayfaKatalogu
    /// ("cihaz.*" sayfaları) üzerinden süzülür; burada izin verilen roller yalnızca üst sınırdır.
    /// </summary>
    [Area("CihazTakip")]
    [Authorize(Roles = "Yönetici,KotaTakip,Muhasebe,Finans")]
    public abstract class CtTemelController : Controller
    {
        protected const long MaksDosya = 10 * 1024 * 1024;
        protected const string XlsxTuru = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

        protected async Task<string?> KullaniciAsync()
        {
            var um = HttpContext.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
            var u = await um.GetUserAsync(User);
            return string.IsNullOrWhiteSpace(u?.FullName) ? User.Identity?.Name : u!.FullName;
        }

        /// <summary>Yüklenen Excel'i denetler; sorun yoksa null döner.</summary>
        protected static string? DosyaDenetle(IFormFile? dosya)
        {
            if (dosya == null || dosya.Length == 0) return "Excel dosyası seçin.";
            if (dosya.Length > MaksDosya) return "Dosya 10 MB'tan büyük olamaz.";
            var uzanti = Path.GetExtension(dosya.FileName).ToLowerInvariant();
            return uzanti is ".xlsx" or ".xlsm" ? null : "Yalnızca .xlsx dosyası yüklenebilir.";
        }

        protected void Bildir(CtSonuc s, string basari)
        {
            if (!s.Basarili) { TempData["Error"] = string.Join(" ", s.Hatalar); return; }
            TempData["SuccessMessage"] = basari;
            if (s.Uyarilar.Count > 0) TempData["Warning"] = string.Join(" ", s.Uyarilar);
        }
    }
}
