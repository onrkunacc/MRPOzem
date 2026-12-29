using CRMOzem.Core.Enums;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace CRMOzem.Business.Helpers
{
    /// <summary>
    /// Faturalama planı kuralları — Cihaz Takip'in tek hesap yeri.
    ///
    /// Bir kalem, başlangıç ayından itibaren her N ayda bir (N = sıklık) dönem tutarı kadar
    /// fatura bekler; bitiş ayından sonra beklemez. Tek seferlik kalem yalnız başlangıç ayında
    /// bekler. Faturanın hangi döneme ait olduğu ileride (Faz 2/3) fatura tarihinin ayıyla
    /// bulunacak; bu yüzden takvim ay bazındadır.
    /// </summary>
    public static class FaturaPlani
    {
        private static readonly CultureInfo TR = CultureInfo.GetCultureInfo("tr-TR");

        public static DateTime AyBasi(DateTime d) => new(d.Year, d.Month, 1);

        /// <summary>[aralikBas, aralikBit] ay aralığına düşen fatura dönemleri (ay başları).</summary>
        public static IEnumerable<DateTime> Donemler(DateTime baslangic, DateTime? bitis, FaturaSikligi siklik,
                                                     DateTime aralikBas, DateTime aralikBit)
        {
            var ilk = AyBasi(baslangic);
            var son = bitis.HasValue ? AyBasi(bitis.Value) : (DateTime?)null;
            var aBas = AyBasi(aralikBas);
            var aBit = AyBasi(aralikBit);

            if (siklik == FaturaSikligi.TekSefer)
            {
                if (ilk >= aBas && ilk <= aBit && (!son.HasValue || ilk <= son.Value)) yield return ilk;
                yield break;
            }

            var n = (int)siklik;
            if (n <= 0) yield break;

            // aralığın başından önceki dönemleri atla
            var m = ilk;
            if (m < aBas)
            {
                var fark = ((aBas.Year - m.Year) * 12 + aBas.Month - m.Month);
                m = m.AddMonths(fark / n * n);
                if (m < aBas) m = m.AddMonths(n);
            }

            for (; m <= aBit; m = m.AddMonths(n))
            {
                if (son.HasValue && m > son.Value) yield break;
                yield return m;
            }
        }

        /// <summary>
        /// Kalemin geçerli bitişi: kalem → sözleşme → dosya sırasıyla ilk dolu tarih.
        /// Kapanan dosyada kapanıştan sonra fatura beklenmez.
        /// </summary>
        public static DateTime? GecerliBitis(DateTime? kalemBit, DateTime? sozlesmeBit, DateTime? dosyaBit, bool dosyaKapandi, DateTime bugun)
        {
            var b = kalemBit ?? sozlesmeBit ?? dosyaBit;
            if (!dosyaKapandi) return b;
            var son = dosyaBit ?? bugun;
            return b.HasValue && b.Value < son ? b : son;
        }

        /// <summary>Aylık eşdeğer: dönem tutarı / sıklık. Tek seferlik kalem aylık beklentiye girmez.</summary>
        public static decimal AylikEsdeger(decimal donemTutari, FaturaSikligi siklik) =>
            siklik == FaturaSikligi.TekSefer ? 0m : Math.Round(donemTutari / (int)siklik, 2);

        /// <summary>Kalem bugün yürürlükte mi? (başlangıç ≤ bugün ≤ bitiş, ay bazında)</summary>
        public static bool Yururlukte(DateTime baslangic, DateTime? bitis, DateTime bugun)
        {
            var b = AyBasi(bugun);
            return AyBasi(baslangic) <= b && (!bitis.HasValue || AyBasi(bitis.Value) >= b);
        }

        /// <summary>
        /// "1.234,56" · "1234,56" · "1234.56" · "1,234.56" · "386" → sayı. Boşsa null, okunamazsa NaN yerine false.
        /// </summary>
        public static bool SayiOku(string? s, out decimal? deger)
        {
            deger = null;
            if (string.IsNullOrWhiteSpace(s)) return true;

            var t = s.Trim().Replace(" ", "").Replace(" ", "").Replace("$", "").Replace("USD", "", StringComparison.OrdinalIgnoreCase);
            if (t.Length == 0) return true;

            int virgul = t.LastIndexOf(','), nokta = t.LastIndexOf('.');
            string norm;
            if (virgul >= 0 && nokta >= 0)
            {
                // sonda hangisi varsa ondalık ayracı odur
                norm = virgul > nokta ? t.Replace(".", "").Replace(',', '.') : t.Replace(",", "");
            }
            else if (virgul >= 0)
            {
                norm = t.Replace(',', '.');
                if (t.Split(',').Length > 2) norm = t.Replace(",", "");
            }
            else if (nokta >= 0)
            {
                // "1.234.567" ya da "1.234" (binlik) — tek nokta ve ardından tam 3 rakam: binlik say
                var parca = t.Split('.');
                norm = parca.Length > 2 || (parca.Length == 2 && parca[1].Length == 3 && parca[0].Length <= 3 && parca[0] != "0")
                    ? t.Replace(".", "")
                    : t;
            }
            else norm = t;

            if (decimal.TryParse(norm, NumberStyles.Number, CultureInfo.InvariantCulture, out var d))
            {
                deger = d;
                return true;
            }
            return false;
        }

        /// <summary>Seri no anahtarı: büyük harf, yalnız harf ve rakam (baştaki sıfırlar korunur).</summary>
        public static string SeriAnahtar(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (var c in s.Trim())
                if (char.IsLetterOrDigit(c)) sb.Append(char.ToUpperInvariant(c));
            return sb.ToString();
        }

        /// <summary>Müşteri no (Ship-to) anahtarı: yalnız harf/rakam, baştaki sıfırlar atılmış.</summary>
        public static string MusteriNoAnahtar(string? s) => ReferansKodu.Normalize(s);

        public static string Tutar(decimal d, string paraBirimi) =>
            d.ToString("N2", TR) + " " + paraBirimi;
    }
}
