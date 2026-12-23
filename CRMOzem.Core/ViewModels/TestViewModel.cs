using System.ComponentModel.DataAnnotations;
using CRMOzem.Core.Models;

namespace CRMOzem.Core.ViewModels
{
    public class TestViewModel
    {
        public int TestID { get; set; }
        public string TestName { get; set; }

        [StringLength(30)]
        public string? SutCode { get; set; }

        /// <summary>SGK SUT kodu (ihale takibi eşleşmesi).</summary>
        [StringLength(30)]
        public string? SgkSutKodu { get; set; }
        [StringLength(50)]
        public string? Kategori { get; set; }

        [StringLength(50)]
        public string? Platform { get; set; }
        public TestGirisTipi GirisTipi { get; set; }
        public int? KutuBasinaAdet { get; set; }

        /// <summary>Ürün bir test grubundaysa grubun adı (ör. "TSH").</summary>
        public string? GrupAdi { get; set; }
        /// <summary>Bu test bir grupsa altındaki ürün sayısı.</summary>
        public int AltUrunSayisi { get; set; }
        /// <summary>Ürün bir test grubundaysa grubun TestID'si.</summary>
        public int? AnaTestID { get; set; }
        /// <summary>"grup", "urun" (gruptaki ürün), "grupsuz" (reaktif) ya da "diger" (sarf, kalibratör, kontrol).</summary>
        public string Tur { get; set; } = "grupsuz";
        /// <summary>Girilmiş istatistik satırı (gruplarda gruba girilenler).</summary>
        public int IstatistikSatir { get; set; }
    }
}