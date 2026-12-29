using CRMOzem.Core.Enums;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CRMOzem.Core.Models
{
    // ═══════════════════════════════════════════════════════════════
    //  CİHAZ TAKİP — gelen tedarikçi faturaları ve aylık kontrol
    //  Fatura e-fatura XML'inden okunur. Kontrol sonucu saklanmaz, her açılışta tanımlarla
    //  yeniden hesaplanır (FaturaKontrolMotoru); yalnız kullanıcının kararı saklanır.
    //  Ay kapatılınca o günkü sonuç FaturaKontrolDonem.OzetJson içinde dondurulur.
    // ═══════════════════════════════════════════════════════════════

    public class GelenFatura
    {
        public int GelenFaturaID { get; set; }

        public int TedarikciID { get; set; }
        public Tedarikci? Tedarikci { get; set; }

        [Required, StringLength(30)]
        public string FaturaNo { get; set; } = "";
        [StringLength(50)]
        public string? Ettn { get; set; }
        /// <summary>SATIS, IADE…</summary>
        [StringLength(20)]
        public string? Tip { get; set; }
        [StringLength(20)]
        public string? SaticiVkn { get; set; }

        public DateTime FaturaTarihi { get; set; }
        /// <summary>Kontrol edildiği ay (ayın 1'i). Varsayılan fatura tarihinin ayı; elle değiştirilebilir.</summary>
        public DateTime Donem { get; set; }

        [StringLength(30)]
        public string? SapFaturaNo { get; set; }
        [StringLength(30)]
        public string? SapSozlesmeNo { get; set; }
        /// <summary>Baştaki sıfırlar atılmış sözleşme no.</summary>
        [StringLength(30)]
        public string SapAnahtar { get; set; } = "";

        /// <summary>Ship-to müşteri no, faturadaki haliyle.</summary>
        [StringLength(30)]
        public string? MusteriNo { get; set; }
        [StringLength(30)]
        public string MusteriAnahtar { get; set; } = "";
        [StringLength(250)]
        public string? MusteriAd { get; set; }

        [StringLength(100)]
        public string? SiparisRef { get; set; }
        public DateTime? SiparisTarihi { get; set; }
        public DateTime? VadeTarihi { get; set; }
        public int? VadeGun { get; set; }

        [Required, StringLength(3)]
        public string ParaBirimi { get; set; } = "TRY";
        [Column(TypeName = "decimal(18,6)")]
        public decimal? UsdKuru { get; set; }
        [Column(TypeName = "decimal(18,6)")]
        public decimal? EurKuru { get; set; }

        /// <summary>KDV hariç toplam (belge para biriminde).</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal KdvHaric { get; set; }
        [Column(TypeName = "decimal(18,2)")]
        public decimal Odenecek { get; set; }

        /// <summary>Cihaz faturası değil (reaktif, sarf…): kontrole girmez.</summary>
        public bool KapsamDisi { get; set; }

        // ── Kullanıcı kararı ──
        public FaturaKarar Karar { get; set; } = FaturaKarar.Yok;
        [StringLength(1000)]
        public string? KararNotu { get; set; }
        [StringLength(150)]
        public string? KararVerenAd { get; set; }
        public DateTime? KararTarihi { get; set; }
        /// <summary>Karar anındaki farkların özeti. Sonradan sonuç değişirse karar geçersiz sayılır, fatura yeniden açılır.</summary>
        [StringLength(64)]
        public string? KararIzi { get; set; }

        [StringLength(260)]
        public string? DosyaAdi { get; set; }
        public DateTime YuklemeTarihi { get; set; } = DateTime.Now;
        [StringLength(150)]
        public string? YukleyenAd { get; set; }

        public ICollection<GelenFaturaSatir> Satirlar { get; set; } = new List<GelenFaturaSatir>();
    }

    public class GelenFaturaSatir
    {
        public int GelenFaturaSatirID { get; set; }

        public int GelenFaturaID { get; set; }
        public GelenFatura? GelenFatura { get; set; }

        public int SatirNo { get; set; }

        [StringLength(40)]
        public string? MalzemeKodu { get; set; }
        [StringLength(40)]
        public string MalzemeAnahtar { get; set; } = "";
        [StringLength(300)]
        public string? Tanim { get; set; }

        /// <summary>"Instrument :" sonrasındaki model metni ("3R6701", "ARCHITECT C8000 PRC MOD(EACH)").</summary>
        [StringLength(150)]
        public string? ModelMetni { get; set; }
        [StringLength(60)]
        public string? SeriNo { get; set; }
        [StringLength(60)]
        public string SeriAnahtar { get; set; } = "";

        [Column(TypeName = "decimal(18,4)")]
        public decimal Miktar { get; set; } = 1;
        /// <summary>KDV hariç satır tutarı (belge para biriminde).</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal Tutar { get; set; }
        [Column(TypeName = "decimal(9,2)")]
        public decimal? KdvOrani { get; set; }
    }

    /// <summary>Tedarikçinin malzeme kodu: bedel türü ve KDV oranı (Ruby hizmet bedeli %10, AOS'lar %20 gibi).</summary>
    public class TedarikciMalzeme
    {
        public int TedarikciMalzemeID { get; set; }

        public int TedarikciID { get; set; }
        public Tedarikci? Tedarikci { get; set; }

        [Required, StringLength(40)]
        public string MalzemeKodu { get; set; } = "";
        [Required, StringLength(40)]
        public string Anahtar { get; set; } = "";
        [Required, StringLength(250)]
        public string Tanim { get; set; } = "";

        public BedelTuru BedelTuru { get; set; } = BedelTuru.Diger;
        /// <summary>Boşsa KDV kontrol edilmez.</summary>
        [Column(TypeName = "decimal(9,2)")]
        public decimal? KdvOrani { get; set; }

        public DateTime? GuncellemeTarihi { get; set; }
        [StringLength(150)]
        public string? GuncelleyenAd { get; set; }
    }

    /// <summary>Beklenen ama gelmeyen kalem için o ayki karar.</summary>
    public class BeklenenKalemKarar
    {
        public int BeklenenKalemKararID { get; set; }

        public int SozlesmeKalemID { get; set; }
        public SozlesmeKalem? SozlesmeKalem { get; set; }
        public DateTime Donem { get; set; }

        public GelmeyenKarar Karar { get; set; }
        [StringLength(500)]
        public string? Notu { get; set; }
        [StringLength(150)]
        public string? KararVerenAd { get; set; }
        public DateTime KararTarihi { get; set; } = DateTime.Now;
    }

    /// <summary>Kapatılmış ay. Kayıt varsa o ayın faturaları ve kararları değiştirilemez.</summary>
    public class FaturaKontrolDonem
    {
        public int FaturaKontrolDonemID { get; set; }

        public int TedarikciID { get; set; }
        public Tedarikci? Tedarikci { get; set; }
        public DateTime Donem { get; set; }

        public DateTime KapanisTarihi { get; set; } = DateTime.Now;
        [StringLength(150)]
        public string? KapatanAd { get; set; }

        /// <summary>Kapanış anındaki kontrol ekranı; tanımlar sonradan değişse de geçmiş ay aynı görünür.</summary>
        public string OzetJson { get; set; } = "";
    }
}
