using CRMOzem.Core.Enums;
using CRMOzem.Core.Models;

namespace CRMOzem.Core.ViewModels
{
    // ═══════════════════════════════════════════════════════════════
    //  Excel okuma sonuçları
    // ═══════════════════════════════════════════════════════════════

    public class KotaExcelSatir
    {
        public int SatirNo { get; set; }
        public string? RefNo { get; set; }
        public string RefAnahtar { get; set; } = "";
        public string? UrunAdi { get; set; }
        /// <summary>Proformada birim fiyat (USD), stokta adet.</summary>
        public decimal Deger { get; set; }
    }

    public class KotaExcelOkuma
    {
        public string DosyaAdi { get; set; } = "";
        public List<KotaExcelSatir> Satirlar { get; set; } = new();
        public List<string> Uyarilar { get; set; } = new();
        public string? Hata { get; set; }
        /// <summary>"Başlık satırı 1 · Ref = A, Ürün adı = B, Birim fiyat = C"</summary>
        public string KolonOzeti { get; set; } = "";
        public bool Basarili => Hata == null && Satirlar.Count > 0;
    }

    // ═══════════════════════════════════════════════════════════════
    //  Gider hesaplama — ana ekran
    // ═══════════════════════════════════════════════════════════════

    public class KotaGiderKotaVm
    {
        public int KotaID { get; set; }
        public string? KotaKodu { get; set; }
        public string IsAdi { get; set; } = "";
        public string? Bolge { get; set; }
        public KotaDurum Durum { get; set; }
        public int ProformaKalemSayisi { get; set; }
        public int HesapSayisi { get; set; }
        public string Gorunen => string.IsNullOrWhiteSpace(KotaKodu) ? IsAdi : $"{KotaKodu} — {IsAdi}";
    }

    public class KotaGiderHesapOzetVm
    {
        public int KotaGiderHesapID { get; set; }
        public int Yil { get; set; }
        public int Ay { get; set; }
        public string DonemAd { get; set; } = "";
        public decimal ToplamUsd { get; set; }
        public decimal ToplamTl { get; set; }
        public decimal Kur { get; set; }
        public int KalemSayisi { get; set; }
        public int EslesmeyenSayisi { get; set; }
        public int ElleSayisi { get; set; }
        public string? StokDosyaAdi { get; set; }
        public DateTime OlusturmaTarihi { get; set; }
        public string? OlusturanAd { get; set; }
        /// <summary>Bir önceki hesaba göre USD farkı (aynı kota).</summary>
        public decimal? OncekiFarkUsd { get; set; }
    }

    public class KotaGiderIndexVm
    {
        public List<KotaGiderKotaVm> Kotalar { get; set; } = new();
        public KotaGiderKotaVm? Secili { get; set; }
        public DateTime? ProformaSonGuncelleme { get; set; }
        public decimal ProformaOrtalamaFiyat { get; set; }
        public List<KotaGiderHesapOzetVm> Hesaplar { get; set; } = new();
        public decimal? GuncelKur { get; set; }
        public DateTime? GuncelKurTarihi { get; set; }
    }

    // ═══════════════════════════════════════════════════════════════
    //  Proforma fiyat listesi
    // ═══════════════════════════════════════════════════════════════

    public class KotaProformaVm
    {
        public KotaGiderKotaVm Kota { get; set; } = new();
        public List<KotaProformaKalem> Kalemler { get; set; } = new();
        public List<KotaFiyatDegisim> SonDegisimler { get; set; } = new();
    }

    public static class ProformaKarsilastirmaDurum
    {
        public const string Yeni = "Yeni";
        public const string Degisti = "Degisti";
        public const string Ayni = "Ayni";
        public const string Cikacak = "Cikacak";
    }

    public class ProformaKarsilastirmaSatir
    {
        public string RefNo { get; set; } = "";
        public string? UrunAdi { get; set; }
        public decimal? EskiFiyat { get; set; }
        public decimal? YeniFiyat { get; set; }
        public string Durum { get; set; } = ProformaKarsilastirmaDurum.Ayni;
        public decimal? DegisimYuzde =>
            EskiFiyat is > 0 && YeniFiyat.HasValue ? Math.Round((YeniFiyat.Value - EskiFiyat.Value) / EskiFiyat.Value * 100, 1) : null;
    }

    public class ProformaOnizlemeVm
    {
        public KotaGiderKotaVm Kota { get; set; } = new();
        public string DosyaAdi { get; set; } = "";
        public string KolonOzeti { get; set; } = "";
        public List<string> Uyarilar { get; set; } = new();
        public List<ProformaKarsilastirmaSatir> Satirlar { get; set; } = new();
        /// <summary>Okunan satırların JSON hali — onayda geri gönderilir (dosya saklanmaz).</summary>
        public string VeriJson { get; set; } = "[]";
        public int YeniSayisi => Satirlar.Count(s => s.Durum == ProformaKarsilastirmaDurum.Yeni);
        public int DegisenSayisi => Satirlar.Count(s => s.Durum == ProformaKarsilastirmaDurum.Degisti);
        public int AyniSayisi => Satirlar.Count(s => s.Durum == ProformaKarsilastirmaDurum.Ayni);
        public int CikacakSayisi => Satirlar.Count(s => s.Durum == ProformaKarsilastirmaDurum.Cikacak);
        public bool IlkYukleme { get; set; }
    }

    public class ProformaKaydetSonuc
    {
        public int Eklenen { get; set; }
        public int Guncellenen { get; set; }
        public int Silinen { get; set; }
        public int Ayni { get; set; }
    }

    // ═══════════════════════════════════════════════════════════════
    //  Hesap detayı
    // ═══════════════════════════════════════════════════════════════

    public class KotaGiderHesapVm
    {
        public KotaGiderHesap Hesap { get; set; } = new();
        public KotaGiderKotaVm Kota { get; set; } = new();
        public string DonemAd { get; set; } = "";
        public decimal ToplamAdet => Hesap.Kalemler.Sum(k => k.Adet);
        public int EslesenSayisi => Hesap.Kalemler.Count(k => k.Eslesme == KotaEslesme.Ref);
        public int AdlaEslesenSayisi => Hesap.Kalemler.Count(k => k.Eslesme == KotaEslesme.Ad);
        public int FiyatsizSayisi => Hesap.Kalemler.Count(k => !k.BirimFiyatUsd.HasValue);
        /// <summary>Aynı kotanın bir önceki hesabı (karşılaştırma için).</summary>
        public KotaGiderHesapOzetVm? Onceki { get; set; }
    }

    public class KotaGiderKalemFiyat
    {
        public int Id { get; set; }
        /// <summary>null = fiyat yok (tutar 0 sayılır).</summary>
        public decimal? Fiyat { get; set; }
    }
}
