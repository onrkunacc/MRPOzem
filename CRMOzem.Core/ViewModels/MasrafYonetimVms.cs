using System;
using System.Collections.Generic;
using System.Linq;

namespace CRMOzem.Core.ViewModels
{
    // ── Kategoriler ─────────────────────────────────────────────

    public class MkKategoriVm
    {
        public int Id { get; set; }
        public string Ad { get; set; } = "";
        public int? UstKategoriId { get; set; }
        public int Sira { get; set; }
        public bool Aktif { get; set; }
        public string? Aciklama { get; set; }
        public string TamAd { get; set; } = "";
        /// <summary>Bu kategoriye (ana kategoride: alt kategorilerine de) bağlı masraf sayısı.</summary>
        public int KullanimSayisi { get; set; }
        public decimal KullanimTutari { get; set; }
        public List<MkKategoriVm> Altlar { get; set; } = new();
    }

    /// <summary>Masraf girişinde seçilebilen kategori (alt kategori ya da altı olmayan ana kategori).</summary>
    public class MkSecenekVm
    {
        public int Id { get; set; }
        public string Ad { get; set; } = "";
        public string TamAd { get; set; } = "";
        /// <summary>Alt kategoriyse ana kategorinin adı (gruplu gösterim için).</summary>
        public string? UstAd { get; set; }
        public int? UstId { get; set; }
        public string? Aciklama { get; set; }
    }

    public class MkKaydetVm
    {
        public int? Id { get; set; }
        public string Ad { get; set; } = "";
        public int? UstKategoriId { get; set; }
        public string? Aciklama { get; set; }
        public bool Aktif { get; set; } = true;
    }

    // ── Eski kayıtları sınıflandırma ───────────────────────────────

    public class MsSayfaVm
    {
        public int ToplamKalem { get; set; }
        public int Siniflandirilmamis { get; set; }
        public decimal SiniflandirilmamisTutar { get; set; }
        /// <summary>Ekranda gösterilen (süzgeçten geçen) kalem sayısı.</summary>
        public int Gosterilen => Gruplar.Sum(g => g.Adet);
        public string? Guven { get; set; }
        public string? Ara { get; set; }
        public List<MsGrupVm> Gruplar { get; set; } = new();
        public List<MkSecenekVm> Secenekler { get; set; } = new();
        public Dictionary<string, int> GuvenSayilari { get; set; } = new();
    }

    /// <summary>Aynı eski kategoriden aynı hedefe önerilen kalemler.</summary>
    public class MsGrupVm
    {
        public string Anahtar { get; set; } = "";
        public string EskiKategori { get; set; } = "";
        /// <summary>Aynı sadeleşmiş ada düşen farklı yazımlar (Yemek, yemek, YEMEK…).</summary>
        public List<string> Yazimlar { get; set; } = new();
        public int? HedefId { get; set; }
        public string HedefAd { get; set; } = "";
        public string Guven { get; set; } = "";
        public string Neden { get; set; } = "";
        public int Adet => Satirlar.Count;
        public decimal Toplam => Satirlar.Sum(s => s.Tutar);
        public List<MsSatirVm> Satirlar { get; set; } = new();
    }

    public class MsSatirVm
    {
        public int Id { get; set; }
        public DateTime Tarih { get; set; }
        public string Aciklama { get; set; } = "";
        public decimal Tutar { get; set; }
        public string Kullanici { get; set; } = "";
    }

    public class MsUygulaVm
    {
        public List<MsUygulaGrupVm> Gruplar { get; set; } = new();
        /// <summary>Gruptan farklı kategoriye atanan tek tek kalemler.</summary>
        public List<MsIstisnaVm> Istisnalar { get; set; } = new();
    }

    public class MsUygulaGrupVm
    {
        public bool Secili { get; set; }
        /// <summary>Virgülle ayrılmış ExpenseDetail Id'leri.</summary>
        public string Idler { get; set; } = "";
        public int? KategoriId { get; set; }
    }

    public class MsIstisnaVm
    {
        public int Id { get; set; }
        public int? KategoriId { get; set; }
    }

    // ── Kart kullanıcıları ────────────────────────────────────────

    public class KartKullaniciVm
    {
        public string UserId { get; set; } = "";
        public string FullName { get; set; } = "";
        public string? Email { get; set; }
        public string? Departman { get; set; }
        public bool KartVar { get; set; }
        /// <summary>Kart numarasının son 4 hanesi (profilde girildiyse).</summary>
        public string? KartSon4 { get; set; }
        public int KesimGunu { get; set; }
        public bool AktifCalisan { get; set; }
        public int RaporSayisi { get; set; }
        public DateTime? SonMasrafAyi { get; set; }
        public decimal Son12AyToplam { get; set; }
    }
}
