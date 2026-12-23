using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace CRMOzem.Core.Models
{
    /// <summary>
    /// Masraf kategorisi. İki seviye: ana kategori (ör. Yemek) ve alt kategori (ör. Öğle yemeği).
    /// Alt kategorisi olan bir ana kategori masrafa doğrudan seçilmez; alt kategorilerinden biri seçilir.
    /// </summary>
    public class MasrafKategori
    {
        public int Id { get; set; }

        [Required, MaxLength(100)]
        public string Ad { get; set; } = string.Empty;

        public int? UstKategoriId { get; set; }
        public virtual MasrafKategori? UstKategori { get; set; }
        public virtual List<MasrafKategori> AltKategoriler { get; set; } = new();

        public int Sira { get; set; }
        public bool Aktif { get; set; } = true;

        /// <summary>Girişte gösterilen kısa ipucu (ör. "Benzin, şarj, lastik, yıkama, HGS").</summary>
        [MaxLength(250)]
        public string? Aciklama { get; set; }

        /// <summary>Masrafa yazılan görünen ad: "Yemek › Öğle yemeği" ya da "Otopark".</summary>
        public string TamAd => UstKategori != null ? UstKategori.Ad + " › " + Ad : Ad;
    }
}
