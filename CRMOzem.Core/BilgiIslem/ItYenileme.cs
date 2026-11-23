using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CRMOzem.Core.BilgiIslem
{
    /// <summary>
    /// Süresi dolan şeyler: yazılım lisansı, alan adı, SSL sertifikası,
    /// abonelik (Microsoft 365, antivirüs, yedekleme…), bakım sözleşmesi.
    /// IT Genel Bakış'ta bitişe yaklaşanlar uyarı olarak görünür.
    /// </summary>
    public class ItYenileme
    {
        public int Id { get; set; }

        [Required, MaxLength(40)]
        public string Tur { get; set; } = "Lisans";

        [Required, MaxLength(200)]
        public string Ad { get; set; } = "";

        [MaxLength(200)]
        public string? Saglayici { get; set; }

        public DateTime BitisTarihi { get; set; }

        /// <summary>Bitişten kaç gün önce uyarı verilsin.</summary>
        public int UyariGun { get; set; } = 30;

        public int? Adet { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal? Tutar { get; set; }

        [MaxLength(10)]
        public string? ParaBirimi { get; set; } = "TL";

        public bool OtomatikYenileme { get; set; }

        /// <summary>Artık kullanılmıyor — listede gri, uyarı vermez.</summary>
        public bool Pasif { get; set; }

        [MaxLength(2000)]
        public string? Notlar { get; set; }

        public DateTime OlusturmaUtc { get; set; } = DateTime.UtcNow;

        public int KalanGun(DateTime bugun) => (BitisTarihi.Date - bugun.Date).Days;
    }

    public static class YenilemeTurleri
    {
        public static readonly string[] Hepsi =
            { "Lisans", "Alan adı", "SSL sertifikası", "Abonelik", "Bakım sözleşmesi", "Hat / İnternet", "Diğer" };
    }
}
