using System;
using System.Text;
using System.Text.RegularExpressions;

namespace CRMOzem.Business.Helpers
{
    /// <summary>
    /// SUT kodlarını karşılaştırmak için tek tip anahtar üretir:
    /// " l100680 " → "L100680", "906880.0" → "906880", "L 107 380" → "L107380".
    /// </summary>
    public static class SutKodu
    {
        private static readonly Regex OndalikSon = new(@"[.,]0+$", RegexOptions.Compiled);

        public static string Anahtar(string? kod)
        {
            if (string.IsNullOrWhiteSpace(kod)) return "";
            var s = OndalikSon.Replace(kod.Trim(), "");
            var sb = new StringBuilder(s.Length);
            foreach (var c in s)
                if (!char.IsWhiteSpace(c)) sb.Append(char.ToUpperInvariant(c));
            return sb.ToString();
        }

        /// <summary>Ekranda gösterilecek düzgün hali (boşluk ve ".0" atılmış, büyük harf).</summary>
        public static string Duzgun(string? kod) => Anahtar(kod);
    }
}
