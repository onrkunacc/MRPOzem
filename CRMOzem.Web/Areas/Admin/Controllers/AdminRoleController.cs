using CRMOzem.Business.Interfaces;
using CRMOzem.Core.Models;
using CRMOzem.Core.Yetki;
using CRMOzem.DataAccess.Context;
using CRMOzem.Web.Areas.Admin.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMOzem.Web.Areas.Admin.Controllers
{
    /// <summary>
    /// Roller ve Yetkiler. Her rol için:
    ///   · hangi sayfaları göreceği işaretlenir (işaretsiz sayfa menüden
    ///     gizlenir ve adresle de açılamaz),
    ///   · role kimlerin gireceği belirlenir.
    /// Yetki Tablosu (Matris) tüm rolleri tek ekranda gösterir.
    /// Yönetici rolünün sayfaları da işaretlenir; yalnızca Kullanıcılar ile Roller ve
    /// Yetkiler ona her zaman açıktır (kimse sistemi kilitleyemesin diye).
    /// </summary>
    [Area("Admin")]
    [Authorize(Roles = "Yönetici")]
    public class AdminRoleController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly IYetkiService _yetki;
        private readonly ApplicationDbContext _db;

        public AdminRoleController(UserManager<ApplicationUser> userManager, RoleManager<IdentityRole> roleManager,
                                   IYetkiService yetki, ApplicationDbContext db)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _yetki = yetki;
            _db = db;
        }

        // ═══ ROL EKRANI ══════════════════════════════════════════

        public async Task<IActionResult> Index(string? id, string? sekme)
        {
            var vm = new RolYetkiVm { Roller = await RolOzetleriAsync(), AktifSekme = sekme };
            vm.Secili = vm.Roller.FirstOrDefault(r => r.Id == id)
                        ?? vm.Roller.FirstOrDefault(r => !r.Yonetici)
                        ?? vm.Roller.FirstOrDefault();
            if (vm.Secili == null) return View(vm);

            var matris = await _yetki.MatrisAsync();
            var acik = matris.TryGetValue(vm.Secili.Id, out var s) ? s : new HashSet<string>();
            var yonetici = vm.Secili.Yonetici;
            vm.Moduller = ModulListesi(sayfa => acik.Contains(sayfa) || (yonetici && SayfaKatalogu.YoneticiKilitliSayfalar.Contains(sayfa)),
                                       sayfa => yonetici && SayfaKatalogu.YoneticiKilitliSayfalar.Contains(sayfa));

            var uyeIds = await _db.UserRoles.Where(ur => ur.RoleId == vm.Secili.Id).Select(ur => ur.UserId).ToListAsync();
            var kullanicilar = await _userManager.Users.AsNoTracking()
                .Where(u => u.IsApproved)
                .Select(u => new RolUyeVm { Id = u.Id, FullName = u.FullName, UserName = u.UserName, Title = u.Title })
                .OrderBy(u => u.FullName).ToListAsync();
            vm.Uyeler = kullanicilar.Where(u => uyeIds.Contains(u.Id)).ToList();
            vm.Adaylar = kullanicilar.Where(u => !uyeIds.Contains(u.Id)).ToList();

            return View(vm);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SayfalariKaydet(string roleId, string[]? sayfa)
        {
            var rol = await _roleManager.FindByIdAsync(roleId);
            if (rol == null) return NotFound();
            // Yönetici rolünün kullanıcı/yetki yönetimi sayfaları servis tarafından her zaman korunur
            await _yetki.RolSayfalariniKaydetAsync(roleId, sayfa ?? Array.Empty<string>());
            TempData["Basari"] = $"{rol.Name} rolünün sayfaları kaydedildi. Değişiklik bu roldeki herkese hemen yansır.";
            return RedirectToAction(nameof(Index), new { id = roleId });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> UyeEkle(string roleId, string[]? userId)
        {
            var rol = await _roleManager.FindByIdAsync(roleId);
            if (rol == null) return NotFound();

            int n = 0;
            foreach (var uid in (userId ?? Array.Empty<string>()).Distinct())
            {
                var u = await _userManager.FindByIdAsync(uid);
                if (u != null && !await _userManager.IsInRoleAsync(u, rol.Name!))
                {
                    await _userManager.AddToRoleAsync(u, rol.Name!);
                    n++;
                }
            }
            _yetki.Gecersizlestir();
            if (n > 0) TempData["Basari"] = $"{n} kişi {rol.Name} rolüne eklendi.";
            return RedirectToAction(nameof(Index), new { id = roleId, sekme = "uyeler" });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> UyeCikar(string roleId, string userId)
        {
            var rol = await _roleManager.FindByIdAsync(roleId);
            var u = await _userManager.FindByIdAsync(userId);
            if (rol == null || u == null) return NotFound();

            if (rol.Name == SayfaKatalogu.YoneticiRolu)
            {
                if (u.Id == _userManager.GetUserId(User))
                {
                    TempData["Hata"] = "Kendinizi Yönetici rolünden çıkaramazsınız.";
                    return RedirectToAction(nameof(Index), new { id = roleId, sekme = "uyeler" });
                }
                if ((await _userManager.GetUsersInRoleAsync(rol.Name)).Count <= 1)
                {
                    TempData["Hata"] = "Sistemde en az bir Yönetici kalmalı.";
                    return RedirectToAction(nameof(Index), new { id = roleId, sekme = "uyeler" });
                }
            }

            await _userManager.RemoveFromRoleAsync(u, rol.Name!);
            _yetki.Gecersizlestir();
            TempData["Basari"] = $"{u.FullName}, {rol.Name} rolünden çıkarıldı.";
            return RedirectToAction(nameof(Index), new { id = roleId, sekme = "uyeler" });
        }

        // ═══ ROL EKLE / SİL ══════════════════════════════════════

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(string roleName, string? kopyaRoleId)
        {
            roleName = (roleName ?? "").Trim();
            if (roleName.Length == 0)
            {
                TempData["Hata"] = "Rol adı boş olamaz.";
                return RedirectToAction(nameof(Index));
            }
            if (await _roleManager.RoleExistsAsync(roleName))
            {
                TempData["Hata"] = $"\"{roleName}\" adında bir rol zaten var.";
                return RedirectToAction(nameof(Index));
            }

            var rol = new IdentityRole(roleName);
            var sonuc = await _roleManager.CreateAsync(rol);
            if (!sonuc.Succeeded)
            {
                TempData["Hata"] = string.Join(" ", sonuc.Errors.Select(e => e.Description));
                return RedirectToAction(nameof(Index));
            }

            if (!string.IsNullOrEmpty(kopyaRoleId))
            {
                var matris = await _yetki.MatrisAsync();
                if (matris.TryGetValue(kopyaRoleId, out var sayfalar))
                    await _yetki.RolSayfalariniKaydetAsync(rol.Id, sayfalar);
            }

            TempData["Basari"] = $"{roleName} rolü oluşturuldu. Şimdi göreceği sayfaları işaretleyin.";
            return RedirectToAction(nameof(Index), new { id = rol.Id });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(string id)
        {
            var rol = await _roleManager.FindByIdAsync(id);
            if (rol == null) return NotFound();

            if (rol.Name == SayfaKatalogu.YoneticiRolu || rol.Name == "Kullanıcı")
            {
                TempData["Hata"] = $"{rol.Name} rolü silinemez.";
                return RedirectToAction(nameof(Index), new { id });
            }
            var uyeSayisi = await _db.UserRoles.CountAsync(ur => ur.RoleId == id);
            if (uyeSayisi > 0)
            {
                TempData["Hata"] = $"{rol.Name} rolünde {uyeSayisi} kişi var. Silmeden önce kişileri rolden çıkarın.";
                return RedirectToAction(nameof(Index), new { id, sekme = "uyeler" });
            }

            await _roleManager.DeleteAsync(rol);   // yetki satırları da silinir (cascade)
            _yetki.Gecersizlestir();
            TempData["Basari"] = $"{rol.Name} rolü silindi.";
            return RedirectToAction(nameof(Index));
        }

        // ═══ YETKİ TABLOSU (tüm roller × sayfalar) ═══════════════

        public async Task<IActionResult> Matris()
        {
            var matris = await _yetki.MatrisAsync();
            var vm = new MatrisVm
            {
                Roller = await RolOzetleriAsync(),
                Moduller = ModulListesi(_ => false)
            };
            foreach (var (roleId, sayfalar) in matris)
                foreach (var s in sayfalar) vm.Isaretli.Add($"{roleId}|{s}");
            return View(vm);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Matris(string[]? h)
        {
            var roller = await _roleManager.Roles.Select(r => r.Id).ToListAsync();
            var hedef = roller.ToDictionary(r => r, _ => new HashSet<string>(StringComparer.OrdinalIgnoreCase));

            foreach (var cift in h ?? Array.Empty<string>())
            {
                var p = cift.Split('|', 2);
                if (p.Length == 2 && hedef.TryGetValue(p[0], out var set)) set.Add(p[1]);
            }

            await _yetki.MatrisKaydetAsync(hedef);
            TempData["Basari"] = "Yetki tablosu kaydedildi.";
            return RedirectToAction(nameof(Matris));
        }

        // Eski bağlantı: kullanıcıya rol atama artık kullanıcı düzenleme ekranında
        public IActionResult AssignRole(string userId) => RedirectToAction("Edit", "AdminUser", new { id = userId });

        // ═══ YARDIMCILAR ═════════════════════════════════════════

        private async Task<List<RolOzetVm>> RolOzetleriAsync()
        {
            var roller = await _roleManager.Roles.AsNoTracking().ToListAsync();
            var uye = await _db.UserRoles.GroupBy(ur => ur.RoleId).Select(g => new { g.Key, N = g.Count() }).ToListAsync();
            var sayfa = await _db.RolSayfaYetkileri.GroupBy(y => y.RoleId).Select(g => new { g.Key, N = g.Count() }).ToListAsync();

            return roller.Select(r => new RolOzetVm
            {
                Id = r.Id,
                Ad = r.Name ?? "",
                Yonetici = r.Name == SayfaKatalogu.YoneticiRolu,
                KullaniciSayisi = uye.FirstOrDefault(x => x.Key == r.Id)?.N ?? 0,
                SayfaSayisi = sayfa.FirstOrDefault(x => x.Key == r.Id)?.N ?? 0
            })
            .OrderBy(r => r.Yonetici ? 0 : 1).ThenBy(r => r.Ad)
            .ToList();
        }

        private static List<ModulSecimVm> ModulListesi(Func<string, bool> secili, Func<string, bool>? kilitli = null) =>
            SayfaKatalogu.Moduller
                .Select(m => new ModulSecimVm
                {
                    Anahtar = m.Anahtar,
                    Baslik = m.Baslik,
                    Ikon = m.Ikon,
                    Sayfalar = SayfaKatalogu.Sayfalar.Where(s => s.Modul == m.Anahtar)
                        .Select(s => new SayfaSecimVm
                        {
                            Anahtar = s.Anahtar,
                            Baslik = s.Baslik,
                            Aciklama = s.Aciklama,
                            Baglantilar = s.Baglantilar.Count > 1 ? string.Join(" · ", s.Baglantilar.Select(b => b.Baslik)) : "",
                            Secili = secili(s.Anahtar),
                            Kilitli = kilitli?.Invoke(s.Anahtar) ?? false
                        }).ToList()
                })
                .Where(m => m.Sayfalar.Count > 0)
                .ToList();
    }
}
