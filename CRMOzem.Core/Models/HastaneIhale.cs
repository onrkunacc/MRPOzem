using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CRMOzem.Core.Models
{
    /// <summary>
    /// Bir hastanenin ihalesi: hangi aydan itibaren geçerli olduğu ve hangi SUT kalemlerinden
    /// kaçar test alındığı. Çalışılan test sayısı ayrıca girilmez; aylık istatistik girişinden
    /// (MonthlyStatistics), SGK SUT kodu kalemle aynı olan testlerden okunur ve ihale başından itibaren birikimli düşülür.
    /// (İhale Maliyet modülündeki Ihale / IhaleKalem tablolarıyla ilgisi yoktur.)
    /// </summary>
    public class HastaneIhale
    {
        public int HastaneIhaleID { get; set; }

        public int HospitalID { get; set; }
        public Hospital? Hospital { get; set; }

        [StringLength(100)]
        public string? IhaleNo { get; set; }

        /// <summary>İhalenin ilk ayı (ayın 1'i). Çalışılan testler bu aydan itibaren düşülür.</summary>
        public DateTime BaslangicAyi { get; set; }

        /// <summary>İhalenin son ayı (ayın 1'i). Boşsa süresiz kabul edilir.</summary>
        public DateTime? BitisAyi { get; set; }

        /// <summary>İhale SUT puanlarının alındığı yıl (bilgi amaçlı; puanlar kalemde kilitli tutulur).</summary>
        public int IhaleSutYili { get; set; }

        /// <summary>Bir hastanenin aynı anda tek aktif ihalesi olur; yeni ihale açılınca eskisi pasife düşer.</summary>
        public bool Aktif { get; set; } = true;

        [StringLength(500)]
        public string? Aciklama { get; set; }

        public DateTime OlusturmaTarihi { get; set; } = DateTime.Now;
        [StringLength(150)]
        public string? OlusturanAd { get; set; }
        public DateTime? GuncellemeTarihi { get; set; }
        [StringLength(150)]
        public string? GuncelleyenAd { get; set; }

        public ICollection<HastaneIhaleKalem> Kalemler { get; set; } = new List<HastaneIhaleKalem>();
    }

    /// <summary>
    /// İhalenin bir SUT kalemi. Çalışılan test, SGK SUT kodu (Test.SgkSutKodu) bu kalemle aynı olan
    /// testlerin aylık istatistik toplamıdır (ör. Architect ve Alinity TSH aynı kodu taşır, ikisi toplanır).
    /// Test.SutCode referans/stok numarasıdır (lojistik eşleşmesi) ve eşleşmede kullanılmaz.
    /// </summary>
    public class HastaneIhaleKalem
    {
        public int HastaneIhaleKalemID { get; set; }

        public int HastaneIhaleID { get; set; }
        public HastaneIhale? HastaneIhale { get; set; }

        public int Sira { get; set; }

        /// <summary>Ekranda ve Excel'de görünen haliyle SUT kodu ("L100680", "906880").</summary>
        [Required, StringLength(30)]
        public string SutKodu { get; set; } = "";

        /// <summary>Eşleştirme anahtarı: boşluksuz, büyük harf ("L100680").</summary>
        [Required, StringLength(30)]
        public string SutAnahtar { get; set; } = "";

        [Required, StringLength(300)]
        public string TestAdi { get; set; } = "";

        /// <summary>İhale tarihindeki SUT puanı — kilitli; SUT tablosu değişse de değişmez.</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal IhaleSutPuani { get; set; }

        /// <summary>İhalede alınan toplam test sayısı (ihale süresince değişmez).</summary>
        public int IhaleTestSayisi { get; set; }
    }
}
