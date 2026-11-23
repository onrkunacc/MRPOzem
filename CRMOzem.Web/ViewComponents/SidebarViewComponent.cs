using CRMOzem.Business.Interfaces;
using CRMOzem.Core.Models;
using CRMOzem.Web.Yetki;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

/// <summary>
/// Sol menü. Artık rol rol elle yazılmış bloklar yok: menü SayfaKatalogu'ndan,
/// kullanıcının rollerinin AÇIK sayfalarına göre çizilir (Yönetim → Roller ve
/// Yetkiler'de işaretlenenler). Aynı sayfa iki rolden gelse de bir kez görünür.
/// </summary>
public class SidebarViewComponent : ViewComponent
{
    private readonly IYetkiService _yetki;
    private readonly ILeaveService _leaveService;
    private readonly UserManager<ApplicationUser> _userManager;

    public SidebarViewComponent(IYetkiService yetki, ILeaveService leaveService, UserManager<ApplicationUser> userManager)
    {
        _yetki = yetki;
        _leaveService = leaveService;
        _userManager = userManager;
    }

    public async Task<IViewComponentResult> InvokeAsync()
        => View(await MenuOlusturucu.OlusturAsync(UserClaimsPrincipal, ViewContext.RouteData.Values, _yetki, _leaveService, _userManager));
}
