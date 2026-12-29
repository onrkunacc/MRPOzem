using CRMOzem.Core.Enums;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace CRMOzem.Core.Models
{
    // ═══════════════════════════════════════════════════════════════
    //  CİHAZ TAKİP — Faz 1: takip dosyası, cihaz, sözleşme, faturalama planı
    //  Gelen faturalar (Faz 2) bu tanımlarla eşleştirilecek:
    //  SAP Sözleşme # → Ship-to (müşteri no) → seri no → malzeme kodu.
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Bir tedarikçiyle yürüyen cihaz işinin dosyası: hangi kurumlar, hangi sözleşmeler,
    /// hangi cihazlar. İhaleye ya da ticari anlaşmaya dayanır; isteğe bağlı olarak
    /// Kota Takip'teki kotaya bağlanır.
    /// </summary>
    public class TakipDosyasi
    {
        public int TakipDosyasiID { get; set; }

        [Required, StringLength(200)]
        public string Ad { get; set; } = "";

        public int TedarikciID { get; set; }
        public Tedarikci? Tedarikci { get; set; }

        public TakipDosyasiTuru Tur { get; set; } = TakipDosyasiTuru.Ihale;
        public TakipDosyasiDurum Durum { get; set; } = TakipDosyasiDurum.Aktif;

        /// <summary>Kota Takip'teki ilgili kota (isteğe bağlı).</summary>
        public int? KotaID { get; set; }
        public Kota? Kota { get; set; }

        [StringLength(100)]
        public string? IhaleNo { get; set; }

        public DateTime? BaslangicTarihi { get; set; }
        public DateTime? BitisTarihi { get; set; }

        [StringLength(100)]
        public string? Sorumlu { get; set; }

        [StringLength(1000)]
        public string? Aciklama { get; set; }

        public DateTime OlusturmaTarihi { get; set; } = DateTime.Now;
        [StringLength(150)]
        public string? OlusturanAd { get; set; }
        public DateTime? GuncellemeTarihi { get; set; }
        [StringLength(150)]
        public string? GuncelleyenAd { get; set; }

        public ICollection<TakipDosyasiKurum> Kurumlar { get; set; } = new List<TakipDosyasiKurum>();
        public ICollection<Sozlesme> Sozlesmeler { get; set; } = new List<Sozlesme>();
    }

    /// <summary>Dosyanın kapsadığı kurum (hastane).</summary>
    public class TakipDosyasiKurum
    {
        public int TakipDosyasiKurumID { get; set; }

        public int TakipDosyasiID { get; set; }
        public TakipDosyasi? TakipDosyasi { get; set; }

        public int HospitalID { get; set; }
        public Hospital? Hospital { get; set; }

        [StringLength(500)]
        public string? Aciklama { get; set; }
    }

    /// <summary>
    /// Tedarikçinin müşteri numarası (Abbott Ship-to) ↔ hastane eşleşmesi.
    /// Mikro'daki sorumluluk merkezi kodu da aynı numaradır; faturalar bu numarayla kuruma bağlanır.
    /// </summary>
    public class TedarikciMusteriNo
    {
        public int TedarikciMusteriNoID { get; set; }

        public int TedarikciID { get; set; }
        public Tedarikci? Tedarikci { get; set; }

        /// <summary>Girildiği haliyle ("0057127733").</summary>
        [Required, StringLength(30)]
        public string MusteriNo { get; set; } = "";

        /// <summary>Karşılaştırma anahtarı: yalnız harf/rakam, baştaki sıfırlar atılmış ("57127733").</summary>
        [Required, StringLength(30)]
        public string Anahtar { get; set; } = "";

        /// <summary>Tedarikçinin sistemindeki ad (faturadaki Ship-to adı).</summary>
        [StringLength(250)]
        public string? Ad { get; set; }

        /// <summary>Boşsa henüz kuruma bağlanmamış numara.</summary>
        public int? HospitalID { get; set; }
        public Hospital? Hospital { get; set; }

        [StringLength(500)]
        public string? Aciklama { get; set; }

        public DateTime OlusturmaTarihi { get; set; } = DateTime.Now;
        public DateTime? GuncellemeTarihi { get; set; }
        [StringLength(150)]
        public string? GuncelleyenAd { get; set; }
    }

    /// <summary>Seri numarasıyla tanınan cihaz (analizör, yazılım paketi, yardımcı cihaz).</summary>
    public class Cihaz
    {
        public int CihazID { get; set; }

        public int TedarikciID { get; set; }
        public Tedarikci? Tedarikci { get; set; }

        [Required, StringLength(60)]
        public string SeriNo { get; set; } = "";

        /// <summary>Karşılaştırma anahtarı: büyük harf, yalnız harf/rakam.</summary>
        [Required, StringLength(60)]
        public string SeriAnahtar { get; set; } = "";

        /// <summary>Model ("Alinity c", "ARCHITECT c8000"…)</summary>
        [Required, StringLength(150)]
        public string Model { get; set; } = "";

        /// <summary>Tedarikçinin malzeme kodu (01DP409 gibi), isteğe bağlı.</summary>
        [StringLength(40)]
        public string? MalzemeKodu { get; set; }

        public CihazTuru Tur { get; set; } = CihazTuru.Analizor;

        [StringLength(500)]
        public string? Aciklama { get; set; }

        public bool Aktif { get; set; } = true;

        public DateTime OlusturmaTarihi { get; set; } = DateTime.Now;
        [StringLength(150)]
        public string? OlusturanAd { get; set; }
        public DateTime? GuncellemeTarihi { get; set; }
        [StringLength(150)]
        public string? GuncelleyenAd { get; set; }

        public ICollection<CihazYerlesim> Yerlesimler { get; set; } = new List<CihazYerlesim>();
    }

    /// <summary>
    /// Cihazın hangi kurumda, hangi tarihten hangi tarihe kadar, hangi statüde durduğu.
    /// Bir cihazın aynı anda tek açık (bitişi boş) yerleşimi olur.
    /// </summary>
    public class CihazYerlesim
    {
        public int CihazYerlesimID { get; set; }

        public int CihazID { get; set; }
        public Cihaz? Cihaz { get; set; }

        public int HospitalID { get; set; }
        public Hospital? Hospital { get; set; }

        public int? TakipDosyasiID { get; set; }
        public TakipDosyasi? TakipDosyasi { get; set; }

        public CihazMulkiyet Mulkiyet { get; set; } = CihazMulkiyet.Kira;

        public DateTime BaslangicTarihi { get; set; }
        public DateTime? BitisTarihi { get; set; }

        /// <summary>Cihazın çalıştığı laboratuvar birimi (Biyokimya, Hormon…) — Hastane Birimleri'ndeki birim listesi.</summary>
        public int? BirimId { get; set; }
        public Birim? Birim { get; set; }

        /// <summary>Birim içindeki ayrıntı: "Acil lab.", "2. kat" … (isteğe bağlı)</summary>
        [StringLength(150)]
        public string? Konum { get; set; }

        [StringLength(500)]
        public string? Aciklama { get; set; }

        public DateTime OlusturmaTarihi { get; set; } = DateTime.Now;
        [StringLength(150)]
        public string? OlusturanAd { get; set; }
    }

    /// <summary>
    /// Tedarikçi sözleşmesi / proforma. SAP Sözleşme numarası faturadaki "SAP Sözleşme #"
    /// notuyla eşleşir; bu yüzden zorunludur.
    /// </summary>
    public class Sozlesme
    {
        public int SozlesmeID { get; set; }

        public int TakipDosyasiID { get; set; }
        public TakipDosyasi? TakipDosyasi { get; set; }

        [Required, StringLength(30)]
        public string SapSozlesmeNo { get; set; } = "";

        [StringLength(50)]
        public string? ProformaNo { get; set; }
        public DateTime? ProformaTarihi { get; set; }

        public DateTime BaslangicTarihi { get; set; }
        public DateTime? BitisTarihi { get; set; }

        [Required, StringLength(3)]
        public string ParaBirimi { get; set; } = "USD";

        /// <summary>
        /// Bu sözleşmenin faturalarının kesildiği Ship-to numarası. Cihaz ihaledeki başka bir hastanede
        /// dursa da fatura bu numaraya kesilebilir. Boşsa Ship-to'nun hastanesi cihazın hastanesiyle karşılaştırılır.
        /// </summary>
        [StringLength(30)]
        public string? FaturaMusteriNo { get; set; }

        /// <summary>Beklenen vade (gün). Boşsa kontrol edilmez.</summary>
        public int? VadeGun { get; set; }

        /// <summary>
        /// Tanım gelen faturadan çıkarıldı: fiyatlar tedarikçinin KESTİĞİ fiyatlardır, proformayla
        /// karşılaştırılıp doğrulanana kadar (DogrulamaTarihi) ekranlarda uyarı görünür.
        /// </summary>
        public bool FaturadanOlustu { get; set; }
        public DateTime? DogrulamaTarihi { get; set; }
        [StringLength(150)]
        public string? DogrulayanAd { get; set; }

        [StringLength(1000)]
        public string? Aciklama { get; set; }

        public DateTime OlusturmaTarihi { get; set; } = DateTime.Now;
        [StringLength(150)]
        public string? OlusturanAd { get; set; }
        public DateTime? GuncellemeTarihi { get; set; }
        [StringLength(150)]
        public string? GuncelleyenAd { get; set; }

        public ICollection<SozlesmeKalem> Kalemler { get; set; } = new List<SozlesmeKalem>();
    }

    /// <summary>
    /// Sözleşme kalemi = faturalama planı satırı: ne, hangi kurum/cihaz için, ne sıklıkla,
    /// dönem başına ne kadar faturalanacak. Fiyat değişirse eski kalemin bitişi kapatılır,
    /// yeni fiyatla yeni kalem açılır (geçmiş korunur).
    /// </summary>
    public class SozlesmeKalem
    {
        public int SozlesmeKalemID { get; set; }

        public int SozlesmeID { get; set; }
        public Sozlesme? Sozlesme { get; set; }

        public int Sira { get; set; }

        public BedelTuru BedelTuru { get; set; } = BedelTuru.Aos;

        [StringLength(40)]
        public string? MalzemeKodu { get; set; }

        /// <summary>ReferansKodu.Normalize — baştaki sıfırlar atılmış (Mikro'daki stok koduyla aynı biçim).</summary>
        [StringLength(40)]
        public string? MalzemeAnahtar { get; set; }

        [Required, StringLength(250)]
        public string Tanim { get; set; } = "";

        /// <summary>Faturanın kesileceği kurum. Boşsa dosyanın tek kurumu varsayılır.</summary>
        public int? HospitalID { get; set; }
        public Hospital? Hospital { get; set; }

        public int? CihazID { get; set; }
        public Cihaz? Cihaz { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Miktar { get; set; } = 1;

        /// <summary>Bir fatura döneminin birim tutarı (sözleşme para biriminde, KDV hariç).</summary>
        [Column(TypeName = "decimal(18,4)")]
        public decimal BirimTutar { get; set; }

        public FaturaSikligi Siklik { get; set; } = FaturaSikligi.Aylik;

        /// <summary>Boşsa sözleşmenin başlangıcı.</summary>
        public DateTime? BaslangicTarihi { get; set; }
        /// <summary>Boşsa sözleşmenin (o da boşsa dosyanın) bitişi.</summary>
        public DateTime? BitisTarihi { get; set; }

        [StringLength(500)]
        public string? Aciklama { get; set; }

        [NotMapped]
        public decimal DonemTutari => Math.Round(Miktar * BirimTutar, 2);
    }
}
