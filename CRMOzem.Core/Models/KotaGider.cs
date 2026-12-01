using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CRMOzem.Core.Models
{
    /// <summary>
    /// Kotanın proforma fiyat listesi — bir kez Excel'den alınır, sonra tablo olarak tutulur.
    /// Excel dosyası saklanmaz; Ref / Ürün adı / Birim fiyat (USD) satırları saklanır.
    /// </summary>
    public class KotaProformaKalem
    {
        public int KotaProformaKalemID { get; set; }

        public int KotaID { get; set; }
        public Kota? Kota { get; set; }

        /// <summary>Excel'deki haliyle referans numarası ("07P60-30").</summary>
        [Required, StringLength(60)]
        public string RefNo { get; set; } = "";

        /// <summary>Karşılaştırma anahtarı: harf/rakam dışı atılmış, baştaki sıfırlar silinmiş ("7P6030").</summary>
        [Required, StringLength(60)]
        public string RefAnahtar { get; set; } = "";

        [StringLength(300)]
        public string? UrunAdi { get; set; }

        [Column(TypeName = "decimal(18,4)")]
        public decimal BirimFiyatUsd { get; set; }

        public int Sira { get; set; }

        public DateTime OlusturmaTarihi { get; set; } = DateTime.Now;
        public DateTime? GuncellemeTarihi { get; set; }
        [StringLength(150)]
        public string? GuncelleyenAd { get; set; }
    }

    /// <summary>
    /// Proforma birim fiyatlarındaki her değişikliğin kaydı (rapor ekranında "hangi ürünün fiyatı
    /// ne zaman, ne kadar değişti" sorusunun cevabı).
    /// </summary>
    public class KotaFiyatDegisim
    {
        public int KotaFiyatDegisimID { get; set; }

        public int KotaID { get; set; }
        public Kota? Kota { get; set; }

        [Required, StringLength(60)]
        public string RefNo { get; set; } = "";
        [StringLength(300)]
        public string? UrunAdi { get; set; }

        [Column(TypeName = "decimal(18,4)")]
        public decimal? EskiFiyatUsd { get; set; }
        [Column(TypeName = "decimal(18,4)")]
        public decimal? YeniFiyatUsd { get; set; }

        /// <summary>Eklendi / Guncellendi / Silindi</summary>
        [Required, StringLength(20)]
        public string Tur { get; set; } = KotaFiyatDegisimTuru.Guncellendi;

        /// <summary>Excel / Elle / Hesaplama</summary>
        [Required, StringLength(20)]
        public string Kaynak { get; set; } = "Excel";

        public DateTime Tarih { get; set; } = DateTime.Now;
        [StringLength(150)]
        public string? KullaniciAd { get; set; }
    }

    public static class KotaFiyatDegisimTuru
    {
        public const string Eklendi = "Eklendi";
        public const string Guncellendi = "Guncellendi";
        public const string Silindi = "Silindi";

        public static string Ad(string? t) => t switch
        {
            Eklendi => "Eklendi",
            Guncellendi => "Fiyat değişti",
            Silindi => "Listeden çıkarıldı",
            _ => t ?? ""
        };
    }

    /// <summary>
    /// Aylık gider hesabı: stok Excel'i (Ref / Ürün / Adet) × kotanın proforma birim fiyatı.
    /// Dip toplam USD ve TCMB kuruyla TL olarak tutulur.
    /// </summary>
    public class KotaGiderHesap
    {
        public int KotaGiderHesapID { get; set; }

        public int KotaID { get; set; }
        public Kota? Kota { get; set; }

        public int Yil { get; set; }
        [Range(1, 12)]
        public int Ay { get; set; }

        [StringLength(260)]
        public string? StokDosyaAdi { get; set; }

        /// <summary>Kurun alındığı tarih (TCMB USD satış).</summary>
        public DateTime? KurTarihi { get; set; }
        [Column(TypeName = "decimal(18,4)")]
        public decimal Kur { get; set; }
        /// <summary>Kur elle mi girildi?</summary>
        public bool KurElle { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal ToplamUsd { get; set; }
        [Column(TypeName = "decimal(18,2)")]
        public decimal ToplamTl { get; set; }

        public int KalemSayisi { get; set; }
        public int EslesmeyenSayisi { get; set; }
        public int ElleSayisi { get; set; }

        [StringLength(500)]
        public string? Aciklama { get; set; }

        public DateTime OlusturmaTarihi { get; set; } = DateTime.Now;
        [StringLength(150)]
        public string? OlusturanAd { get; set; }
        public DateTime? GuncellemeTarihi { get; set; }

        public ICollection<KotaGiderHesapKalem> Kalemler { get; set; } = new List<KotaGiderHesapKalem>();
    }

    public class KotaGiderHesapKalem
    {
        public int KotaGiderHesapKalemID { get; set; }

        public int KotaGiderHesapID { get; set; }
        public KotaGiderHesap? Hesap { get; set; }

        [StringLength(60)]
        public string? RefNo { get; set; }
        [StringLength(60)]
        public string? RefAnahtar { get; set; }
        [StringLength(300)]
        public string? UrunAdi { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Adet { get; set; }

        /// <summary>Proforma listesindeki fiyat (eşleşmediyse boş).</summary>
        [Column(TypeName = "decimal(18,4)")]
        public decimal? ProformaFiyatUsd { get; set; }

        /// <summary>Hesapta kullanılan fiyat (proforma ya da elle girilen).</summary>
        [Column(TypeName = "decimal(18,4)")]
        public decimal? BirimFiyatUsd { get; set; }

        public bool ElleGirildi { get; set; }

        /// <summary>Ref / Ad / Yok — eşleşmenin nasıl yapıldığı.</summary>
        [StringLength(10)]
        public string Eslesme { get; set; } = KotaEslesme.Ref;

        [Column(TypeName = "decimal(18,2)")]
        public decimal TutarUsd { get; set; }

        public int Sira { get; set; }
    }

    public static class KotaEslesme
    {
        public const string Ref = "Ref";
        public const string Ad = "Ad";
        public const string Yok = "Yok";
    }
}
