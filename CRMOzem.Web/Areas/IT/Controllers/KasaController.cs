using CRMOzem.Core.BilgiIslem;
using CRMOzem.Core.Models;
using CRMOzem.DataAccess.Context;
using CRMOzem.Web.Areas.IT.Models;
using CRMOzem.Web.Areas.IT.Yardimci;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace CRMOzem.Web.Areas.IT.Controllers
{
    /// <summary>
    /// Şifre kasası. Her kayıt yalnızca SAHİBİNE görünür — Yönetici dahil
    /// başka kimse göremez, sayfaya erişimi olsa bile.
    ///
    /// Güvenlik:
    ///   · Şifre ve not AES-256-GCM ile şifreli saklanır (KasaSifreleme).
    ///   · Kasa 15 dk'lık kilitle açılır: hesap şifresi yeniden sorulur.
    ///   · Şifreler sayfada görünmez; "Göster/Kopyala" ile tek tek istenir
    ///     ve her erişim günlüğe yazılır.
    ///   · Arama şifrenin kendisinde de yapılır (bir şifrenin nereye ait
    ///     olduğunu bulmak için), çözme yalnızca sunucuda, bellekte olur.
    /// </summary>
    [Area("IT")]
    [Authorize(Roles = "IT")]
    public class KasaController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly KasaSifreleme _sifre;
        private static readonly CultureInfo Tr = new("tr-TR");

        public KasaController(ApplicationDbContext db, UserManager<ApplicationUser> userManager, IConfiguration config)
        {
            _db = db;
            _userManager = userManager;
            _sifre = new KasaSifreleme(config);
        }

        private string Ben => _userManager.GetUserId(User)!;
        private bool Acik => _sifre.KilitAcikMi(Request.Cookies[KasaSifreleme.CerezAdi], Ben);

        private void KilidiUzat() =>
            Response.Cookies.Append(KasaSifreleme.CerezAdi, _sifre.KilitCerezi(Ben), new CookieOptions
            {
                HttpOnly = true,
                Secure = Request.IsHttps,
                SameSite = SameSiteMode.Strict,
                Path = "/IT/Kasa",
                MaxAge = KasaSifreleme.AcikKalma
            });

        private IActionResult? Engel()
        {
            if (!_sifre.Hazir) return RedirectToAction(nameof(Kurulum));
            if (!Acik) return RedirectToAction(nameof(Kilit), new { donus = Request.Path + Request.QueryString });
            KilidiUzat();
            return null;
        }

        // ═══ KURULUM / KİLİT ═════════════════════════════════════

        public IActionResult Kurulum()
        {
            if (_sifre.Hazir) return RedirectToAction(nameof(Index));
            ViewBag.Anahtar = KasaSifreleme.YeniAnahtar();
            return View();
        }

        public IActionResult Kilit(string? donus)
        {
            if (!_sifre.Hazir) return RedirectToAction(nameof(Kurulum));
            ViewBag.Donus = donus;
            return View();
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Kilit(string sifre, string? donus)
        {
            if (!_sifre.Hazir) return RedirectToAction(nameof(Kurulum));
            var user = await _userManager.GetUserAsync(User);
            if (user == null || string.IsNullOrEmpty(sifre) || !await _userManager.CheckPasswordAsync(user, sifre))
            {
                await Task.Delay(600);   // tahmin denemelerini yavaşlat
                ViewBag.Donus = donus;
                ViewBag.Hata = "Şifre yanlış.";
                return View();
            }
            KilidiUzat();
            return Url.IsLocalUrl(donus) && donus!.StartsWith("/IT/Kasa", StringComparison.OrdinalIgnoreCase)
                ? Redirect(donus) : RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public IActionResult Kilitle()
        {
            Response.Cookies.Delete(KasaSifreleme.CerezAdi, new CookieOptions { Path = "/IT/Kasa" });
            return RedirectToAction(nameof(Kilit));
        }

        // ═══ LİSTE / ARAMA ═══════════════════════════════════════

        public async Task<IActionResult> Index(string? q, string? tur)
        {
            if (Engel() is { } e) return e;

            var hepsi = await _db.KasaKayitlari.AsNoTracking()
                .Where(k => k.SahipUserId == Ben)
                .ToListAsync();

            var vm = new KasaListeVm
            {
                Q = q,
                Tur = tur,
                Toplam = hepsi.Count,
                TurSayilari = hepsi.GroupBy(k => k.Tur).ToDictionary(g => g.Key, g => g.Count()),
                KilitBitisUtc = DateTime.UtcNow.Add(KasaSifreleme.AcikKalma)
            };

            var aranan = (q ?? "").Trim();
            foreach (var k in hepsi)
            {
                if (!string.IsNullOrEmpty(tur) && k.Tur != tur) continue;

                var satir = new KasaSatirVm { Kayit = k, SifreVar = k.SifreSifreli != null, NotVar = k.NotSifreli != null };
                if (aranan.Length > 0)
                {
                    bool Icerir(string? s) => s != null && s.Contains(aranan, StringComparison.CurrentCultureIgnoreCase);
                    var acikAlan = Icerir(k.Baslik) || Icerir(k.Adres) || Icerir(k.KullaniciAdi) || Icerir(k.Etiketler) || Icerir(k.Tur);
                    // Şifre ile arama: birebir (büyük/küçük harf duyarlı) ya da en az 4 karakterlik parça
                    var sifre = _sifre.Coz(k.SifreSifreli);
                    satir.SifreEslesti = sifre != null && (sifre == aranan || (aranan.Length >= 4 && sifre.Contains(aranan, StringComparison.Ordinal)));
                    satir.NotEslesti = Icerir(_sifre.Coz(k.NotSifreli));
                    if (!acikAlan && !satir.SifreEslesti && !satir.NotEslesti) continue;
                }
                vm.Satirlar.Add(satir);
            }

            vm.Satirlar = vm.Satirlar
                .OrderByDescending(s => s.SifreEslesti)
                .ThenByDescending(s => s.Kayit.Favori)
                .ThenBy(s => s.Kayit.Tur).ThenBy(s => s.Kayit.Baslik, StringComparer.Create(Tr, true))
                .ToList();

            return View(vm);
        }

        // ═══ GÖSTER / KOPYALA (AJAX) ═════════════════════════════

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Goster(int id, string alan = "sifre", string islem = "Görüntüleme")
        {
            if (!_sifre.Hazir || !Acik) return StatusCode(401, new { ok = false, mesaj = "Kasa kilitli. Sayfayı yenileyip şifrenizi girin." });

            var k = await _db.KasaKayitlari.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.SahipUserId == Ben);
            if (k == null) return NotFound(new { ok = false });

            var deger = alan == "not" ? _sifre.Coz(k.NotSifreli) : _sifre.Coz(k.SifreSifreli);
            if (deger == null && (alan == "not" ? k.NotSifreli : k.SifreSifreli) != null)
                return BadRequest(new { ok = false, mesaj = "Bu kayıt çözülemedi — kasa anahtarı değişmiş olabilir." });

            await GunlukAsync(k.Id, islem == "Kopyalama" ? "Kopyalama" : alan == "not" ? "Not görüntüleme" : "Görüntüleme");
            KilidiUzat();
            return Ok(new { ok = true, deger = deger ?? "" });
        }

        // ═══ EKLE / DÜZENLE / SİL ════════════════════════════════

        public IActionResult Ekle(string? tur)
        {
            if (Engel() is { } e) return e;
            return View("Form", new KasaFormVm { Tur = tur ?? "Sunucu" });
        }

        public async Task<IActionResult> Duzenle(int id)
        {
            if (Engel() is { } e) return e;
            var k = await _db.KasaKayitlari.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.SahipUserId == Ben);
            if (k == null) return NotFound();

            return View("Form", new KasaFormVm
            {
                Id = k.Id,
                Tur = k.Tur,
                Baslik = k.Baslik,
                Adres = k.Adres,
                KullaniciAdi = k.KullaniciAdi,
                Etiketler = k.Etiketler,
                Favori = k.Favori,
                // Şifre forma konmaz: boş bırakılırsa değişmez
                Not = _sifre.Coz(k.NotSifreli)
            });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Kaydet(KasaFormVm vm, bool sifreyiSil = false)
        {
            if (Engel() is { } e) return e;
            if (!ModelState.IsValid) return View("Form", vm);

            KasaKaydi k;
            string islem;
            if (vm.Id is int id)
            {
                k = await _db.KasaKayitlari.FirstOrDefaultAsync(x => x.Id == id && x.SahipUserId == Ben) ?? throw new KeyNotFoundException();
                islem = "Güncelleme";
            }
            else
            {
                k = new KasaKaydi { SahipUserId = Ben };
                _db.KasaKayitlari.Add(k);
                islem = "Oluşturma";
            }

            k.Tur = vm.Tur.Trim();
            k.Baslik = vm.Baslik.Trim();
            k.Adres = Bos(vm.Adres);
            k.KullaniciAdi = Bos(vm.KullaniciAdi);
            k.Etiketler = Bos(vm.Etiketler);
            k.Favori = vm.Favori;
            k.NotSifreli = _sifre.Sifrele(Bos(vm.Not));
            k.GuncellemeUtc = DateTime.UtcNow;

            if (!string.IsNullOrEmpty(vm.Sifre))
            {
                if (_sifre.Coz(k.SifreSifreli) != vm.Sifre) k.SifreDegisimUtc = DateTime.UtcNow;
                k.SifreSifreli = _sifre.Sifrele(vm.Sifre);
            }
            else if (sifreyiSil)
            {
                k.SifreSifreli = null;
            }

            await _db.SaveChangesAsync();
            await GunlukAsync(k.Id, islem);

            TempData["Basari"] = $"\"{k.Baslik}\" kaydedildi.";
            return RedirectToAction(nameof(Index), new { q = k.Baslik });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Sil(int id)
        {
            if (Engel() is { } e) return e;
            var k = await _db.KasaKayitlari.FirstOrDefaultAsync(x => x.Id == id && x.SahipUserId == Ben);
            if (k == null) return NotFound();
            _db.KasaKayitlari.Remove(k);   // erişim günlüğü de silinir (cascade)
            await _db.SaveChangesAsync();
            TempData["Basari"] = $"\"{k.Baslik}\" silindi.";
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Gecmis(int id)
        {
            if (Engel() is { } e) return e;
            var k = await _db.KasaKayitlari.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.SahipUserId == Ben);
            if (k == null) return NotFound();
            return View(new KasaGecmisVm
            {
                Kayit = k,
                Erisimler = await _db.KasaErisimleri.AsNoTracking()
                    .Where(x => x.KasaKaydiId == id).OrderByDescending(x => x.ZamanUtc).Take(200).ToListAsync()
            });
        }

        [HttpGet]
        public IActionResult SifreUret(int uzunluk = 20) =>
            Json(new { sifre = KasaSifreleme.SifreUret(Math.Clamp(uzunluk, 12, 64)) });

        // ═══ Yardımcılar ═════════════════════════════════════════

        private async Task GunlukAsync(int kayitId, string islem)
        {
            _db.KasaErisimleri.Add(new KasaErisim
            {
                KasaKaydiId = kayitId,
                UserId = Ben,
                Islem = islem,
                Ip = HttpContext.Connection.RemoteIpAddress?.ToString()
            });
            await _db.SaveChangesAsync();
        }

        private static string? Bos(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
    }
}
