using CRMOzem.Business.Interfaces;
using CRMOzem.Core.Yetki;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using System.Security.Claims;

namespace CRMOzem.Web.Yetki
{
    /// <summary>
    /// Katalogdaki bir sayfaya, kullanıcının hiçbir rolü işaretli değilse (ve kişiye
    /// özel açılmamışsa) erişimi keser — adres elle yazılsa bile. Yönetici rolü de
    /// işaretlere tabidir; yalnızca kullanıcı ve yetki yönetimi ona hep açıktır.
    /// Katalogda olmayan sayfalara dokunmaz.
    /// Engellenen istek, mevcut "Erişim Engellendi" akışına gider (AJAX'ta 403).
    /// </summary>
    public class SayfaKilidiFiltresi : IAsyncAuthorizationFilter
    {
        private readonly IYetkiService _yetki;

        public SayfaKilidiFiltresi(IYetkiService yetki) => _yetki = yetki;

        public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            if (context.HttpContext.User?.Identity?.IsAuthenticated != true) return;
            if (context.Result != null) return;

            var rv = context.RouteData.Values;
            var area = rv["area"]?.ToString();
            var controller = rv["controller"]?.ToString();

            // Yönetim ekranları da (Genel Bakış, Kullanıcılar, Roller) artık katalogda
            var sayfa = SayfaKatalogu.RotadanBul(area, controller, rv["action"]?.ToString());
            if (sayfa == null) return;

            var userId = context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
            var y = await _yetki.KullaniciAsync(userId, context.HttpContext.RequestAborted);

            if (!y.Acik(sayfa.Anahtar))
                context.Result = new ForbidResult();
        }
    }
}
