using ClosedXML.Excel;
using CRMOzem.Core.ViewModels;
using System.Globalization;

namespace CRMOzem.Business.Helpers
{
    
    public static class KotaExcelOkuyucu
    {
        public enum Tur { Proforma, Stok }

        private const int MaksUyari = 40;

        private static readonly string[] RefTam = { "ref", "refno", "refnr", "refnumarasi", "referans", "referansno", "referansnumarasi",
            "katalog", "katalogno", "katalognumarasi", "listno", "listnumber", "list", "urunkodu", "malzemekodu", "stokkodu",
            "kod", "kodu", "code", "partno", "partnumber", "material", "materialno", "articleno", "sku" };
        private static readonly string[] AdTam = { "urunadi", "urun", "urunismi", "urunaciklamasi", "aciklama", "tanim", "malzemeadi",
            "malzeme", "malzemeaciklamasi", "stokadi", "stokismi", "description", "productname", "product", "itemdescription",
            "item", "adi", "ad", "isim", "urunadiaciklama" };
        private static readonly string[] FiyatTam = { "birimfiyat", "birimfiyatusd", "birimfiyati", "fiyat", "price", "unitprice",
            "usd", "netfiyat", "netprice", "listfiyat", "listprice", "birimfiyatdolar", "dolar" };
        private static readonly string[] AdetTam = { "adet", "miktar", "miktari", "qty", "quantity", "stok", "stokmiktari",
            "stokadedi", "adedi", "kalan", "kalanadet", "toplamadet", "sayi", "sayim" };

        public static KotaExcelOkuma Oku(Stream dosya, string dosyaAdi, Tur tur)
        {
            var sonuc = new KotaExcelOkuma { DosyaAdi = dosyaAdi };
            var degerAd = tur == Tur.Proforma ? "Birim fiyat" : "Adet";
            try
            {
                if (dosya.CanSeek) dosya.Seek(0, SeekOrigin.Begin);
                using var wb = new XLWorkbook(dosya);

                // Veri olan ilk sayfa
                var ws = wb.Worksheets.FirstOrDefault(w => w.LastRowUsed() != null);
                if (ws == null) { sonuc.Hata = "Dosyada dolu bir sayfa bulunamadı."; return sonuc; }

                var sonSatir = ws.LastRowUsed()!.RowNumber();
                var sonKolon = ws.LastColumnUsed()?.ColumnNumber() ?? 0;
                if (sonKolon < 2) { sonuc.Hata = "En az iki kolon olmalı (Ref numarası ve " + degerAd.ToLowerInvariant() + ")."; return sonuc; }

                // ── Kolonları bul ──
                int baslik = 0, refK = 0, adK = 0, degK = 0;
                for (var r = 1; r <= Math.Min(15, sonSatir) && baslik == 0; r++)
                {
                    int rk = 0, ak = 0, dk = 0;
                    for (var c = 1; c <= sonKolon; c++)
                    {
                        var b = ReferansKodu.AdNormalize(ws.Cell(r, c).GetString());
                        if (b.Length == 0) continue;
                        if (rk == 0 && RefMi(b)) { rk = c; continue; }
                        if (dk == 0 && (tur == Tur.Proforma ? FiyatMi(b) : AdetMi(b))) { dk = c; continue; }
                        if (ak == 0 && AdMi(b)) { ak = c; }
                    }
                    if (rk > 0 && dk > 0) { baslik = r; refK = rk; adK = ak; degK = dk; }
                }

                if (baslik == 0)
                {
                    // Başlık bulunamadı: A = Ref, B = Ürün adı, C = değer. İlk satır sayı içeriyorsa veri kabul edilir.
                    refK = 1; adK = sonKolon >= 3 ? 2 : 0; degK = sonKolon >= 3 ? 3 : 2;
                    baslik = SayiOku(ws.Cell(1, degK)).HasValue ? 0 : 1;
                    sonuc.Uyarilar.Add($"Başlık satırı tanınmadı; kolonlar sırasıyla Ref numarası / Ürün adı / {degerAd} kabul edildi.");
                }

                sonuc.KolonOzeti = (baslik > 0 ? $"Başlık satırı {baslik} · " : "Başlıksız · ")
                    + $"Ref = {Harf(refK)}" + (adK > 0 ? $", Ürün adı = {Harf(adK)}" : "") + $", {degerAd} = {Harf(degK)}";

                // ── Satırlar ──
                var gorulen = new Dictionary<string, int>();
                for (var r = baslik + 1; r <= sonSatir; r++)
                {
                    var refHam = ws.Cell(r, refK).GetString()?.Trim();
                    var ad = adK > 0 ? ws.Cell(r, adK).GetString()?.Trim() : null;
                    var hucre = ws.Cell(r, degK);
                    if (string.IsNullOrWhiteSpace(refHam) && string.IsNullOrWhiteSpace(ad) && hucre.IsEmpty()) continue;

                    var deger = SayiOku(hucre);
                    var anahtar = ReferansKodu.Normalize(refHam);

                    // Toplam / ara toplam satırlarını atla
                    var adN = ReferansKodu.AdNormalize(ad);
                    var refN = ReferansKodu.AdNormalize(refHam);
                    if ((refN.StartsWith("toplam") || refN.StartsWith("total") || adN.StartsWith("toplam") || adN.StartsWith("geneltoplam") || adN.StartsWith("total"))
                        && anahtar.Length < 4) continue;

                    if (anahtar.Length == 0 && tur == Tur.Proforma)
                    {
                        Uyar(sonuc, $"Satır {r}: Ref numarası boş, atlandı{(string.IsNullOrEmpty(ad) ? "" : $" ({ad})")}.");
                        continue;
                    }
                    if (anahtar.Length == 0 && string.IsNullOrWhiteSpace(ad))
                    {
                        Uyar(sonuc, $"Satır {r}: Ref numarası ve ürün adı boş, atlandı.");
                        continue;
                    }
                    if (!deger.HasValue)
                    {
                        if (!hucre.IsEmpty())
                            Uyar(sonuc, $"Satır {r} ({refHam}): {degerAd.ToLowerInvariant()} sayı değil (\"{hucre.GetString()}\"), atlandı.");
                        else if (tur == Tur.Proforma)
                            Uyar(sonuc, $"Satır {r} ({refHam}): birim fiyat boş, atlandı.");
                        continue;
                    }
                    if (deger.Value < 0)
                    {
                        Uyar(sonuc, $"Satır {r} ({refHam}): eksi değer ({deger.Value}), atlandı.");
                        continue;
                    }
                    if (tur == Tur.Stok && deger.Value == 0) continue;

                    var satir = new KotaExcelSatir
                    {
                        SatirNo = r,
                        RefNo = Kirp(refHam, 60),
                        RefAnahtar = anahtar.Length > 60 ? anahtar[..60] : anahtar,
                        UrunAdi = Kirp(ad, 300),
                        Deger = Math.Round(deger.Value, tur == Tur.Proforma ? 4 : 2)
                    };

                    var k = anahtar.Length > 0 ? anahtar : "AD:" + adN;
                    if (gorulen.TryGetValue(k, out var idx))
                    {
                        var onceki = sonuc.Satirlar[idx];
                        if (tur == Tur.Stok)
                        {
                            onceki.Deger += satir.Deger;   // aynı ref birden çok satırda (farklı lot) → adetler toplanır
                        }
                        else
                        {
                            if (onceki.Deger != satir.Deger)
                                Uyar(sonuc, $"Ref {refHam} iki kez var ({onceki.Deger} / {satir.Deger}); son satırdaki fiyat alındı (satır {r}).");
                            sonuc.Satirlar[idx] = satir;
                        }
                        continue;
                    }
                    gorulen[k] = sonuc.Satirlar.Count;
                    sonuc.Satirlar.Add(satir);
                }

                if (sonuc.Satirlar.Count == 0)
                    sonuc.Hata = $"Dosyada okunabilir satır bulunamadı. Beklenen kolonlar: Ref numarası, Ürün adı, {degerAd}. ({sonuc.KolonOzeti})";
                return sonuc;
            }
            catch (Exception ex)
            {
                var e = ex; while (e.InnerException != null) e = e.InnerException;
                sonuc.Hata = "Dosya okunamadı: " + e.Message + " (yalnızca .xlsx desteklenir; .xls dosyasını Excel'de \"Farklı Kaydet → .xlsx\" ile çevirin).";
                return sonuc;
            }
        }

