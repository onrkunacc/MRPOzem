using CRMOzem.Business.Interfaces;
using CRMOzem.Core.Models;
using CRMOzem.Core.Yetki;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace CRMOzem.Web.Yetki
{
    /// <summary>Sol menü ve kısayol penceresi için menüyü kurar.</summary>
    public static class MenuOlusturucu
    {
        public static async Task<MenuVm> OlusturAsync(
            ClaimsPrincipal user, RouteValueDictionary rv,
            IYetkiService _yetki, ILeaveService _leaveService, UserManager<ApplicationUser> _userManager)
        {
            var vm = new MenuVm();
            var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId)) return vm;

            var y = await _yetki.KullaniciAsync(userId);

            string area = rv["area"]?.ToString() ?? "", ctrl = rv["controller"]?.ToString() ?? "", act = rv["action"]?.ToString() ?? "";
            var aktifSayfa = SayfaKatalogu.RotadanBul(area, ctrl, act);

            // Kullanıcılar bağlantısında onay bekleyen sayısı
            int? bekleyen = null;
            if (y.Acik("yonetim.kullanicilar"))
            {
                try { var n = await _userManager.Users.CountAsync(u => !u.IsApproved); bekleyen = n > 0 ? n : null; } catch { }
            }

            // ── Ekip İzinleri için: astı var mı? ──
            bool? supervizor = null;
            async Task<bool> SupervizorMu()
            {
                if (supervizor.HasValue) return supervizor.Value;
                try { supervizor = await _leaveService.YoneticiMiAsync(userId); } catch { supervizor = false; }
                return supervizor.Value;
            }

            // ── Modüller ──
            foreach (var modul in SayfaKatalogu.Moduller)
            {
                var grup = new MenuGrupVm { Anahtar = modul.Anahtar, Baslik = modul.Baslik, Ikon = modul.Ikon };

                foreach (var sayfa in SayfaKatalogu.Sayfalar.Where(s => s.Modul == modul.Anahtar && !s.Gizli))
                {
                    if (!y.Acik(sayfa.Anahtar)) continue;
                    if (sayfa.YalnizSupervizor && !await SupervizorMu()) continue;

                    for (int i = 0; i < sayfa.Baglantilar.Count; i++)
                    {
                        var b = sayfa.Baglantilar[i];
                        grup.Baglantilar.Add(new MenuBaglantiVm
                        {
                            Baslik = b.Baslik,
                            Ikon = i == 0 ? sayfa.Ikon : "fe-chevron-right",
                            Area = b.Area,
                            Controller = b.Controller,
                            Action = b.Action,
                            Rozet = b.Controller == "AdminUser" ? bekleyen : null
                        });
                    }
                }
                if (grup.Baglantilar.Count == 0) continue;

                // Etkin bağlantı: önce birebir action, yoksa aynı sayfanın ilk bağlantısı
                var birebir = grup.Baglantilar.FirstOrDefault(b =>
                    string.Equals(b.Area, area, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(b.Controller, ctrl, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(b.Action, act, StringComparison.OrdinalIgnoreCase));
                if (birebir != null) birebir.Aktif = true;
                else if (aktifSayfa != null && aktifSayfa.Modul == modul.Anahtar && aktifSayfa.AnaBaglanti is { } ab)
                {
                    var ilk = grup.Baglantilar.FirstOrDefault(b => b.Controller == ab.Controller && b.Action == ab.Action && b.Area == ab.Area);
                    if (ilk != null) ilk.Aktif = true;
                }
                grup.Aktif = grup.Baglantilar.Any(b => b.Aktif);

                vm.Gruplar.Add(grup);
            }

            return vm;
        }
    }
}
