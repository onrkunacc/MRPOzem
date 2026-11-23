using System;
using System.ComponentModel.DataAnnotations;

namespace CRMOzem.Core.Models
{
    /// <summary>
    /// Şirket duyurusu — çalışanların ana sayfasında görünür.
    /// İK / Yönetim → Duyurular ekranından yönetilir.
    /// </summary>
    public class Duyuru
    {
        public int Id { get; set; }

        [Required, MaxLength(200)]
        public string Baslik { get; set; } = "";

        [MaxLength(4000)]
        public string? Icerik { get; set; }

        /// <summary>Önemli duyuru: ana sayfada vurgulu ve en üstte.</summary>
        public bool Onemli { get; set; }

        /// <summary>Yalnızca bu rolün üyelerine göster. Boşsa herkes görür.</summary>
        [MaxLength(256)]
        public string? HedefRol { get; set; }

        public DateTime YayinBaslangic { get; set; } = DateTime.Today;

        /// <summary>Bu günden sonra görünmez. Boşsa süresiz.</summary>
        public DateTime? YayinBitis { get; set; }

        [MaxLength(450)]
        public string? OlusturanUserId { get; set; }

        [MaxLength(150)]
        public string? OlusturanAd { get; set; }

        public DateTime OlusturmaUtc { get; set; } = DateTime.UtcNow;
    }
}
