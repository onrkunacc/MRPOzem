using CRMOzem.Business.Interfaces;
using CRMOzem.Core.Models;
using CRMOzem.Core.Yetki;
using CRMOzem.DataAccess.Context;
using CRMOzem.Web.Areas.Admin;
using CRMOzem.Web.Controllers;
using CRMOzem.Web.Areas.Admin.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMOzem.Web.Areas.Admin.Controllers
{
    /// <summary>
    /// Kullanıcılar: liste, yeni, düzenle (çoklu rol), onay, silme.
    /// Bir kullanıcıya birden çok rol verilebilir; kişi rollerinin AÇTIĞI
    /// sayfaların hepsini görür (Roller ve Yetkiler ekranı).
    /// </summary>
    [Area("Admin")]
    [Authorize(Roles = "Yönetici")]
    public class AdminUserController : Controller
    {
        private const int SayfaBoyu = 25;

        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly IYetkiService _yetki;
        private readonly ApplicationDbContext _db;

        public AdminUserController(UserManager<ApplicationUser> userManager, RoleManager<IdentityRole> roleManager,
                                   IYetkiService yetki, ApplicationDbContext db)
        {
            _db = db;
            _userManager = userManager;
            _roleManager = roleManager;
            _yetki = yetki;
        }

        // ═══ LİSTE ═══════════════════════════════════════════════

        public async Task<IActionResult> Index(string? q, string? rol, string sekme = "aktif", int sayfa = 1)
        {
            var kullanicilar = await _userManager.Users.AsNoTracking()
                .Select(u => new KullaniciSatirVm
                {
                    Id = u.Id,
                    FullName = u.FullName,
                    UserName = u.UserName,
                    Title = u.Title,
                    Email = u.Email,
                    IsApproved = u.IsApproved,
                    AktifCalisan = u.IstenCikisTarihi == null || u.IstenCikisTarihi > DateTime.Today
                })
                .ToListAsync();

            var rolHaritasi = await KullaniciRolleriAsync();
            var ozelSayilar = await _yetki.KullaniciOzelSayilariAsync();
            foreach (var k in kullanicilar)
            {
                k.Roller = rolHaritasi.TryGetValue(k.Id, out var r) ? r : new List<string>();
                if (ozelSayilar.TryGetValue(k.Id, out var o)) { k.OzelAcik = o.Acik; k.OzelKapali = o.Kapali; }
            }

            var vm = new KullaniciListeVm
            {
                Q = q,
                Rol = rol,
                Sekme = sekme,
                TumRoller = await _roleManager.Roles.Select(r => r.Name!).OrderBy(n => n).ToListAsync(),
                BekleyenSayisi = kullanicilar.Count(k => !k.IsApproved),
                AktifSayisi = kullanicilar.Count(k => k.IsApproved && k.AktifCalisan),
                AyrilanSayisi = kullanicilar.Count(k => k.IsApproved && !k.AktifCalisan),
            };

            IEnumerable<KullaniciSatirVm> liste = sekme switch
            {
                "bekleyen" => kullanicilar.Where(k => !k.IsApproved),
                "ayrilan" => kullanicilar.Where(k => k.IsApproved && !k.AktifCalisan),
                _ => kullanicilar.Where(k => k.IsApproved && k.AktifCalisan)
            };

            if (!string.IsNullOrWhiteSpace(q))
            {
                var tr = new System.Globalization.CultureInfo("tr-TR");
                var aranan = q.Trim().ToLower(tr);
                liste = liste.Where(k =>
                    (k.FullName ?? "").ToLower(tr).Contains(aranan)
                    || (k.UserName ?? "").ToLower(tr).Contains(aranan)
                    || (k.Title ?? "").ToLower(tr).Contains(aranan)
                    || (k.Email ?? "").ToLower(tr).Contains(aranan));
            }
            if (!string.IsNullOrEmpty(rol))
                liste = rol == "__rolsuz"
                    ? liste.Where(k => k.Roller.Count == 0)
                    : liste.Where(k => k.Roller.Contains(rol));

            var sirali = liste.OrderBy(k => k.FullName).ToList();
            vm.ToplamKayit = sirali.Count;
            vm.ToplamSayfa = Math.Max(1, (int)Math.Ceiling(sirali.Count / (double)SayfaBoyu));
            vm.Sayfa = Math.Clamp(sayfa, 1, vm.ToplamSayfa);
            vm.Satirlar = sirali.Skip((vm.Sayfa - 1) * SayfaBoyu).Take(SayfaBoyu).ToList();

            return View(vm);
        }

        // Eski bağlantılar
        public IActionResult PendingApprovals() => RedirectToAction(nameof(Index), new { sekme = "bekleyen" });

        // ═══ YENİ ════════════════════════════════════════════════

        public async Task<IActionResult> Create()
        {
            var vm = new KullaniciFormVm { SeciliRoller = new List<string> { "Kullanıcı" } };
            await RolleriDoldurAsync(vm);
            return View("Form", vm);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(KullaniciFormVm vm)
        {
            if (string.IsNullOrWhiteSpace(vm.Sifre))
                ModelState.AddModelError(nameof(vm.Sifre), "Yeni kullanıcı için şifre gerekli.");
            else if (SifreKurali.Kontrol(vm.Sifre, vm.UserName) is string sh)
                ModelState.AddModelError(nameof(vm.Sifre), sh);

            if (ModelState.IsValid)
            {
                var user = new ApplicationUser
                {
                    FullName = vm.FullName.Trim(),
                    UserName = vm.UserName.Trim(),
                    Title = vm.Title,
                    Email = vm.Email,
                    PhoneNumber = vm.PhoneNumber,
                    IsApproved = vm.IsApproved
                };

                var sonuc = await _userManager.CreateAsync(user, vm.Sifre!);
                if (sonuc.Succeeded)
                {
                    var roller = await GecerliRollerAsync(vm.SeciliRoller);
                    if (roller.Count > 0) await _userManager.AddToRolesAsync(user, roller);
                    await _yetki.KullaniciOzelKaydetAsync(user.Id, OzelAyarlar(vm));
                    _yetki.Gecersizlestir();

                    TempData["Basari"] = $"{user.FullName} eklendi.";
                    return RedirectToAction(nameof(Index));
                }
                foreach (var e in sonuc.Errors) ModelState.AddModelError("", Turkce(e));
            }

            await RolleriDoldurAsync(vm);
            return View("Form", vm);
        }

        // ═══ DÜZENLE ═════════════════════════════════════════════

        public async Task<IActionResult> Edit(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            var vm = new KullaniciFormVm
            {
                Id = user.Id,
                FullName = user.FullName,
                UserName = user.UserName ?? "",
                Title = user.Title,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                IsApproved = user.IsApproved,
                SeciliRoller = (await _userManager.GetRolesAsync(user)).ToList(),
                Ozel = (await _yetki.KullaniciOzelAsync(user.Id)).ToDictionary(k => k.Key, k => k.Value ? "ac" : "kapat")
            };
            await RolleriDoldurAsync(vm);
            if (!vm.KendisiMi) vm.SilinecekKayitlar = await KullaniciSilici.OzetAsync(_db, user.Id);
            return View("Form", vm);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(KullaniciFormVm vm)
        {
            var user = await _userManager.FindByIdAsync(vm.Id ?? "");
            if (user == null) return NotFound();

            var kendisi = user.Id == _userManager.GetUserId(User);
            var istenen = await GecerliRollerAsync(vm.SeciliRoller);
            var mevcut = (await _userManager.GetRolesAsync(user)).ToList();

            // Kendini kilitleme ve son yöneticiyi kaldırma koruması
            if (mevcut.Contains(SayfaKatalogu.YoneticiRolu) && !istenen.Contains(SayfaKatalogu.YoneticiRolu))
            {
                if (kendisi)
                    ModelState.AddModelError("", "Kendi Yönetici rolünüzü kaldıramazsınız.");
                else if ((await _userManager.GetUsersInRoleAsync(SayfaKatalogu.YoneticiRolu)).Count <= 1)
                    ModelState.AddModelError("", "Sistemde en az bir Yönetici kalmalı.");
            }
            if (kendisi && !vm.IsApproved)
                ModelState.AddModelError("", "Kendi hesabınızın onayını kaldıramazsınız.");
            if (!string.IsNullOrWhiteSpace(vm.Sifre) && SifreKurali.Kontrol(vm.Sifre, vm.UserName) is string sh)
                ModelState.AddModelError(nameof(vm.Sifre), sh);

            if (ModelState.IsValid)
            {
                user.FullName = vm.FullName.Trim();
                user.Title = vm.Title;
                user.Email = vm.Email;
                user.PhoneNumber = vm.PhoneNumber;
                user.IsApproved = vm.IsApproved;
                if (!string.Equals(user.UserName, vm.UserName.Trim(), StringComparison.Ordinal))
                    user.UserName = vm.UserName.Trim();

                var sonuc = await _userManager.UpdateAsync(user);
                if (sonuc.Succeeded && !string.IsNullOrWhiteSpace(vm.Sifre))
                {
                    var token = await _userManager.GeneratePasswordResetTokenAsync(user);
                    sonuc = await _userManager.ResetPasswordAsync(user, token, vm.Sifre);
                }

                if (sonuc.Succeeded)
                {
                    var cikar = mevcut.Except(istenen).ToList();
                    var ekle = istenen.Except(mevcut).ToList();
                    if (cikar.Count > 0) await _userManager.RemoveFromRolesAsync(user, cikar);
                    if (ekle.Count > 0) await _userManager.AddToRolesAsync(user, ekle);
                    await _yetki.KullaniciOzelKaydetAsync(user.Id, OzelAyarlar(vm));
                    _yetki.Gecersizlestir();

                    TempData["Basari"] = $"{user.FullName} kaydedildi.";
                    return RedirectToAction(nameof(Index), new { sekme = user.IsApproved ? "aktif" : "bekleyen" });
                }
                foreach (var e in sonuc.Errors) ModelState.AddModelError("", Turkce(e));
            }

            vm.KendisiMi = kendisi;
            await RolleriDoldurAsync(vm);
            return View("Form", vm);
        }

        // ═══ ONAY / SİLME ════════════════════════════════════════

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ApproveUser(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user != null)
            {
                user.IsApproved = true;
                await _userManager.UpdateAsync(user);
                if ((await _userManager.GetRolesAsync(user)).Count == 0)
                    await _userManager.AddToRoleAsync(user, "Kullanıcı");
                _yetki.Gecersizlestir();
                TempData["Basari"] = $"{user.FullName} onaylandı.";
            }
            return RedirectToAction(nameof(Index), new { sekme = "bekleyen" });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> RejectUser(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user != null && !user.IsApproved)
            {
                await _userManager.DeleteAsync(user);
                TempData["Basari"] = $"{user.FullName} başvurusu reddedildi.";
            }
            return RedirectToAction(nameof(Index), new { sekme = "bekleyen" });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            if (user.Id == _userManager.GetUserId(User))
            {
                TempData["Hata"] = "Kendi hesabınızı silemezsiniz.";
                return RedirectToAction(nameof(Edit), new { id });
            }
            if (await _userManager.IsInRoleAsync(user, SayfaKatalogu.YoneticiRolu)
                && (await _userManager.GetUsersInRoleAsync(SayfaKatalogu.YoneticiRolu)).Count <= 1)
            {
                TempData["Hata"] = "Sistemdeki son Yönetici silinemez.";
                return RedirectToAction(nameof(Edit), new { id });
            }

            try
            {
                // Masraf raporları, izin talepleri, eğitim kayıtları vb. kişiyle birlikte silinir
                var sonuc = await KullaniciSilici.SilAsync(_db, _userManager, user);
                if (!sonuc.Succeeded) throw new InvalidOperationException(string.Join(" ", sonuc.Errors.Select(e => e.Description)));
                _yetki.Gecersizlestir();
                TempData["Basari"] = $"{user.FullName} ve ona bağlı kayıtlar silindi.";
            }
            catch (Exception ex)
            {
                TempData["Hata"] = $"{user.FullName} silinemedi, hiçbir kayıt değişmedi. Hata: {ex.GetBaseException().Message}";
                return RedirectToAction(nameof(Edit), new { id });
            }
            return RedirectToAction(nameof(Index));
        }

        // ═══ ŞİFRE GÜVENLİĞİ ═════════════════════════════════════

        /// <summary>Hâlâ varsayılan şifreyi (ozem123) kullanan hesaplar.</summary>
        public async Task<IActionResult> SifreGuvenligi([FromServices] IConfiguration config)
        {
            var varsayilanlar = new[] { "ozem123", config["Seed:IlkSifre"] }
                .Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList();

            var kullanicilar = await _userManager.Users.Where(u => u.IsApproved).OrderBy(u => u.FullName).ToListAsync();
            var rolHaritasi = await KullaniciRolleriAsync();
            var riskli = new List<KullaniciSatirVm>();
            foreach (var u in kullanicilar)
            {
                foreach (var v in varsayilanlar)
                {
                    if (await _userManager.CheckPasswordAsync(u, v!))
                    {
                        riskli.Add(new KullaniciSatirVm
                        {
                            Id = u.Id,
                            FullName = u.FullName,
                            UserName = u.UserName,
                            Title = u.Title,
                            IsApproved = true,
                            AktifCalisan = u.IstenCikisTarihi == null || u.IstenCikisTarihi > DateTime.Today,
                            Roller = rolHaritasi.TryGetValue(u.Id, out var r) ? r : new()
                        });
                        break;
                    }
                }
            }
            ViewBag.Toplam = kullanicilar.Count;
            return View(riskli);
        }

        /// <summary>
        /// Seçilen hesaplara rastgele yeni şifre verir ve şifreleri BİR KEZ gösterir
        /// (hiçbir yerde saklanmaz). Kendi hesabınız listeye alınmaz.
        /// </summary>
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> TopluSifirla(string[]? userId)
        {
            var ben = _userManager.GetUserId(User);
            var sonuc = new List<(string FullName, string? UserName, string Sifre)>();
            foreach (var id in (userId ?? Array.Empty<string>()).Distinct().Where(x => x != ben))
            {
                var u = await _userManager.FindByIdAsync(id);
                if (u == null) continue;
                var yeni = SifreKurali.Uret();
                var token = await _userManager.GeneratePasswordResetTokenAsync(u);
                var r = await _userManager.ResetPasswordAsync(u, token, yeni);
                if (r.Succeeded)
                {
                    await _userManager.UpdateSecurityStampAsync(u);   // açık oturumları kapatır
                    sonuc.Add((u.FullName, u.UserName, yeni));
                }
            }
            Response.Headers["Cache-Control"] = "no-store";
            return View("YeniSifreler", sonuc);
        }

        // ═══ YARDIMCILAR ═════════════════════════════════════════

        private async Task<Dictionary<string, List<string>>> KullaniciRolleriAsync()
        {
            var satirlar = await (from ur in _db.UserRoles.AsNoTracking()
                                  join r in _db.Roles.AsNoTracking() on ur.RoleId equals r.Id
                                  select new { ur.UserId, r.Name }).ToListAsync();
            return satirlar.GroupBy(x => x.UserId)
                           .ToDictionary(g => g.Key, g => g.Select(x => x.Name ?? "")
                               .OrderBy(n => n == SayfaKatalogu.YoneticiRolu ? 0 : 1).ThenBy(n => n).ToList());
        }

        private async Task<List<string>> GecerliRollerAsync(IEnumerable<string>? secilen)
        {
            var tum = await _roleManager.Roles.Select(r => r.Name!).ToListAsync();
            return (secilen ?? Enumerable.Empty<string>()).Where(tum.Contains).Distinct().ToList();
        }

        private static Dictionary<string, bool> OzelAyarlar(KullaniciFormVm vm) =>
            (vm.Ozel ?? new()).Where(k => k.Value == "ac" || k.Value == "kapat")
                .ToDictionary(k => k.Key, k => k.Value == "ac", StringComparer.OrdinalIgnoreCase);

        private async Task RolleriDoldurAsync(KullaniciFormVm vm)
        {
            var roller = await _roleManager.Roles.AsNoTracking().OrderBy(r => r.Name).ToListAsync();
            var matris = await _yetki.MatrisAsync();

            vm.RolSayfalari = roller
                .ToDictionary(r => r.Name!, r => matris.TryGetValue(r.Id, out var s) ? s.ToList() : new List<string>());
            vm.Moduller = SayfaKatalogu.Moduller
                .Select(m => new ModulSecimVm
                {
                    Anahtar = m.Anahtar,
                    Baslik = m.Baslik,
                    Ikon = m.Ikon,
                    Sayfalar = SayfaKatalogu.Sayfalar.Where(p => p.Modul == m.Anahtar)
                        .Select(p => new SayfaSecimVm { Anahtar = p.Anahtar, Baslik = p.Baslik, Aciklama = p.Aciklama }).ToList()
                }).Where(m => m.Sayfalar.Count > 0).ToList();
            vm.KendisiMi = vm.Id != null && vm.Id == _userManager.GetUserId(User);

            vm.Roller = roller
                .OrderBy(r => r.Name == SayfaKatalogu.YoneticiRolu ? 0 : 1).ThenBy(r => r.Name)
                .Select(r =>
                {
                    var secim = new RolSecimVm { Ad = r.Name!, Secili = vm.SeciliRoller.Contains(r.Name!) };
                    var sayfalar = matris.TryGetValue(r.Id, out var s) ? s : new HashSet<string>();
                    if (r.Name == SayfaKatalogu.YoneticiRolu)
                    {
                        foreach (var k in SayfaKatalogu.YoneticiKilitliSayfalar) sayfalar.Add(k);
                        if (vm.KendisiMi && secim.Secili) { secim.Kilitli = true; secim.KilitNedeni = "Kendi Yönetici rolünüzü kaldıramazsınız"; }
                    }
                    var moduller = SayfaKatalogu.Sayfalar.Where(p => sayfalar.Contains(p.Anahtar))
                        .Select(p => SayfaKatalogu.ModulBasligi(p.Modul)).Distinct().ToList();
                    secim.Ozet = sayfalar.Count == 0
                        ? "Henüz sayfa açılmamış"
                        : (r.Name == SayfaKatalogu.YoneticiRolu ? "Kullanıcı ve yetki yönetimi · " : "")
                          + $"{sayfalar.Count} sayfa · {string.Join(", ", moduller.Take(3))}{(moduller.Count > 3 ? "…" : "")}";
                    return secim;
                }).ToList();
        }

        private static string Turkce(IdentityError e) => e.Code switch
        {
            "DuplicateUserName" => "Bu kullanıcı adı zaten kullanılıyor.",
            "DuplicateEmail" => "Bu e-posta zaten kullanılıyor.",
            "InvalidUserName" => "Kullanıcı adında yalnızca harf, rakam ve - . _ @ + kullanılabilir (Türkçe karakter olmadan).",
            "PasswordTooShort" => "Şifre çok kısa.",
            _ => e.Description
        };
    }
}
