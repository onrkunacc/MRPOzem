using System.Globalization;

namespace CRMOzem.Web.Areas.Istatistik.Models
{
    /// <summary>
    /// _AySecici partial'ının modeli — gün yerine doğrudan ay seçtiren açılır liste
    /// (‹ önceki ay · [Kasım 2026 ▾] · sonraki ay ›). Değer "yyyy-MM" olarak gönderilir;
    /// DateTime alanlarına ayın 1'i olarak bağlanır.
    /// </summary>
    public class AySecici
    {
        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

        /// <summary>Form alanı adı. Boş bırakılırsa name verilmez (yalnızca betikle okunur).</summary>
        public string? Ad { get; init; }
        public string? Id { get; init; }
        /// <summary>Seçili ay, "yyyy-MM".</summary>
        public string? Secili { get; init; }
        /// <summary>Listedeki en eski ay.</summary>
        public DateTime Ilk { get; init; } = new DateTime(DateTime.Today.Year - 2, 1, 1);
        /// <summary>Listedeki en yeni ay.</summary>
        public DateTime Son { get; init; } = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        /// <summary>Boş seçenek etiketi ("Tüm aylar" gibi). null ise boş seçenek olmaz.</summary>
        public string? BosEtiket { get; init; }
        /// <summary>Seçim değişince formu gönder.</summary>
        public bool OtomatikGonder { get; init; }
        public string Etiket { get; init; } = "Ay";
        public bool Pasif { get; init; }

        public static string Anahtar(DateTime d) => d.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        public static string Yazi(DateTime d) => Tr.TextInfo.ToTitleCase(d.ToString("MMMM yyyy", Tr));

        /// <summary>Yeniden eskiye aylar.</summary>
        public IEnumerable<DateTime> Aylar()
        {
            var ilk = new DateTime(Ilk.Year, Ilk.Month, 1);
            var son = new DateTime(Son.Year, Son.Month, 1);
            if (son < ilk) (ilk, son) = (son, ilk);
            for (var d = son; d >= ilk; d = d.AddMonths(-1)) yield return d;
        }
    }
}
