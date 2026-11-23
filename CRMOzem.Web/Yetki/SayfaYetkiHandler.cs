using CRMOzem.Business.Interfaces;
using CRMOzem.Core.Yetki;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Http;
using System.Security.Claims;

namespace CRMOzem.Web.Yetki
{
    /// <summary>
    /// Controller'lardaki [Authorize(Roles = "...")] listesini yetki tablosuyla
    /// genişletir: Yönetici bir rolü bir sayfaya işaretlediyse, o rol
    /// controller'ın listesinde yazmasa da sayfayı açabilir. Böylece yeni yetki
    /// vermek için koda dokunmak gerekmez.
    ///
    /// Yetkiyi KALDIRMA işini <see cref="SayfaKilidiFiltresi"/> yapar.
    /// </summary>
    public class SayfaYetkiHandler : AuthorizationHandler<RolesAuthorizationRequirement>
    {
        private readonly IYetkiService _yetki;

        public SayfaYetkiHandler(IYetkiService yetki) => _yetki = yetki;

        protected override async Task HandleRequirementAsync(
            AuthorizationHandlerContext context, RolesAuthorizationRequirement requirement)
        {
            if (context.User?.Identity?.IsAuthenticated != true) return;

            var http = context.Resource as HttpContext
                       ?? (context.Resource as Microsoft.AspNetCore.Mvc.Filters.AuthorizationFilterContext)?.HttpContext;
            if (http == null) return;

            var rv = http.Request.RouteValues;
            var sayfa = SayfaKatalogu.RotadanBul(
                rv["area"]?.ToString(), rv["controller"]?.ToString(), rv["action"]?.ToString());
            if (sayfa == null) return;   // katalogda yok → eski kural geçerli

            var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
            var y = await _yetki.KullaniciAsync(userId);
            if (y.Acik(sayfa.Anahtar)) context.Succeed(requirement);
        }
    }
}
