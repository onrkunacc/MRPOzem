using CRMOzem.Core.Enums;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace CRMOzem.Core.ViewModels
{
    // ═══════════════════════════════════════════════════════════════
    //  Cihaz Takip ekranlarının modelleri
    //  Not: tutar ve miktar alanları formdan METİN olarak gelir ("1.234,56" ya da "1234.56");
    //  servis kendi okur — tr-TR model bağlayıcısının "65.61" → 6561 hatasından kaçınmak için.
    // ═══════════════════════════════════════════════════════════════

    public sealed record CtSecenek(int Id, string Ad, string? Ek = null);

    public sealed class CtSonuc
    {
        public bool Basarili => Hatalar.Count == 0;
        public int? Id { get; set; }
        public List<string> Hatalar { get; } = new();
        public List<string> Uyarilar { get; } = new();

        public static CtSonuc Hata(string mesaj) { var s = new CtSonuc(); s.Hatalar.Add(mesaj); return s; }
    }

    /// <summary>Tutar toplamları para birimine göre ayrı tutulur (Abbott hep USD, ama başka tedarikçi gelebilir).</summary>
    public sealed class CtTutarlar : Dictionary<string, decimal>
    {
        public void Ekle(string paraBirimi, decimal tutar)
        {
            TryGetValue(paraBirimi, out var v);
            this[paraBirimi] = v + tutar;
        }
    }

    // ── Takip dosyası ────────────────────────────────────────────

    public class TakipDosyasiListeVm
    {
        public List<TakipDosyasiSatirVm> Dosyalar { get; set; } = new();
        public List<CtSecenek> Tedarikciler { get; set; } = new();

        public int? TedarikciID { get; set; }
        /// <summary>"aktif" (varsayılan: taslak + aktif), "kapandi", "hepsi"</summary>
        public string Durum { get; set; } = "aktif";

        public int AktifDosya { get; set; }
        public int KurumSayisi { get; set; }
        public int YerlesikCihaz { get; set; }
        public CtTutarlar AylikBeklenen { get; set; } = new();
        public int EksikTanimli { get; set; }
    }

    public class TakipDosyasiSatirVm
    {
        public int TakipDosyasiID { get; set; }
        public string Ad { get; set; } = "";
        public string TedarikciAdi { get; set; } = "";
        public TakipDosyasiTuru Tur { get; set; }
        public TakipDosyasiDurum Durum { get; set; }
        public string? IhaleNo { get; set; }
        public string? KotaKodu { get; set; }
        public DateTime? BaslangicTarihi { get; set; }
        public DateTime? BitisTarihi { get; set; }
        public List<string> Kurumlar { get; set; } = new();
        public int SozlesmeSayisi { get; set; }
        public int KalemSayisi { get; set; }
        public int CihazSayisi { get; set; }
        public CtTutarlar AylikBeklenen { get; set; } = new();

        /// <summary>Dosyada bir eksik var: sözleşmesiz, kalemsiz sözleşme ya da Ship-to'su olmayan kurum.</summary>
        public List<string> Eksikler { get; set; } = new();
        public int? KalanGun { get; set; }
    }

    public class TakipDosyasiFormVm
    {
        public int? TakipDosyasiID { get; set; }
        public bool Yeni => !TakipDosyasiID.HasValue || TakipDosyasiID.Value <= 0;

        [Required(ErrorMessage = "Dosya adı zorunlu."), StringLength(200)]
        public string Ad { get; set; } = "";

        public int TedarikciID { get; set; }
        public TakipDosyasiTuru Tur { get; set; } = TakipDosyasiTuru.Ihale;
        public TakipDosyasiDurum Durum { get; set; } = TakipDosyasiDurum.Aktif;
        public int? KotaID { get; set; }

        [StringLength(100)]
        public string? IhaleNo { get; set; }
        public DateTime? BaslangicTarihi { get; set; }
        public DateTime? BitisTarihi { get; set; }

        [StringLength(100)]
        public string? Sorumlu { get; set; }

        [StringLength(1000)]
        public string? Aciklama { get; set; }

        public List<int> HospitalIDler { get; set; } = new();

        // Seçenekler
        public List<CtSecenek> Tedarikciler { get; set; } = new();
        public List<CtSecenek> Hastaneler { get; set; } = new();
        public List<CtSecenek> Kotalar { get; set; } = new();
        /// <summary>HospitalID → hastane kartındaki / Hastane Birimleri'ndeki ihale numarası (öneri için).</summary>
        public Dictionary<int, string> HastaneIhaleNolari { get; set; } = new();
        public List<string> Hatalar { get; set; } = new();
    }

    public class TakipDosyasiDetayVm
    {
        public int TakipDosyasiID { get; set; }
        public string Ad { get; set; } = "";
        public int TedarikciID { get; set; }
        public string TedarikciAdi { get; set; } = "";
        public TakipDosyasiTuru Tur { get; set; }
        public TakipDosyasiDurum Durum { get; set; }
        public string? IhaleNo { get; set; }
        public int? KotaID { get; set; }
        public string? KotaAdi { get; set; }
        public DateTime? BaslangicTarihi { get; set; }
        public DateTime? BitisTarihi { get; set; }
        public string? Sorumlu { get; set; }
        public string? Aciklama { get; set; }
        public string? SonGuncelleme { get; set; }

        public List<DosyaKurumVm> Kurumlar { get; set; } = new();
        public List<SozlesmeOzetVm> Sozlesmeler { get; set; } = new();
        public List<CtCihazSatirVm> Cihazlar { get; set; } = new();
        public CtBirimSecenekleri Birimler { get; set; } = new();
        public BeklenenTabloVm Takvim { get; set; } = new();
        public CtTutarlar AylikBeklenen { get; set; } = new();
        public List<string> Eksikler { get; set; } = new();

        /// <summary>Detaydaki takvimin ilk ayı (yyyy-MM).</summary>
        public DateTime TakvimBaslangic { get; set; }
    }

    public class DosyaKurumVm
    {
        public int HospitalID { get; set; }
        public string Ad { get; set; } = "";
        public List<string> MusteriNolar { get; set; } = new();
        public int CihazSayisi { get; set; }
        public CtTutarlar AylikBeklenen { get; set; } = new();
    }

    public class SozlesmeOzetVm
    {
        public int SozlesmeID { get; set; }
        public string SapSozlesmeNo { get; set; } = "";
        public string? ProformaNo { get; set; }
        public DateTime? ProformaTarihi { get; set; }
        public DateTime BaslangicTarihi { get; set; }
        public DateTime? BitisTarihi { get; set; }
        public string ParaBirimi { get; set; } = "USD";
        public string? Aciklama { get; set; }
        public string? FaturaMusteriNo { get; set; }
        public int? VadeGun { get; set; }
        /// <summary>Fiyatlar faturadan alındı, proformayla henüz doğrulanmadı.</summary>
        public bool Dogrulanmadi { get; set; }
        public string? DogrulamaBilgi { get; set; }
        public List<SozlesmeKalemSatirVm> Kalemler { get; set; } = new();
        public decimal AylikBeklenen { get; set; }
    }

    public class SozlesmeKalemSatirVm
    {
        public int SozlesmeKalemID { get; set; }
        public int Sira { get; set; }
        public BedelTuru BedelTuru { get; set; }
        public string? MalzemeKodu { get; set; }
        public string Tanim { get; set; } = "";
        public string? HastaneAdi { get; set; }
        public int? CihazID { get; set; }
        public string? CihazSeri { get; set; }
        public string? CihazModel { get; set; }
        public decimal Miktar { get; set; }
        public decimal BirimTutar { get; set; }
        public decimal DonemTutari { get; set; }
        public FaturaSikligi Siklik { get; set; }
        public DateTime Baslangic { get; set; }
        public DateTime? Bitis { get; set; }
        public bool Gecmis { get; set; }
        public bool Gelecek { get; set; }
        public decimal AylikEsdeger { get; set; }
    }

    // ── Sözleşme formu ──────────────────────────────────────────

    public class SozlesmeFormVm
    {
        public int? SozlesmeID { get; set; }
        public bool Yeni => !SozlesmeID.HasValue || SozlesmeID.Value <= 0;

        public int TakipDosyasiID { get; set; }
        public string DosyaAdi { get; set; } = "";
        public string TedarikciAdi { get; set; } = "";

        [StringLength(30)]
        public string? SapSozlesmeNo { get; set; }
        [StringLength(50)]
        public string? ProformaNo { get; set; }
        public DateTime? ProformaTarihi { get; set; }
        public DateTime? BaslangicTarihi { get; set; }
        public DateTime? BitisTarihi { get; set; }
        [StringLength(3)]
        public string ParaBirimi { get; set; } = "USD";
        /// <summary>Faturanın kesildiği Ship-to (boşsa cihazın hastanesiyle karşılaştırılır).</summary>
        [StringLength(30)]
        public string? FaturaMusteriNo { get; set; }
        public int? VadeGun { get; set; }
        [StringLength(1000)]
        public string? Aciklama { get; set; }

        public List<SozlesmeKalemFormVm> Kalemler { get; set; } = new();

        // Seçenekler
        /// <summary>Önce dosyanın kurumları (Ek = "dosya"), sonra diğerleri.</summary>
        public List<CtSecenek> Hastaneler { get; set; } = new();
        /// <summary>Ad = "SERİ · Model", Ek = yerleşik olduğu kurum.</summary>
        public List<CtSecenek> Cihazlar { get; set; } = new();

        public string? KaynakDosya { get; set; }
        public List<string> Hatalar { get; set; } = new();
        public List<string> Uyarilar { get; set; } = new();
    }

    public class SozlesmeKalemFormVm
    {
        public int? SozlesmeKalemID { get; set; }
        public BedelTuru BedelTuru { get; set; } = BedelTuru.Aos;
        public string? MalzemeKodu { get; set; }
        public string? Tanim { get; set; }
        public int? HospitalID { get; set; }
        public int? CihazID { get; set; }
        /// <summary>Metin: "1", "2,5"</summary>
        public string? Miktar { get; set; }
        /// <summary>Metin: "386", "1.250,50", "1250.50"</summary>
        public string? BirimTutar { get; set; }
        public FaturaSikligi Siklik { get; set; } = FaturaSikligi.Aylik;
        public DateTime? BaslangicTarihi { get; set; }
        public DateTime? BitisTarihi { get; set; }
        public string? Aciklama { get; set; }

        public bool Bos => string.IsNullOrWhiteSpace(Tanim) && string.IsNullOrWhiteSpace(MalzemeKodu)
                           && string.IsNullOrWhiteSpace(BirimTutar) && !CihazID.HasValue;
    }

    // ── Beklenen faturalar takvimi ──────────────────────────────

    public class BeklenenTabloVm
    {
        public List<DateTime> Aylar { get; set; } = new();
        public List<BeklenenSatirVm> Satirlar { get; set; } = new();

        /// <summary>Para birimi → her ayın toplamı.</summary>
        public Dictionary<string, decimal[]> AyToplamlari { get; set; } = new();
        public CtTutarlar GenelToplam { get; set; } = new();
    }

    public class BeklenenSatirVm
    {
        public string Grup { get; set; } = "";
        public int? HospitalID { get; set; }
        public int TakipDosyasiID { get; set; }
        public string DosyaAdi { get; set; } = "";
        public string Baslik { get; set; } = "";
        public string? Alt { get; set; }
        public string ParaBirimi { get; set; } = "USD";
        public decimal[] Tutarlar { get; set; } = Array.Empty<decimal>();
        public decimal Toplam { get; set; }
    }

    public class FaturalamaPlaniVm
    {
        public int Yil { get; set; }
        public int? TedarikciID { get; set; }
        public int? HospitalID { get; set; }
        public bool Kalemli { get; set; }
        public List<CtSecenek> Tedarikciler { get; set; } = new();
        public List<CtSecenek> Hastaneler { get; set; } = new();
        public BeklenenTabloVm Tablo { get; set; } = new();
        public int TanimsizKurum { get; set; }
    }

    // ── Cihaz ───────────────────────────────────────────────────

    public class CtCihazListeVm
    {
        public List<CtCihazSatirVm> Cihazlar { get; set; } = new();
        public List<CtSecenek> Tedarikciler { get; set; } = new();
        public List<CtSecenek> Hastaneler { get; set; } = new();

        public int? TedarikciID { get; set; }
        public int? HospitalID { get; set; }

        public int Toplam { get; set; }
        public int Kira { get; set; }
        public int Satis { get; set; }
        public int Bosta { get; set; }
        public int PlansizKira { get; set; }
    }

    public class CtCihazSatirVm
    {
        public int CihazID { get; set; }
        public string SeriNo { get; set; } = "";
        public string Model { get; set; } = "";
        public string? MalzemeKodu { get; set; }
        public CihazTuru Tur { get; set; }
        public string TedarikciAdi { get; set; } = "";
        public bool Aktif { get; set; }

        public int? HospitalID { get; set; }
        public string? HastaneAdi { get; set; }
        public CihazMulkiyet? Mulkiyet { get; set; }
        public DateTime? YerlesimBaslangic { get; set; }
        public string? Konum { get; set; }
        public int? TakipDosyasiID { get; set; }
        public string? DosyaAdi { get; set; }
        public int PlanKalemSayisi { get; set; }
    }

    public class CtCihazFormVm
    {
        public int? CihazID { get; set; }
        public bool Yeni => !CihazID.HasValue || CihazID.Value <= 0;

        public int TedarikciID { get; set; }
        [StringLength(60)]
        public string? SeriNo { get; set; }
        [StringLength(150)]
        public string? Model { get; set; }
        [StringLength(40)]
        public string? MalzemeKodu { get; set; }
        public CihazTuru Tur { get; set; } = CihazTuru.Analizor;
        [StringLength(500)]
        public string? Aciklama { get; set; }
        public bool Aktif { get; set; } = true;

        // İlk yerleşim (yalnız yeni kayıtta)
        public int? HospitalID { get; set; }
        public CihazMulkiyet Mulkiyet { get; set; } = CihazMulkiyet.Kira;
        public DateTime? BaslangicTarihi { get; set; }
        public int? BirimId { get; set; }
        [StringLength(150)]
        public string? Konum { get; set; }
        public int? TakipDosyasiID { get; set; }

        public List<CtSecenek> Tedarikciler { get; set; } = new();
        public List<CtSecenek> Hastaneler { get; set; } = new();
        public List<CtSecenek> Dosyalar { get; set; } = new();
        public CtBirimSecenekleri Birimler { get; set; } = new();
        public List<string> Hatalar { get; set; } = new();
    }

    public class CtCihazDetayVm
    {
        public CtCihazSatirVm Ozet { get; set; } = new();
        public string? Aciklama { get; set; }
        public string? SonGuncelleme { get; set; }
        public List<CtYerlesimSatirVm> Yerlesimler { get; set; } = new();
        public List<CtCihazPlanKalemVm> PlanKalemleri { get; set; } = new();

        public CtYerlesimFormVm YeniYerlesim { get; set; } = new();
        public List<CtSecenek> Hastaneler { get; set; } = new();
        public List<CtSecenek> Dosyalar { get; set; } = new();
        public CtBirimSecenekleri Birimler { get; set; } = new();
    }

    /// <summary>
    /// Yerleşim formundaki birim listesi. Seçilen hastanenin Hastane Birimleri'nde kayıtlı
    /// (aktif) birimleri listenin başında gösterilir.
    /// </summary>
    public class CtBirimSecenekleri
    {
        public List<CtSecenek> Tumu { get; set; } = new();
        /// <summary>HospitalID → o hastanede aktif kayıtlı birimlerin Id'leri.</summary>
        public Dictionary<int, List<int>> HastaneBirimleri { get; set; } = new();
    }

    public class CtYerlesimSatirVm
    {
        public int CihazYerlesimID { get; set; }
        public string HastaneAdi { get; set; } = "";
        public CihazMulkiyet Mulkiyet { get; set; }
        public DateTime BaslangicTarihi { get; set; }
        public DateTime? BitisTarihi { get; set; }
        public string? Konum { get; set; }
        public string? DosyaAdi { get; set; }
        public int? TakipDosyasiID { get; set; }
        public string? Aciklama { get; set; }
        public string? OlusturanAd { get; set; }
    }

    public class CtCihazPlanKalemVm
    {
        public int TakipDosyasiID { get; set; }
        public string DosyaAdi { get; set; } = "";
        public int SozlesmeID { get; set; }
        public string SapSozlesmeNo { get; set; } = "";
        public string Tanim { get; set; } = "";
        public BedelTuru BedelTuru { get; set; }
        public decimal DonemTutari { get; set; }
        public string ParaBirimi { get; set; } = "USD";
        public FaturaSikligi Siklik { get; set; }
        public DateTime Baslangic { get; set; }
        public DateTime? Bitis { get; set; }
    }

    public class CtYerlesimFormVm
    {
        public int CihazID { get; set; }
        public int HospitalID { get; set; }
        public CihazMulkiyet Mulkiyet { get; set; } = CihazMulkiyet.Kira;
        public DateTime? BaslangicTarihi { get; set; }
        public int? BirimId { get; set; }
        [StringLength(150)]
        public string? Konum { get; set; }
        public int? TakipDosyasiID { get; set; }
        [StringLength(500)]
        public string? Aciklama { get; set; }
    }

    public class CtCihazAktarimSonucVm
    {
        public string DosyaAdi { get; set; } = "";
        public bool Kaydedildi { get; set; }
        public int Eklenen { get; set; }
        public int Guncellenen { get; set; }
        public int Tasinan { get; set; }
        public int Degismeyen { get; set; }
        public List<string> Hatalar { get; set; } = new();
        public List<string> Uyarilar { get; set; } = new();
    }

    // ── Müşteri no (Ship-to) eşleşmeleri ───────────────────────

    public class MusteriNoListeVm
    {
        public List<MusteriNoSatirVm> Satirlar { get; set; } = new();
        public List<CtSecenek> Tedarikciler { get; set; } = new();
        public List<CtSecenek> Hastaneler { get; set; } = new();
        public int? TedarikciID { get; set; }
        public int Bagsiz { get; set; }
        public MusteriNoFormVm Form { get; set; } = new();
        public List<string> Hatalar { get; set; } = new();
    }

    public class MusteriNoSatirVm
    {
        public int TedarikciMusteriNoID { get; set; }
        public int TedarikciID { get; set; }
        public string TedarikciAdi { get; set; } = "";
        public string MusteriNo { get; set; } = "";
        public string? Ad { get; set; }
        public int? HospitalID { get; set; }
        public string? HastaneAdi { get; set; }
        public string? Aciklama { get; set; }
        public int DosyaSayisi { get; set; }
    }

    public class MusteriNoFormVm
    {
        public int? TedarikciMusteriNoID { get; set; }
        public int TedarikciID { get; set; }
        [StringLength(30)]
        public string? MusteriNo { get; set; }
        [StringLength(250)]
        public string? Ad { get; set; }
        public int? HospitalID { get; set; }
        [StringLength(500)]
        public string? Aciklama { get; set; }
    }
}