        // ── Başlık tanıma ──
        private static bool RefMi(string b) =>
            RefTam.Contains(b) || b.StartsWith("ref") || b.Contains("referans") || b.Contains("katalog") || b.StartsWith("listno")
            || b.EndsWith("kodu") && !b.Contains("hastane") || b.Contains("partno") || b.Contains("listnumber");
        private static bool AdMi(string b) =>
            AdTam.Contains(b) || b.Contains("urunadi") || b.Contains("aciklama") || b.Contains("description") || b.Contains("tanim") || b.StartsWith("urun");
        private static bool FiyatMi(string b) =>
            FiyatTam.Contains(b) || b.Contains("birimfiyat") || b.Contains("unitprice") || (b.Contains("fiyat") && !b.Contains("toplam")) || (b.Contains("price") && !b.Contains("total"));
        private static bool AdetMi(string b) =>
            AdetTam.Contains(b) || b.Contains("adet") || b.Contains("miktar") || b.StartsWith("qty") || b.Contains("quantity");

        /// <summary>Hücreden sayı: sayı hücresi doğrudan; metinse "1.234,56" / "1,234.56" / "$12.5" biçimleri.</summary>
        public static decimal? SayiOku(IXLCell hucre)
        {
            if (hucre == null || hucre.IsEmpty()) return null;
            if (hucre.DataType == XLDataType.Number && hucre.TryGetValue<double>(out var d)) return (decimal)d;
            return SayiCoz(hucre.GetString());
        }

        public static decimal? SayiCoz(string? ham)
        {
            if (string.IsNullOrWhiteSpace(ham)) return null;
            var neg = ham.Contains('-');
            var t = new string(ham.Where(c => char.IsDigit(c) || c == '.' || c == ',').ToArray());
            if (t.Length == 0) return null;
            var n = t.LastIndexOf('.'); var v = t.LastIndexOf(',');
            string s;
            if (n >= 0 && v >= 0) s = v > n ? t.Replace(".", "").Replace(',', '.') : t.Replace(",", "");
            else if (v >= 0) s = t.Count(c => c == ',') > 1 ? t.Replace(",", "") : t.Replace(',', '.');
            else if (n >= 0) s = t.Count(c => c == '.') > 1 || (t.Length - n - 1 == 3 && t.Length > 4 && !t.StartsWith("0.")) ? t.Replace(".", "") : t;
            else s = t;
            if (!decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out var r)) return null;
            return neg ? -r : r;
        }

        private static string Harf(int c) => c <= 0 ? "-" : XLHelper.GetColumnLetterFromNumber(c);
        private static string? Kirp(string? s, int max) => string.IsNullOrWhiteSpace(s) ? null : (s.Length <= max ? s : s[..max]);
        private static void Uyar(KotaExcelOkuma s, string m)
        {
            if (s.Uyarilar.Count < MaksUyari) s.Uyarilar.Add(m);
            else if (s.Uyarilar.Count == MaksUyari) s.Uyarilar.Add("… başka uyarılar da var, listelenmedi.");
        }
    }
}
