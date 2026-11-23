using System;
using System.ComponentModel.DataAnnotations;

namespace CRMOzem.Core.BilgiIslem
{
    /// <summary>
    /// Şifre kasası kaydı. YALNIZCA sahibi görür (Yönetici dahil başkası göremez).
    /// Şifre ve not veritabanında AES-256-GCM ile şifreli tutulur; anahtar
    /// appsettings'teki "ItKasa:Anahtar" değeridir.
    /// </summary>
    public class KasaKaydi
    {
        public int Id { get; set; }

        [Required, MaxLength(450)]
        public string SahipUserId { get; set; } = "";

        /// <summary>Sunucu, E-posta, Ağ cihazı, Web paneli… (KasaTurleri)</summary>
        [Required, MaxLength(40)]
        public string Tur { get; set; } = "Diğer";

        [Required, MaxLength(200)]
        public string Baslik { get; set; } = "";

        /// <summary>IP, sunucu adı, URL, e-posta adresi…</summary>
        [MaxLength(500)]
        public string? Adres { get; set; }

        [MaxLength(300)]
        public string? KullaniciAdi { get; set; }

        /// <summary>Şifreli şifre (base64: nonce|tag|şifreli metin)</summary>
        public string? SifreSifreli { get; set; }

        /// <summary>Şifreli not — içinde ek şifre, PIN, kurtarma kodu olabilir.</summary>
        public string? NotSifreli { get; set; }

        [MaxLength(300)]
        public string? Etiketler { get; set; }

        public bool Favori { get; set; }

        public DateTime OlusturmaUtc { get; set; } = DateTime.UtcNow;
        public DateTime GuncellemeUtc { get; set; } = DateTime.UtcNow;
        /// <summary>Şifrenin son değiştiği an — "şifre yaşı" için.</summary>
        public DateTime SifreDegisimUtc { get; set; } = DateTime.UtcNow;
    }

    /// <summary>Kasa kaydının kim tarafından, ne zaman açıldığı / kopyalandığı.</summary>
    public class KasaErisim
    {
        public int Id { get; set; }
        public int KasaKaydiId { get; set; }

        [Required, MaxLength(450)]
        public string UserId { get; set; } = "";

        /// <summary>Görüntüleme, Kopyalama, Oluşturma, Güncelleme, Silme</summary>
        [Required, MaxLength(30)]
        public string Islem { get; set; } = "";

        public DateTime ZamanUtc { get; set; } = DateTime.UtcNow;

        [MaxLength(64)]
        public string? Ip { get; set; }
    }

    public static class KasaTurleri
    {
        public static readonly (string Ad, string Ikon)[] Hepsi =
        {
            ("Sunucu", "fe-server"),
            ("E-posta", "fe-mail"),
            ("Ağ cihazı", "fe-wifi"),
            ("Web paneli", "fe-globe"),
            ("Veritabanı", "fe-database"),
            ("Uygulama", "fe-box"),
            ("Kamera / Güvenlik", "fe-video"),
            ("Bulut / Hesap", "fe-cloud"),
            ("Diğer", "fe-key"),
        };

        public static string Ikon(string? tur) =>
            Array.Find(Hepsi, t => t.Ad == tur).Ikon ?? "fe-key";
    }
}
