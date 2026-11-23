using System.ComponentModel.DataAnnotations;

namespace CRMOzem.Web.Areas.Admin.Models
{
    // ── Kullanıcılar ─────────────────────────────────────────────

    public class KullaniciSatirVm
    {
        public string Id { get; set; } = "";
        public string FullName { get; set; } = "";
        public string? UserName { get; set; }
        public string? Title { get; set; }
        public string? Email { get; set; }
        public bool IsApproved { get; set; }
        public bool AktifCalisan { get; set; }
        public List<string> Roller { get; set; } = new();
        /// <summary>Kişiye özel açılan / kapatılan sayfa sayısı.</summary>
        public int OzelAcik { get; set; }
        public int OzelKapali { get; set; }

        public string BasHarfler
        {
            get
            {
                var p = (FullName ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (p.Length == 0) return "?";
                var s = p.Length == 1 ? p[0][..1] : p[0][..1] + p[^1][..1];
                return s.ToUpper(new System.Globalization.CultureInfo("tr-TR"));
            }
        }
    }

    public class KullaniciListeVm
    {
        public List<KullaniciSatirVm> Satirlar { get; set; } = new();
        public List<string> TumRoller { get; set; } = new();

        public string? Q { get; set; }
        public string? Rol { get; set; }
        /// <summary>"aktif" | "bekleyen" | "ayrilan"</summary>
        public string Sekme { get; set; } = "aktif";

        public int AktifSayisi { get; set; }
        public int BekleyenSayisi { get; set; }
        public int AyrilanSayisi { get; set; }

        public int Sayfa { get; set; } = 1;
        public int ToplamSayfa { get; set; } = 1;
        public int ToplamKayit { get; set; }
    }

    public class RolSecimVm
    {
        public string Ad { get; set; } = "";
        public bool Secili { get; set; }
        /// <summary>Bu rol hangi sayfaları açıyor — kısa açıklama.</summary>
        public string Ozet { get; set; } = "";
        public bool Kilitli { get; set; }
        public string? KilitNedeni { get; set; }
    }

    public class KullaniciFormVm
    {
        public string? Id { get; set; }

        [Required(ErrorMessage = "Ad soyad gerekli.")]
        [Display(Name = "Ad Soyad")]
        public string FullName { get; set; } = "";

        [Required(ErrorMessage = "Kullanıcı adı gerekli.")]
        [Display(Name = "Kullanıcı Adı")]
        public string UserName { get; set; } = "";

        [Display(Name = "Unvan")]
        public string? Title { get; set; }

        [EmailAddress(ErrorMessage = "Geçerli bir e-posta yazın.")]
        [Display(Name = "E-posta")]
        public string? Email { get; set; }

        [Display(Name = "Telefon")]
        public string? PhoneNumber { get; set; }

        /// <summary>Yeni kullanıcıda zorunlu; düzenlemede doluysa şifre değişir.</summary>
        [Display(Name = "Şifre")]
        public string? Sifre { get; set; }

        public bool IsApproved { get; set; } = true;

        public List<string> SeciliRoller { get; set; } = new();

        /// <summary>Kişiye özel sayfa ayarı: anahtar → "" (rolden) | "ac" | "kapat"</summary>
        public Dictionary<string, string> Ozel { get; set; } = new();

        // Ekranda gösterim için
        public List<RolSecimVm> Roller { get; set; } = new();
        public List<ModulSecimVm> Moduller { get; set; } = new();
        /// <summary>Rol adı → açtığı sayfalar (formda canlı hesap için)</summary>
        public Dictionary<string, List<string>> RolSayfalari { get; set; } = new();
        public bool KendisiMi { get; set; }
        /// <summary>Silinirse birlikte gidecek kayıtlar ("12 masraf raporu"…).</summary>
        public List<string> SilinecekKayitlar { get; set; } = new();
        public bool Yeni => string.IsNullOrEmpty(Id);
    }

    // ── Roller ve Yetkiler ───────────────────────────────────────

    public class RolOzetVm
    {
        public string Id { get; set; } = "";
        public string Ad { get; set; } = "";
        public int KullaniciSayisi { get; set; }
        public int SayfaSayisi { get; set; }
        public bool Yonetici { get; set; }
    }

    public class RolUyeVm
    {
        public string Id { get; set; } = "";
        public string FullName { get; set; } = "";
        public string? UserName { get; set; }
        public string? Title { get; set; }
    }

    public class SayfaSecimVm
    {
        public string Anahtar { get; set; } = "";
        public string Baslik { get; set; } = "";
        public string? Aciklama { get; set; }
        public string Baglantilar { get; set; } = "";
        public bool Secili { get; set; }
        /// <summary>Değiştirilemez (Yönetici'nin kullanıcı/yetki yönetimi sayfaları).</summary>
        public bool Kilitli { get; set; }
    }

    public class ModulSecimVm
    {
        public string Anahtar { get; set; } = "";
        public string Baslik { get; set; } = "";
        public string Ikon { get; set; } = "";
        public List<SayfaSecimVm> Sayfalar { get; set; } = new();
    }

    public class RolYetkiVm
    {
        public List<RolOzetVm> Roller { get; set; } = new();
        public RolOzetVm? Secili { get; set; }

        public List<ModulSecimVm> Moduller { get; set; } = new();
        public List<RolUyeVm> Uyeler { get; set; } = new();
        /// <summary>Role eklenebilecek (henüz üyesi olmayan) kullanıcılar.</summary>
        public List<RolUyeVm> Adaylar { get; set; } = new();
        public string? AktifSekme { get; set; }
    }

    public class MatrisVm
    {
        public List<RolOzetVm> Roller { get; set; } = new();
        public List<ModulSecimVm> Moduller { get; set; } = new();
        /// <summary>"roleId|sayfa" çiftleri</summary>
        public HashSet<string> Isaretli { get; set; } = new();
    }
}
