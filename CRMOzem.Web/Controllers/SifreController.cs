using CRMOzem.Core.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace CRMOzem.Web.Controllers
{
    /// <summary>Herkesin kendi şifresini değiştirdiği sayfa (üst menü → Şifremi Değiştir).</summary>
    [Authorize]
    public class SifreController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;

        public SifreController(UserManager<ApplicationUser> userManager, SignInManager<ApplicationUser> signInManager)
        {
            _userManager = userManager;
            _signInManager = signInManager;
        }

        public IActionResult Degistir() => View();

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Degistir(string mevcut, string yeni, string yeniTekrar)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            var hata = SifreKurali.Kontrol(yeni, user.UserName);
            if (hata == null && yeni != yeniTekrar) hata = "Yeni şifre ile tekrarı aynı değil.";
            if (hata == null && yeni == mevcut) hata = "Yeni şifre eskisiyle aynı olamaz.";

            if (hata == null)
            {
                var sonuc = await _userManager.ChangePasswordAsync(user, mevcut ?? "", yeni);
                if (sonuc.Succeeded)
                {
                    await _signInManager.RefreshSignInAsync(user);
                    TempData["Basari"] = "Şifreniz değiştirildi.";
                    return RedirectToAction(nameof(Degistir));
                }
                hata = sonuc.Errors.Any(e => e.Code == "PasswordMismatch")
                    ? "Mevcut şifre yanlış."
                    : string.Join(" ", sonuc.Errors.Select(e => e.Description));
            }

            ViewBag.Hata = hata;
            return View();
        }
    }

    /// <summary>
    /// Şifre kuralı — kendi şifresini değiştiren kullanıcı ve Yönetici'nin
    /// belirlediği şifreler için. (Identity'nin genel ayarı Program.cs'te
    /// gevşek bırakıldı; ona dokunulmadı.)
    /// </summary>
    public static class SifreKurali
    {
        public const int EnAz = 8;

        /// <summary>Okunması ve söylenmesi kolay rastgele şifre: "Kx4m-9Tqa-7Hpd" gibi.</summary>
        public static string Uret()
        {
            const string harf = "ABCDEFGHJKLMNPRSTUVYZabcdefghjkmnprstuvyz";
            const string rakam = "23456789";
            static int r(int n) => System.Security.Cryptography.RandomNumberGenerator.GetInt32(n);
            string Parca()
            {
                var c = new char[4];
                for (int i = 0; i < 4; i++) c[i] = harf[r(harf.Length)];
                c[r(4)] = rakam[r(rakam.Length)];
                return new string(c);
            }
            return $"{Parca()}-{Parca()}-{Parca()}";
        }

        /// <summary>Uygunsa null, değilse hata metni.</summary>
        public static string? Kontrol(string? sifre, string? kullaniciAdi = null)
        {
            if (string.IsNullOrEmpty(sifre) || sifre.Length < EnAz) return $"Şifre en az {EnAz} karakter olmalı.";
            if (!sifre.Any(char.IsLetter) || !sifre.Any(char.IsDigit)) return "Şifrede en az bir harf ve bir rakam olmalı.";
            if (string.Equals(sifre, "ozem123", StringComparison.OrdinalIgnoreCase)
                || sifre.Contains("ozem123", StringComparison.OrdinalIgnoreCase))
                return "Varsayılan şifre (ozem123) kullanılamaz.";
            if (!string.IsNullOrEmpty(kullaniciAdi) && sifre.Contains(kullaniciAdi, StringComparison.OrdinalIgnoreCase))
                return "Şifre kullanıcı adını içermemeli.";
            return null;
        }
    }
}
