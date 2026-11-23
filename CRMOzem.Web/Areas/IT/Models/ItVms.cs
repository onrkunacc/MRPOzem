using CRMOzem.Core.BilgiIslem;
using CRMOzem.Core.Enums;
using CRMOzem.Core.Inventory;
using System.ComponentModel.DataAnnotations;

namespace CRMOzem.Web.Areas.IT.Models
{
    public static class ItMetin
    {
        public static string Durum(AssetStatus s) => s switch
        {
            AssetStatus.Available => "Boşta",
            AssetStatus.InUse => "Zimmette",
            AssetStatus.Repair => "Arızalı / Serviste",
            AssetStatus.Retired => "Hurdaya çıktı",
            _ => s.ToString()
        };

        public static string DurumSinif(AssetStatus s) => s switch
        {
            AssetStatus.Available => "ym-durum-ok",
            AssetStatus.InUse => "ym-durum-zimmet",
            AssetStatus.Repair => "ym-durum-bekliyor",
            _ => "ym-durum-pasif"
        };

        public static readonly string[] Kategoriler =
            { "Laptop", "Masaüstü Bilgisayar", "Monitör", "Telefon", "Tablet", "Yazıcı", "Ağ Cihazı", "Sunucu", "Hat / SIM", "Aksesuar", "Diğer" };

        public static string Yerel(DateTime utc) => utc.ToLocalTime().ToString("dd.MM.yyyy");
        public static string YerelSaat(DateTime utc) => utc.ToLocalTime().ToString("dd.MM.yyyy HH:mm");

        public static string Sure(DateTime basUtc, DateTime? bitUtc = null)
        {
            var gun = (int)((bitUtc ?? DateTime.UtcNow) - basUtc).TotalDays;
            if (gun < 1) return "bugün";
            if (gun < 31) return $"{gun} gün";
            if (gun < 365) return $"{gun / 30} ay";
            var y = gun / 365; var a = (gun % 365) / 30;
            return a > 0 ? $"{y} yıl {a} ay" : $"{y} yıl";
        }

        public static string CihazAdi(Asset a) => $"{a.Brand} {a.Model}".Trim();
    }

    // ── Panel ────────────────────────────────────────────────────

    public class ItPanelVm
    {
        public int CihazToplam { get; set; }
        public int Zimmette { get; set; }
        public int Bosta { get; set; }
        public int Arizali { get; set; }
        public int ZimmetliKisi { get; set; }
        public int KasaKayit { get; set; }
        public bool KasaHazir { get; set; }

        public List<ItYenileme> YaklasanYenilemeler { get; set; } = new();
        public List<Asset> GarantisiBitenler { get; set; } = new();
        public List<ZimmetHareketVm> SonHareketler { get; set; } = new();
        public List<(string Kategori, int Toplam, int Zimmette)> Kategoriler { get; set; } = new();
    }

    // ── Cihazlar ─────────────────────────────────────────────────

    public class CihazSatirVm
    {
        public Asset Cihaz { get; set; } = null!;
        public string? Kimde { get; set; }
        public int? KimdeAssigneeId { get; set; }
        public DateTime? VerilisUtc { get; set; }
    }

    public class CihazListeVm
    {
        public List<CihazSatirVm> Satirlar { get; set; } = new();
        public string? Q { get; set; }
        public string? Kategori { get; set; }
        public AssetStatus? Durum { get; set; }
        public string? Konum { get; set; }
        public List<string> Konumlar { get; set; } = new();
        public List<string> KategoriSecenek { get; set; } = new();
        public Dictionary<AssetStatus, int> DurumSayilari { get; set; } = new();
        public int Toplam { get; set; }
        public int Sayfa { get; set; } = 1;
        public int ToplamSayfa { get; set; } = 1;
    }

    public class CihazFormVm
    {
        public int? Id { get; set; }

        [Required(ErrorMessage = "Kategori seçin.")] public string Category { get; set; } = "";
        [Required(ErrorMessage = "Marka gerekli.")] public string Brand { get; set; } = "";
        [Required(ErrorMessage = "Model gerekli.")] public string Model { get; set; } = "";
        public string? SerialNumber { get; set; }
        public string? InventoryTag { get; set; }
        public string? ImeiNo { get; set; }
        public string? BarcodeNo { get; set; }
        public string? Konum { get; set; }
        [DataType(DataType.Date)] public DateTime? AlisTarihi { get; set; }
        [DataType(DataType.Date)] public DateTime? GarantiBitis { get; set; }
        public string? Notlar { get; set; }

        /// <summary>Yeni cihazda kaç adet (aynı model, seri no'suz toplu ekleme).</summary>
        [Range(1, 50)] public int Adet { get; set; } = 1;

        public List<string> Konumlar { get; set; } = new();
        public List<string> Markalar { get; set; } = new();
    }

    public class CihazDetayVm
    {
        public Asset Cihaz { get; set; } = null!;
        public List<ZimmetKalemVm> Gecmis { get; set; } = new();
        public ZimmetKalemVm? Aktif => Gecmis.FirstOrDefault(g => g.IadeUtc == null);
    }

    // ── Zimmet ───────────────────────────────────────────────────

