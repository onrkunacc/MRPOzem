using CRMOzem.Core.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace CRMOzem.Core.ViewModels
{
    // ═══════════════════════════════════════════════════════════════
    //  Aylık fatura kontrolü ekranlarının modelleri
    //  AyKontrolVm ay kapatılırken JSON olarak saklanır; alan adlarını değiştirmek
    //  kapatılmış ayların görünümünü bozar.
    // ═══════════════════════════════════════════════════════════════

    public class AyKontrolVm
    {
        public DateTime Ay { get; set; }
        public int TedarikciID { get; set; }
        public string TedarikciAdi { get; set; } = "";
        [JsonIgnore] public List<CtSecenek> Tedarikciler { get; set; } = new();

        [JsonIgnore] public bool Kapali { get; set; }
        [JsonIgnore] public string? KapanisBilgi { get; set; }
        /// <summary>Ay henüz sürüyor: "gelmedi" listesi kesin değildir.</summary>
        public bool AySuruyor { get; set; }

        public List<FkFaturaVm> Faturalar { get; set; } = new();
        public List<FkFaturaVm> KapsamDisi { get; set; } = new();
        public List<FkGelmeyenGrupVm> Gelmeyenler { get; set; } = new();
        /// <summary>Fiyatları faturadan alınmış ama proformayla doğrulanmamış sözleşmeler (bu ayın faturalarında geçenler).</summary>
        public List<FkDogrulanmamisVm> Dogrulanmamis { get; set; } = new();
        [JsonIgnore] public int OneriSayisi { get; set; }

        [JsonIgnore] public IEnumerable<FkFaturaVm> Uyanlar => Faturalar.Where(f => f.Acik && f.Sonuc == FaturaSonuc.Uyuyor);
        [JsonIgnore] public IEnumerable<FkFaturaVm> Farklilar => Faturalar.Where(f => f.Acik && f.Sonuc == FaturaSonuc.Farkli);
        [JsonIgnore] public IEnumerable<FkFaturaVm> Tanimsizlar => Faturalar.Where(f => f.Acik && f.Sonuc == FaturaSonuc.Tanimsiz);
        [JsonIgnore] public IEnumerable<FkFaturaVm> Bitenler => Faturalar.Where(f => !f.Acik);
        [JsonIgnore] public int GelmeyenAcik => Gelmeyenler.Count(g => !g.Karar.HasValue);
        [JsonIgnore] public int AcikIs => Faturalar.Count(f => f.Acik) + GelmeyenAcik;
        [JsonIgnore] public bool Kapatilabilir => !Kapali && !AySuruyor && Faturalar.Count > 0 && AcikIs == 0;
    }

    public class FkFaturaVm
    {
        public int GelenFaturaID { get; set; }
        public string FaturaNo { get; set; } = "";
        public DateTime Tarih { get; set; }
        public string? HastaneAdi { get; set; }
        public string? MusteriNo { get; set; }
        public string? MusteriAd { get; set; }
        public string? SapSozlesmeNo { get; set; }
        public int? SozlesmeID { get; set; }
        public int? TakipDosyasiID { get; set; }
        public string? DosyaAdi { get; set; }
        public bool Dogrulanmadi { get; set; }
        public decimal KdvHaric { get; set; }
        public string ParaBirimi { get; set; } = "TRY";
        public decimal? Doviz { get; set; }
        public string DovizPb { get; set; } = "USD";
        public decimal? Kur { get; set; }
        public int? VadeGun { get; set; }

        public FaturaSonuc Sonuc { get; set; }
        public FaturaKarar Karar { get; set; }
        /// <summary>Karar verildikten sonra kontrol sonucu değişti; fatura yeniden açıldı.</summary>
        public bool KararDustu { get; set; }
        public string? KararNotu { get; set; }
        public string? KararVerenAd { get; set; }
        public DateTime? KararTarihi { get; set; }
        [JsonIgnore] public bool Acik => Karar == FaturaKarar.Yok || KararDustu;

        public List<string> Farklar { get; set; } = new();
        public List<FkSatirVm> Satirlar { get; set; } = new();
    }

    public class FkSatirVm
    {
        public int No { get; set; }
        public string? MalzemeKodu { get; set; }
        public string? Tanim { get; set; }
        public string? SeriNo { get; set; }
        public int? CihazID { get; set; }
        public string? HastaneAdi { get; set; }
        public string? Mulkiyet { get; set; }
        public decimal Miktar { get; set; }
        public decimal Tutar { get; set; }
        public decimal? Doviz { get; set; }
        public decimal? Beklenen { get; set; }
        public string DovizPb { get; set; } = "USD";
        public decimal? KdvOrani { get; set; }
        public bool Farkli { get; set; }
    }

    /// <summary>Bir sözleşmede bu ay beklenip gelmeyen kalemler; karar sözleşme bazında verilir.</summary>
    public class FkGelmeyenGrupVm
    {
        public int SozlesmeID { get; set; }
        public string SapSozlesmeNo { get; set; } = "";
        public int TakipDosyasiID { get; set; }
        public string DosyaAdi { get; set; } = "";
        public string? HastaneAdi { get; set; }
        public decimal Tutar { get; set; }
        public string ParaBirimi { get; set; } = "USD";
        public List<FkGelmeyenKalemVm> Kalemler { get; set; } = new();
        public GelmeyenKarar? Karar { get; set; }
        public string? KararNotu { get; set; }
        public string? KararVerenAd { get; set; }
        public DateTime? KararTarihi { get; set; }
    }

    public class FkGelmeyenKalemVm
    {
        public int SozlesmeKalemID { get; set; }
        public string? MalzemeKodu { get; set; }
        public string Tanim { get; set; } = "";
        public string? SeriNo { get; set; }
        public string? HastaneAdi { get; set; }
        public decimal Tutar { get; set; }
    }

    public class FkDogrulanmamisVm
    {
        public int SozlesmeID { get; set; }
        public int TakipDosyasiID { get; set; }
        public string SapSozlesmeNo { get; set; } = "";
        public string DosyaAdi { get; set; } = "";
    }

    // ── Yükleme ─────────────────────────────────────────────────

    public class FkYuklemeVm
    {
        public int TedarikciID { get; set; }
        public List<CtSecenek> Tedarikciler { get; set; } = new();
        public bool Yuklendi { get; set; }
        public int Okunan { get; set; }
        public int Eklenen { get; set; }
        public int ZatenVar { get; set; }
        public int KapsamDisi { get; set; }
        public int BaskaSatici { get; set; }
        /// <summary>Eklenen faturaların aylara dağılımı.</summary>
        public List<(DateTime Ay, int Adet)> Aylar { get; set; } = new();
        public List<string> Hatalar { get; set; } = new();
        public int OneriSayisi { get; set; }
    }

    // ── Tanım önerileri ─────────────────────────────────────────

    public class FkOnerilerVm
    {
        public int TedarikciID { get; set; }
        public List<CtSecenek> Tedarikciler { get; set; } = new();
        public List<CtSecenek> Hastaneler { get; set; } = new();
        /// <summary>Açık dosyalar.</summary>
        public List<CtSecenek> Dosyalar { get; set; } = new();
        public List<FkOneriKartVm> Kartlar { get; set; } = new();
        public int FaturaSayisi { get; set; }
        public int AySayisi { get; set; }
    }

    /// <summary>Bir Ship-to numarasından gelen, henüz tanımlanmamış sözleşme ve bedeller.</summary>
    public class FkOneriKartVm
    {
        public int TedarikciID { get; set; }
        public string? MusteriNo { get; set; }
        public string? MusteriAd { get; set; }
        public int? HospitalID { get; set; }
        /// <summary>Hastane Ship-to eşleşmesinden değil, ad benzerliğinden önerildi.</summary>
        public bool HastaneTahmin { get; set; }
        /// <summary>null: seçilmedi · 0: yeni dosya</summary>
        public int? TakipDosyasiID { get; set; }
        public string? YeniDosyaAdi { get; set; }
        public DateTime? YeniDosyaBaslangic { get; set; }
        public DateTime? YeniDosyaBitis { get; set; }
        public CihazMulkiyet Mulkiyet { get; set; } = CihazMulkiyet.Kira;
        public List<FkOneriSozlesmeVm> Sozlesmeler { get; set; } = new();
    }

    public class FkOneriSozlesmeVm
    {
        public string SapSozlesmeNo { get; set; } = "";
        /// <summary>Sözleşme zaten tanımlı; yalnız yeni kalem eklenecek.</summary>
        public int? SozlesmeID { get; set; }
        public string? MevcutDosyaAdi { get; set; }
        /// <summary>Boşsa kartta seçilen dosya.</summary>
        public int? TakipDosyasiID { get; set; }
        public int? VadeGun { get; set; }
        public string? FaturaNolar { get; set; }
        public string? SiparisRef { get; set; }
        public List<FkOneriKalemVm> Kalemler { get; set; } = new();
    }

    public class FkOneriKalemVm
    {
        public bool Sec { get; set; }
        public string? MalzemeKodu { get; set; }
        public string? Tanim { get; set; }
        public string? SeriNo { get; set; }
        public string? Model { get; set; }
        public BedelTuru BedelTuru { get; set; }
        /// <summary>Metin (tr-TR): "386,00"</summary>
        public string? BirimTutar { get; set; }
        public string? Miktar { get; set; }
        public string? KdvOrani { get; set; }
        public FaturaSikligi Siklik { get; set; } = FaturaSikligi.Aylik;
        public DateTime? Baslangic { get; set; }
        /// <summary>Boşsa kartta seçilen.</summary>
        public CihazMulkiyet? Mulkiyet { get; set; }
        /// <summary>Boşsa kartta seçilen hastane.</summary>
        public int? HospitalID { get; set; }

        // yalnız gösterim
        public int GorulenAy { get; set; }
        public string? KayitliYer { get; set; }
        public List<string> Notlar { get; set; } = new();
    }

    // ── Malzeme kodları ─────────────────────────────────────────

    public class FkMalzemelerVm
    {
        public int TedarikciID { get; set; }
        public List<CtSecenek> Tedarikciler { get; set; } = new();
        public List<FkMalzemeVm> Malzemeler { get; set; } = new();
    }

    public class FkMalzemeVm
    {
        public int TedarikciMalzemeID { get; set; }
        public string MalzemeKodu { get; set; } = "";
        public string Tanim { get; set; } = "";
        public BedelTuru BedelTuru { get; set; }
        public string? KdvOrani { get; set; }
        public int KalemSayisi { get; set; }
    }

    // ── Bir hastaneye toplu cihaz ekleme ────────────────────────

    public class CtCihazTopluVm
    {
        public int TakipDosyasiID { get; set; }
        public int HospitalID { get; set; }
        public string? Model { get; set; }
        public CihazTuru Tur { get; set; } = CihazTuru.Analizor;
        public CihazMulkiyet Mulkiyet { get; set; } = CihazMulkiyet.Kira;
        public int? BirimId { get; set; }
        public DateTime? BaslangicTarihi { get; set; }
        /// <summary>Her satırda bir seri no (virgül ve noktalı virgülle de ayrılabilir).</summary>
        public string? Seriler { get; set; }
    }
}
