using CRMOzem.Core.Models;
using Microsoft.AspNetCore.Http;
using System.ComponentModel.DataAnnotations;

namespace CRMOzem.Web.Egitim
{
    /// <summary>Bir kişinin bir eğitimdeki durumu.</summary>
    public enum EgitimDurumu
    {
        Bekliyor = 0,       // atanmış, hiçbir şey yapılmamış
        Basladi = 1,        // online: linke girdi / sınav yapılmadı
        Tamamlandi = 2,     // online tamamlandı, doküman okundu, yüz yüze katıldı
        Katilmadi = 3,      // yüz yüze: İK "katılmadı" işaretledi
        YoklamaBekliyor = 4 // yüz yüze: tarih geçti, İK henüz işaretlemedi
    }

    public static class EgitimMetin
    {
        public static string Durum(EgitimDurumu d, string tur) => d switch
        {
            EgitimDurumu.Tamamlandi => tur == EgitimTurleri.Dokuman ? "Okundu" : tur == EgitimTurleri.YuzYuze ? "Katıldı" : "Tamamlandı",
            EgitimDurumu.Basladi => "Başladı",
            EgitimDurumu.Katilmadi => "Katılmadı",
            EgitimDurumu.YoklamaBekliyor => "Yoklama bekliyor",
            _ => tur == EgitimTurleri.YuzYuze ? "Planlandı" : "Bekliyor"
        };

        public static string Sinif(EgitimDurumu d, bool gecikti) => d switch
        {
            EgitimDurumu.Tamamlandi => "ym-durum-ok",
            EgitimDurumu.Katilmadi => "ym-durum-tehlike",
            _ when gecikti => "ym-durum-tehlike",
            EgitimDurumu.Basladi => "ym-durum-zimmet",
            _ => "ym-durum-bekliyor"
        };
    }

    // ── Çalışan tarafı ───────────────────────────────────────────

    public class EgitimKartVm
    {
        public Training Egitim { get; set; } = null!;
        public EgitimDurumu Durum { get; set; }
        public DateTime? TamamlanmaUtc { get; set; }
        public int SoruSayisi { get; set; }
        public int? Dogru { get; set; }
        public int? Toplam { get; set; }

        public bool Bitti => Durum == EgitimDurumu.Tamamlandi || Durum == EgitimDurumu.Katilmadi;
        public bool Gecikti => !Bitti && Egitim.SonTarih.HasValue && Egitim.SonTarih.Value.Date < DateTime.Today;
        public int? KalanGun => Egitim.SonTarih.HasValue ? (Egitim.SonTarih.Value.Date - DateTime.Today).Days : null;
    }

    public class EgitimlerimVm
    {
        public List<EgitimKartVm> Bekleyen { get; set; } = new();
        public List<EgitimKartVm> Biten { get; set; } = new();
    }

    public class EgitimDetayVm
    {
        public EgitimKartVm Kart { get; set; } = null!;
        public List<TrainingQuestion> Sorular { get; set; } = new();
        /// <summary>Soru Id → kişinin verdiği cevap (sınav yapıldıysa)</summary>
        public Dictionary<int, TrainingAnswer> Cevaplar { get; set; } = new();
    }

    // ── İK tarafı ────────────────────────────────────────────────

    public class IkEgitimSatirVm
    {
        public Training Egitim { get; set; } = null!;
        public int Atanan { get; set; }
        public int Tamamlayan { get; set; }
        public int Geciken { get; set; }
        public int Yuzde => Atanan == 0 ? 0 : (int)Math.Round(Tamamlayan * 100.0 / Atanan);
    }

    public class IkEgitimListeVm
    {
        public List<IkEgitimSatirVm> Satirlar { get; set; } = new();
        public string? Tur { get; set; }
        public string? Q { get; set; }
        public Dictionary<string, int> TurSayilari { get; set; } = new();
    }

    public class KisiSecimVm
    {
        public string Id { get; set; } = "";
        public string Ad { get; set; } = "";
        public string? Unvan { get; set; }
        public string? Departman { get; set; }
    }

    public class SoruFormVm
    {
        public string? Metin { get; set; }
        public string? A { get; set; }
        public string? B { get; set; }
        public string? C { get; set; }
        public string? D { get; set; }
        public string Dogru { get; set; } = "A";
    }

    public class IkEgitimFormVm
    {
        public int? Id { get; set; }

        [Required] public string Tur { get; set; } = EgitimTurleri.Online;

        [Required(ErrorMessage = "Başlık gerekli."), MaxLength(200)]
        public string Baslik { get; set; } = "";

        [MaxLength(500)]
        public string? Aciklama { get; set; }

        [Required(ErrorMessage = "Tarih gerekli.")]
        public DateTime Tarih { get; set; } = DateTime.Today.AddHours(10);

        public DateTime? SonTarih { get; set; }

        // Online
        [MaxLength(1000)] public string? Link { get; set; }
        public List<SoruFormVm> Sorular { get; set; } = new();
        public bool SorularKilitli { get; set; }

        // Doküman
        public IFormFile? Dosya { get; set; }
        public string? MevcutDosyaAdi { get; set; }

        // Yüz yüze
        [MaxLength(200)] public string? Yer { get; set; }
        [MaxLength(150)] public string? Egitmen { get; set; }
        [Range(0, 6000)] public int? SureDakika { get; set; }

        public bool Yayinda { get; set; } = true;

        public List<string> AtananIdler { get; set; } = new();

        // Ekran için
        public List<KisiSecimVm> Kisiler { get; set; } = new();
    }

    public class IkKatilimciVm
    {
        public string UserId { get; set; } = "";
        public string UserName { get; set; } = "";
        public string Ad { get; set; } = "";
        public string? Unvan { get; set; }
        public string? Departman { get; set; }
        public EgitimDurumu Durum { get; set; }
        public DateTime? KatilimUtc { get; set; }
        public DateTime? TamamlanmaUtc { get; set; }
        public bool? Yoklama { get; set; }
        public string? YoklamaIsaretleyen { get; set; }
        public int? Dogru { get; set; }
        public int? Toplam { get; set; }
        public bool Gecikti { get; set; }
    }

    public class IkEgitimDetayVm
    {
        public Training Egitim { get; set; } = null!;
        public int SoruSayisi { get; set; }
        public List<IkKatilimciVm> Katilimcilar { get; set; } = new();
        public int Tamamlayan => Katilimcilar.Count(k => k.Durum == EgitimDurumu.Tamamlandi);
        public int Geciken => Katilimcilar.Count(k => k.Gecikti);
    }
}
