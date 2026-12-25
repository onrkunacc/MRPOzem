using System;
using System.Collections.Generic;
using System.Linq;

namespace CRMOzem.Core.ViewModels
{
    // ═══════════════════════════════════════════════════════════════
    //  Test grupları: istatistik testi (TSH) ← ürünler / referanslar
    //  (07P4830 Alinity büyük, 07P4820 Alinity küçük, 07K6235 Architect büyük…)
    // ═══════════════════════════════════════════════════════════════

    public class TgUrunVm
    {
        public int TestID { get; set; }
        public string TestName { get; set; } = "";
        public string? Referans { get; set; }
        public string? Platform { get; set; }
        public string? Kategori { get; set; }
        public int? KutuBasinaAdet { get; set; }
        /// <summary>Bu ürüne doğrudan girilmiş istatistik satırı (gruba alınınca ana teste taşınır).</summary>
        public int IstatistikSatir { get; set; }
    }

    public class TgGrupVm
    {
        public int AnaTestID { get; set; }
        public string Ad { get; set; } = "";
        public string? SgkSutKodu { get; set; }
        public decimal? SutPuani { get; set; }
        public List<TgUrunVm> Urunler { get; set; } = new();
        public int HastaneSayisi { get; set; }
        public DateTime? SonIstatistikAyi { get; set; }
        /// <summary>Grubun (ana testin) kendi istatistik satırı; grup silinirken taşınır ya da silinir.</summary>
        public int IstatistikSatir { get; set; }
    }

    public class TgOneriVm
    {
        public string Ad { get; set; } = "";
        /// <summary>Aynı adlı mevcut grup varsa ürünler ona eklenir.</summary>
        public int? AnaTestID { get; set; }
        public string? MevcutGrupAdi { get; set; }
        public List<TgUrunVm> Urunler { get; set; } = new();
    }

    public class TgSayfaVm
    {
        public List<TgGrupVm> Gruplar { get; set; } = new();
        public List<TgOneriVm> Oneriler { get; set; } = new();
        /// <summary>Hiçbir gruba bağlı olmayan, öneri de çıkmayan reaktifler.</summary>
        public List<TgUrunVm> Tekil { get; set; } = new();
        /// <summary>
        /// Gruplanmamış reaktiflerden adı bir grubun adını içerenler ("TSH Reagent Kit" → TSH).
        /// Kesin değil; kullanıcıya "bu gruba dahil edilsin mi?" diye sorulur. Ürünler Tekil'de de durur.
        /// </summary>
        public List<TgOneriVm> Benzerler { get; set; } = new();
        public string? Ara { get; set; }
    }

    /// <summary>Önizleme/birleştirme isteği.</summary>
    public class TgIstekVm
    {
        public string? Ad { get; set; }
        public int? AnaTestID { get; set; }
        public List<int> UrunIdler { get; set; } = new();
    }

    public class TgCakismaVm
    {
        public string HastaneAdi { get; set; } = "";
        public DateTime Ay { get; set; }
        /// <summary>"TSH (2 x 600T): 1.200" gibi parçalar.</summary>
        public List<string> Parcalar { get; set; } = new();
        public int Toplam { get; set; }
    }

    public class TgOnizlemeVm
    {
        public TgIstekVm Istek { get; set; } = new();
        public string Ad { get; set; } = "";
        public bool YeniGrup { get; set; }
        public List<TgUrunVm> Urunler { get; set; } = new();

        public int TasinacakIstatistik { get; set; }
        public int HastaneSayisi { get; set; }
        public int TasinacakSablon { get; set; }
        public int TasinacakHacim { get; set; }
        public List<TgCakismaVm> Cakismalar { get; set; } = new();
        public List<string> SgkSutKodlari { get; set; } = new();

        public List<string> Hatalar { get; set; } = new();
        public List<string> Uyarilar { get; set; } = new();
    }

    // ── Toplu gruba alma ─────────────────────────────────────────

    /// <summary>Toplu formdaki bir öneri satırı (işaretli değilse atlanır).</summary>
    public class TgTopluSatirVm : TgIstekVm
    {
        public bool Secili { get; set; }
    }

    public class TgTopluIstekVm
    {
        public List<TgTopluSatirVm> Gruplar { get; set; } = new();
    }

    public class TgTopluOnizlemeVm
    {
        public List<TgOnizlemeVm> Gruplar { get; set; } = new();
        public int Gecerli => Gruplar.Count(g => g.Hatalar.Count == 0);
        public int Hatali => Gruplar.Count(g => g.Hatalar.Count > 0);
        public int UrunSayisi => Gruplar.Where(g => g.Hatalar.Count == 0).Sum(g => g.Urunler.Count);
        public int TasinacakIstatistik => Gruplar.Where(g => g.Hatalar.Count == 0).Sum(g => g.TasinacakIstatistik);
        public int ToplanacakHastaneAy => Gruplar.Where(g => g.Hatalar.Count == 0).Sum(g => g.Cakismalar.Count);
    }

    public class TgTopluSonucVm
    {
        public List<TgSonucVm> Sonuclar { get; set; } = new();
        public int Tamam => Sonuclar.Count(s => s.Basarili);
    }

    public class TgSonucVm
    {
        public bool Basarili => Hatalar.Count == 0;
        public int? AnaTestID { get; set; }
        public string Mesaj { get; set; } = "";
        public int UrunSayisi { get; set; }
        public int TasinanIstatistik { get; set; }
        public List<string> Hatalar { get; set; } = new();
    }
}
