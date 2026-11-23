using CRMOzem.Business.Interfaces;
using CRMOzem.Core.Models;
using CRMOzem.Web.Yetki;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

/// <summary>
/// Üst çubuktaki kısayol penceresi: kullanıcının açık modüllerine birer kısayol.
/// Sol menüyle aynı kaynaktan (yetki tablosu) gelir.
/// </summary>
public class ModuleViewComponent : ViewComponent
{
    private readonly IYetkiService _yetki;
    private readonly ILeaveService _leaveService;
    private readonly UserManager<ApplicationUser> _userManager;

    public ModuleViewComponent(IYetkiService yetki, ILeaveService leaveService, UserManager<ApplicationUser> userManager)
    {
        _yetki = yetki;
        _leaveService = leaveService;
        _userManager = userManager;
    }

    public async Task<IViewComponentResult> InvokeAsync()
        => View(await MenuOlusturucu.OlusturAsync(UserClaimsPrincipal, ViewContext.RouteData.Values, _yetki, _leaveService, _userManager));
}