    public class ZimmetKalemVm
    {
        public int ItemId { get; set; }
        public int AssignmentId { get; set; }
        public int AssigneeId { get; set; }
        public string Kisi { get; set; } = "";
        public string? KisiUnvan { get; set; }
        public string? KisiBirim { get; set; }
        public Asset Cihaz { get; set; } = null!;
        public DateTime VerilisUtc { get; set; }
        public DateTime? IadeUtc { get; set; }
        public string? TeslimDurumu { get; set; }
        public string? IadeDurumu { get; set; }
        public string? Not { get; set; }
    }

    public class ZimmetKisiOzetVm
    {
        public int AssigneeId { get; set; }
        public string Kisi { get; set; } = "";
        public string? Unvan { get; set; }
        public string? Birim { get; set; }
        public bool SistemKullanicisi { get; set; }
        public bool Ayrildi { get; set; }
        public List<ZimmetKalemVm> Kalemler { get; set; } = new();
    }

    public class ZimmetListeVm
    {
        public List<ZimmetKisiOzetVm> Kisiler { get; set; } = new();
        public string? Q { get; set; }
        public string? Kategori { get; set; }
        public List<string> KategoriSecenek { get; set; } = new();
        public int ToplamKalem => Kisiler.Sum(k => k.Kalemler.Count);
        public int AyrilanKisiZimmet => Kisiler.Count(k => k.Ayrildi);
    }

    public class ZimmetKisiVm
    {
        public Assignee Kisi { get; set; } = null!;
        public bool Ayrildi { get; set; }
        public List<ZimmetKalemVm> Aktif { get; set; } = new();
        public List<ZimmetKalemVm> Gecmis { get; set; } = new();
        public List<(int AssignmentId, DateTime TarihUtc, int Kalem, List<Document> Belgeler)> Tutanaklar { get; set; } = new();
    }

    public class KisiSecenekVm
    {
        /// <summary>"a:12" (kayıtlı zimmet kişisi) ya da "u:{userId}" (henüz zimmet kişisi olmayan kullanıcı)</summary>
        public string Deger { get; set; } = "";
        public string Ad { get; set; } = "";
        public string? Alt { get; set; }
    }

    public class ZimmetVerVm
    {
        public string? Kisi { get; set; }

        // Yeni dış kişi (sistemde hesabı olmayan)
        public bool YeniKisi { get; set; }
        public string? YeniAd { get; set; }
        public string? YeniUnvan { get; set; }
        public string? YeniBirim { get; set; }
        public string? YeniTelefon { get; set; }

        public List<int> CihazIdleri { get; set; } = new();
        [DataType(DataType.Date)] public DateTime Tarih { get; set; } = DateTime.Today;
        public string? TeslimDurumu { get; set; }
        public string? Not { get; set; }

        // Hat zimmeti (tutanakta görünür)
        public string? HatOperator { get; set; }
        public string? HatNo { get; set; }
        public string? HatYurtdisi { get; set; }

        /// <summary>Çift gönderimi engellemek için tek kullanımlık form anahtarı.</summary>
        public string? FormAnahtari { get; set; }

        public List<KisiSecenekVm> KisiSecenekleri { get; set; } = new();
        public List<Asset> BostaCihazlar { get; set; } = new();
    }

    public class ZimmetHareketVm
    {
        public DateTime ZamanUtc { get; set; }
        public bool Iade { get; set; }
        public int AssigneeId { get; set; }
        public string Kisi { get; set; } = "";
        public Asset Cihaz { get; set; } = null!;
        public string? Durum { get; set; }
    }

    public class HareketListeVm
    {
        public List<ZimmetHareketVm> Hareketler { get; set; } = new();
        public DateTime Bas { get; set; }
        public DateTime Bit { get; set; }
        public string? Q { get; set; }
    }

    // ── Yenilemeler ──────────────────────────────────────────────

    public class YenilemeListeVm
    {
        public List<ItYenileme> Kayitlar { get; set; } = new();
        public bool PasifleriGoster { get; set; }
        public string? Tur { get; set; }
    }

    // ── Kasa ─────────────────────────────────────────────────────

    public class KasaSatirVm
    {
        public KasaKaydi Kayit { get; set; } = null!;
        /// <summary>Arama şifrenin kendisiyle eşleşti</summary>
        public bool SifreEslesti { get; set; }
        public bool NotEslesti { get; set; }
        public bool SifreVar { get; set; }
        public bool NotVar { get; set; }
    }

    public class KasaListeVm
    {
        public List<KasaSatirVm> Satirlar { get; set; } = new();
        public string? Q { get; set; }
        public string? Tur { get; set; }
        public Dictionary<string, int> TurSayilari { get; set; } = new();
        public int Toplam { get; set; }
        public DateTime KilitBitisUtc { get; set; }
    }

    public class KasaFormVm
    {
        public int? Id { get; set; }
        [Required(ErrorMessage = "Tür seçin.")] public string Tur { get; set; } = "Sunucu";
        [Required(ErrorMessage = "Başlık gerekli."), MaxLength(200)] public string Baslik { get; set; } = "";
        [MaxLength(500)] public string? Adres { get; set; }
        [MaxLength(300)] public string? KullaniciAdi { get; set; }
        public string? Sifre { get; set; }
        public string? Not { get; set; }
        [MaxLength(300)] public string? Etiketler { get; set; }
        public bool Favori { get; set; }
    }

    public class KasaGecmisVm
    {
        public KasaKaydi Kayit { get; set; } = null!;
        public List<KasaErisim> Erisimler { get; set; } = new();
    }
}
