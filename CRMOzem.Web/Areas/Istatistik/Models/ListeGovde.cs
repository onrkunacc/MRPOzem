namespace CRMOzem.Web.Areas.Istatistik.Models
{
    /// <summary>Gönderim ve İstatistik listelerinin ortak gövdesi (_ListeGovde partial'ı).</summary>
    public class ListeGovde
    {
        /// <summary>Ay süzgecindeki en eski ay (verideki ilk ay).</summary>
        public DateTime Ilk { get; init; }
        /// <summary>Ay süzgecindeki en yeni ay (verideki son ay).</summary>
        public DateTime Son { get; init; }
        /// <summary>Miktar kolonunun başlığı: "Gönderilen" / "Kullanılan".</summary>
        public string MiktarBaslik { get; init; } = "Adet";
        /// <summary>İlk özet kartının başlığı.</summary>
        public string ToplamEtiket { get; init; } = "Toplam";
    }
}
