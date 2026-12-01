using CRMOzem.Core.Enums;
using CRMOzem.Core.Models;

namespace CRMOzem.Core.ViewModels
{
    public class KotaRaporFiltre
    {
        public int? KotaId { get; set; }
        public TedarikciGrup? TedarikciGrup { get; set; }
        /// <summary>Gider (varsayılan) / Gelir</summary>
        public KotaHareketTuru Tur { get; set; } = KotaHareketTuru.Gider;
        /// <summary>USD / TL</summary>
        public string Para { get; set; } = "USD";

        /// <summary>Karşılaştırılan (eski) dönem, "yyyy-MM".</summary>
        public string? ABas { get; set; }
        public string? ABit { get; set; }
        /// <summary>Bakılan (yeni) dönem, "yyyy-MM".</summary>
        public string? BBas { get; set; }
        public string? BBit { get; set; }

        /// <summary>Hesap karşılaştırması (yalnızca tek kota seçiliyken): iki KotaGiderHesapID.</summary>
        public int? HesapA { get; set; }
        public int? HesapB { get; set; }
    }

    public class KotaRaporVm
    {
        public KotaRaporFiltre Filtre { get; set; } = new();
        public List<KotaOptionVm> Kotalar { get; set; } = new();
        public string? SeciliKotaAd { get; set; }
        public bool Tl => Filtre.Para == "TL";
        public string Sembol => Tl ? "₺" : "$";
        public string TurAd => Filtre.Tur == KotaHareketTuru.Gelir ? "Gelir" : "Gider";
        public DateTime IlkAy { get; set; }
        public DateTime SonAy { get; set; }

        // ── 1) Yıl × ay matrisi ──
        public List<int> Yillar { get; set; } = new();
        /// <summary>[yıl][ay 1..12] → tutar</summary>
        public Dictionary<int, decimal[]> Matris { get; set; } = new();
        public Dictionary<int, decimal> YilToplam { get; set; } = new();
        /// <summary>[yıl][ay] → TL/USD ortalama kur (yalnızca TL karşılığı olan hareketlerden)</summary>
        public Dictionary<int, decimal?[]> KurMatris { get; set; } = new();

        // ── 2) Dönem karşılaştırma ──
        public string ADonemAd { get; set; } = "";
        public string BDonemAd { get; set; } = "";
        public decimal AToplam { get; set; }
        public decimal BToplam { get; set; }
        public decimal Fark => BToplam - AToplam;
        public decimal? FarkYuzde => AToplam != 0 ? Math.Round(Fark / Math.Abs(AToplam) * 100, 1) : null;
        public decimal AUsd { get; set; }
        public decimal BUsd { get; set; }
        public decimal ATl { get; set; }
        public decimal BTl { get; set; }
        public decimal? AKur => AUsd != 0 ? Math.Round(ATl / AUsd, 4) : null;
        public decimal? BKur => BUsd != 0 ? Math.Round(BTl / BUsd, 4) : null;
        /// <summary>TL farkının kurdan gelen kısmı: B_USD × (kurB − kurA)</summary>
        public decimal? KurEtkisiTl => AKur.HasValue && BKur.HasValue ? Math.Round(BUsd * (BKur.Value - AKur.Value), 2) : null;
        /// <summary>TL farkının tutar (adet/fiyat) değişiminden gelen kısmı: (B_USD − A_USD) × kurA</summary>
        public decimal? HacimEtkisiTl => AKur.HasValue ? Math.Round((BUsd - AUsd) * AKur.Value, 2) : null;

        public List<KotaRaporKirilim> KotaKirilim { get; set; } = new();
        public List<KotaRaporKirilim> TedarikciKirilim { get; set; } = new();
        public List<KotaRaporKirilim> KalemKirilim { get; set; } = new();
        public List<KotaRaporKirilim> HastaneKirilim { get; set; } = new();

        // ── 3) Birim fiyat değişiklikleri ──
        public List<KotaRaporFiyatDegisim> FiyatDegisimleri { get; set; } = new();
        public int FiyatArtisSayisi => FiyatDegisimleri.Count(f => f.Yuzde > 0);
        public int FiyatDususSayisi => FiyatDegisimleri.Count(f => f.Yuzde < 0);

        // ── 4) Hesaplanan aylık giderler (stok × proforma) ──
        public List<KotaRaporHesapAy> HesapAylari { get; set; } = new();
        public List<KotaRaporHesapSecim> HesapSecimleri { get; set; } = new();
        public KotaRaporHesapKarsilastirma? HesapKarsilastirma { get; set; }
    }

    public class KotaRaporKirilim
    {
        public string Ad { get; set; } = "";
        public string? Alt { get; set; }
        public decimal A { get; set; }
        public decimal B { get; set; }
        public decimal Fark => B - A;
        public decimal? Yuzde => A != 0 ? Math.Round(Fark / Math.Abs(A) * 100, 1) : null;
        /// <summary>Toplam farkın ne kadarı bu satırdan (%).</summary>
        public decimal? Pay { get; set; }
    }

    public class KotaRaporFiyatDegisim
    {
        public DateTime Tarih { get; set; }
        public int KotaID { get; set; }
        public string KotaAd { get; set; } = "";
        public string RefNo { get; set; } = "";
        public string? UrunAdi { get; set; }
        public decimal? Eski { get; set; }
        public decimal? Yeni { get; set; }
        public string Tur { get; set; } = "";
        public string Kaynak { get; set; } = "";
        public string? Kullanici { get; set; }
        public decimal? Yuzde => Eski is > 0 && Yeni.HasValue ? Math.Round((Yeni.Value - Eski.Value) / Eski.Value * 100, 1) : null;
    }

    public class KotaRaporHesapAy
    {
        public int Yil { get; set; }
        public int Ay { get; set; }
        public string DonemAd { get; set; } = "";
        public int KotaSayisi { get; set; }
        public decimal ToplamUsd { get; set; }
        public decimal ToplamTl { get; set; }
        public decimal? OncekiFarkUsd { get; set; }
        public decimal? OncekiYuzde { get; set; }
    }

    public class KotaRaporHesapSecim
    {
        public int Id { get; set; }
        public string Ad { get; set; } = "";
    }

    public class KotaRaporHesapKarsilastirma
    {
        public string AAd { get; set; } = "";
        public string BAd { get; set; } = "";
        public decimal AToplam { get; set; }
        public decimal BToplam { get; set; }
        public decimal Fark => BToplam - AToplam;
        /// <summary>Adet değişiminden gelen fark: Σ (adetB − adetA) × fiyatA</summary>
        public decimal AdetEtkisi { get; set; }
        /// <summary>Birim fiyat değişiminden gelen fark: Σ (fiyatB − fiyatA) × adetB</summary>
        public decimal FiyatEtkisi { get; set; }
        public List<KotaRaporHesapSatir> Satirlar { get; set; } = new();
    }

    public class KotaRaporHesapSatir
    {
        public string? RefNo { get; set; }
        public string? UrunAdi { get; set; }
        public decimal AdetA { get; set; }
        public decimal AdetB { get; set; }
        public decimal? FiyatA { get; set; }
        public decimal? FiyatB { get; set; }
        public decimal TutarA { get; set; }
        public decimal TutarB { get; set; }
        public decimal Fark => TutarB - TutarA;
        public decimal AdetEtkisi { get; set; }
        public decimal FiyatEtkisi { get; set; }
    }
}
