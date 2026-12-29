using CRMOzem.Core.ViewModels;
using System.Globalization;

namespace CRMOzem.Web.Areas.CihazTakip.Models
{
    /// <summary>Cihaz Takip ekranlarında sayı, tutar ve tarih biçimi.</summary>
    public static class CtBicim
    {
        public static readonly CultureInfo TR = CultureInfo.GetCultureInfo("tr-TR");

        public static string Tutar(decimal d, string? pb = null) =>
            d.ToString("N2", TR) + (string.IsNullOrEmpty(pb) ? "" : " " + pb);

        public static string Tutarlar(CtTutarlar t, string bos = "—") =>
            t.Count == 0 || t.Values.All(v => v == 0)
                ? bos
                : string.Join(" + ", t.Where(x => x.Value != 0).OrderBy(x => x.Key).Select(x => Tutar(x.Value, x.Key)));

        public static string Tarih(DateTime? d, string bos = "—") => d.HasValue ? d.Value.ToString("dd.MM.yyyy", TR) : bos;

        public static string Ay(DateTime d) => TR.TextInfo.ToTitleCase(d.ToString("MMM yyyy", TR));
        public static string AyKisa(DateTime d) => TR.TextInfo.ToTitleCase(d.ToString("MMM yy", TR));
        public static string AyAnahtar(DateTime d) => d.ToString("yyyy-MM", CultureInfo.InvariantCulture);

        /// <summary>"DENİZLİ DEVLET HASTANESİ ÖZEM TIBBİ CİHAZL.GIDA TUR.SAN" → "DENİZLİ DEVLET HASTANESİ"</summary>
        public static string? MusteriAd(string? ad)
        {
            var i = ad?.IndexOf(" ÖZEM ", StringComparison.Ordinal) ?? -1;
            return i > 0 ? ad![..i].Trim() : ad;
        }

        /// <summary>input[type=date] değeri.</summary>
        public static string Girdi(DateTime? d) => d.HasValue ? d.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "";

        public static string Donem(DateTime? bas, DateTime? bit)
        {
            if (!bas.HasValue && !bit.HasValue) return "Tarih girilmemiş";
            return $"{Tarih(bas, "?")} – {(bit.HasValue ? Tarih(bit) : "süresiz")}";
        }
    }
}
