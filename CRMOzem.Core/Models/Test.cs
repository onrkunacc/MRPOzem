using System.ComponentModel.DataAnnotations;

namespace CRMOzem.Core.Models
{
    public class Test
    {
        [Key]
        public int TestID { get; set; }

        [Required]
        [StringLength(100)]
        public string TestName { get; set; }

        /// <summary>
        /// SGK SUT kodu ("L100680", "906880") — ihale takibinde kalemle eşleşme bu alanla yapılır.
        /// Not: <see cref="SutCode"/> adına rağmen referans/stok numarası taşır (lojistik eşleşmesi); ona dokunulmaz.
        /// </summary>
        [StringLength(30)]
        public string? SgkSutKodu { get; set; }

        [StringLength(30)]
        public string? SutCode { get; set; }
        [StringLength(50)]
        public string? Kategori { get; set; }  // "Alinity Sarf", "Architect CC" vb

        [StringLength(50)]
        public string? Platform { get; set; }  // "Alinity C", "Architect IA" vb

        // ── YENİ: Giriş tipi ve kutu bilgisi ──
        public TestGirisTipi GirisTipi { get; set; } = TestGirisTipi.Adet;

        /// <summary>
        /// Sadece GirisTipi=Kutu için anlamlı.
        /// Örn: Glukoz testi → 100 adet/kutu.
        /// </summary>
        public int? KutuBasinaAdet { get; set; }

        /// <summary>
        /// Test grubu: bu ürün (referans) hangi istatistik testine bağlı.
        /// Örn. 07P4830 TSH (2x600T) → "TSH". Bağlı ürünün sayımı ve siparişi ana teste
        /// toplanır; istatistik yalnızca ana teste girilir. Boşsa test kendi başınadır.
        /// </summary>
        public int? AnaTestID { get; set; }
        public Test? AnaTest { get; set; }
        public ICollection<Test> AltUrunler { get; set; } = new List<Test>();

        // İlişkiler
        public ICollection<TestTemplate> Templates { get; set; }
        public ICollection<MonthlyStatistics> Statistics { get; set; }
        public ICollection<MonthlyShipment> Shipments { get; set; }
        public ICollection<TestSutPoint> SutPoints { get; set; } = new List<TestSutPoint>();
        public ICollection<HospitalTestMonthlyVolume> MonthlyVolumes { get; set; } = new List<HospitalTestMonthlyVolume>();
    }
}