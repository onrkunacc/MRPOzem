using ClosedXML.Excel;
using CRMOzem.Business.Helpers;
using CRMOzem.Core.Enums;
using CRMOzem.Core.ViewModels;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace CRMOzem.Business.Services
{
    /// <summary>
    /// Cihaz Takip Excel işleri: cihaz seri listesi ve sözleşme kalemleri için şablon + okuma,
    /// faturalama planının dışa aktarımı. Okuma yalnızca hücreleri metne çevirir; doğrulama ve
    /// kurum/cihaz çözümü serviste yapılır.
    /// </summary>
    public static class CihazTakipExcel
    {
        private static readonly CultureInfo TR = CultureInfo.GetCultureInfo("tr-TR");
        private static readonly XLColor BaslikZemin = XLColor.FromHtml("#0B7A80");
        private static readonly XLColor ZorunluZemin = XLColor.FromHtml("#075F64");
        private static readonly XLColor Acik = XLColor.FromHtml("#EAF4F4");
        private static readonly XLColor Cizgi = XLColor.FromHtml("#D5DEE5");

        // ── Okuma sonuçları ────────────────────────────────────

        public sealed class CihazSatir
        {
            public int Satir { get; init; }
            public string Seri { get; init; } = "";
            public string Model { get; init; } = "";
            public string Malzeme { get; init; } = "";
            public string Tur { get; init; } = "";
            public string Hastane { get; init; } = "";
            public string MusteriNo { get; init; } = "";
            public string Mulkiyet { get; init; } = "";
            public DateTime? Baslangic { get; init; }
            public bool BaslangicHatali { get; init; }
            public string Konum { get; init; } = "";
            public string Aciklama { get; init; } = "";
        }

        public sealed class KalemSatir
        {
            public int Satir { get; init; }
            public string Bedel { get; init; } = "";
            public string Malzeme { get; init; } = "";
            public string Tanim { get; init; } = "";
            public string Hastane { get; init; } = "";
            public string MusteriNo { get; init; } = "";
            public string Seri { get; init; } = "";
            public string Miktar { get; init; } = "";
            public string Tutar { get; init; } = "";
            public string Siklik { get; init; } = "";
            public DateTime? Baslangic { get; init; }
            public DateTime? Bitis { get; init; }
            public bool TarihHatali { get; init; }
            public string Aciklama { get; init; } = "";
        }

        public sealed class Okuma<T>
        {
            public List<T> Satirlar { get; } = new();
            public string? Hata { get; set; }
            public string? SayfaAdi { get; set; }
        }

        // ── Sütun eş anlamlıları (ReferansKodu.AdNormalize biçiminde) ──

        private static readonly string[] SeriAd = { "serino", "seri", "serinumarasi", "serialno", "serial", "serialnumber", "sn", "cihazserino" };
        private static readonly string[] ModelAd = { "model", "cihazmodeli", "cihaz", "instrument", "modeltanimi", "cihazadi" };
        private static readonly string[] MalzemeAd = { "malzemekodu", "malzeme", "materialno", "material", "materialnumber", "listno", "listnumber", "urunkodu" };
        private static readonly string[] TurAd = { "tur", "cihazturu", "tip", "cihaztipi" };
        private static readonly string[] HastaneAd = { "hastane", "kurum", "hastaneadi", "kurumadi" };
        private static readonly string[] MusteriAd = { "shipto", "shiptono", "musterino", "musterinumarasi", "shiptonumber", "shiptocustomer", "shiptomusterino" };
        private static readonly string[] MulkiyetAd = { "mulkiyet", "statu", "rentsold", "status", "sahiplik", "durum" };
        private static readonly string[] BaslangicAd = { "baslangic", "baslangictarihi", "kurulumtarihi", "kurulum", "installdate", "startdate", "yerlesimbaslangic" };
        private static readonly string[] BitisAd = { "bitis", "bitistarihi", "enddate" };
        private static readonly string[] KonumAd = { "konum", "yer", "birim", "lab", "laboratuvar" };
        private static readonly string[] AciklamaAd = { "aciklama", "not", "notlar", "aciklamalar" };
        private static readonly string[] BedelAd = { "bedelturu", "bedel", "faturaturu" };
        private static readonly string[] TanimAd = { "tanim", "kalem", "kalemtanimi", "urun", "urunadi", "description", "hizmet", "kalemadi" };
        private static readonly string[] MiktarAd = { "miktar", "adet", "qty", "quantity" };
        private static readonly string[] TutarAd = { "donemtutari", "donemtutariusd", "birimtutar", "birimtutarusd", "tutar", "tutarusd", "fiyat", "birimfiyat", "price", "amount" };
        private static readonly string[] SiklikAd = { "siklik", "faturasikligi", "periyot", "faturaperiyodu" };

        private static string Ad(string s) => ReferansKodu.AdNormalize(s);

        private static Dictionary<string, int> Basliklar(IXLRow row)
        {
            var d = new Dictionary<string, int>();
            foreach (var c in row.CellsUsed())
            {
                var a = Ad(c.GetString());
                if (a.Length > 0 && !d.ContainsKey(a)) d[a] = c.Address.ColumnNumber;
            }
            return d;
        }

        private static int Bul(Dictionary<string, int> b, string[] adlar)
        {
            foreach (var a in adlar) if (b.TryGetValue(a, out var c)) return c;
            return 0;
        }

        private static string Metin(IXLRow row, int col)
        {
            if (col <= 0) return "";
            var c = row.Cell(col);
            if (c.IsEmpty()) return "";
            var v = c.Value;
            if (v.IsNumber) return v.GetNumber().ToString(CultureInfo.InvariantCulture);
            if (v.IsDateTime) return v.GetDateTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            return c.GetString().Trim();
        }

        private static readonly string[] TarihBicim = { "dd.MM.yyyy", "d.M.yyyy", "dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd", "dd-MM-yyyy", "MM.yyyy", "M.yyyy", "yyyy-MM" };

        private static DateTime? Tarih(IXLRow row, int col, out bool hatali)
        {
            hatali = false;
            if (col <= 0) return null;
            var c = row.Cell(col);
            if (c.IsEmpty()) return null;
            var v = c.Value;
            if (v.IsDateTime) return v.GetDateTime().Date;
            if (v.IsNumber)
            {
                var n = v.GetNumber();
                if (n > 20000 && n < 80000) return DateTime.FromOADate(n).Date;
                hatali = true; return null;
            }
            var s = c.GetString().Trim();
            if (s.Length == 0) return null;
            if (DateTime.TryParseExact(s, TarihBicim, TR, DateTimeStyles.None, out var d)) return d.Date;
            if (DateTime.TryParse(s, TR, DateTimeStyles.None, out d)) return d.Date;
            hatali = true;
            return null;
        }

        private static (IXLWorksheet ws, int satir, Dictionary<string, int> b)? TabloBul(XLWorkbook wb, params string[][] zorunlu)
        {
            foreach (var w in wb.Worksheets)
            {
                var son = Math.Min(15, w.LastRowUsed()?.RowNumber() ?? 0);
                for (int r = 1; r <= son; r++)
                {
                    var b = Basliklar(w.Row(r));
                    if (zorunlu.All(z => Bul(b, z) > 0)) return (w, r, b);
                }
            }
            return null;
        }

        // ── Cihaz listesi ──────────────────────────────────────

        public static Okuma<CihazSatir> CihazOku(Stream dosya)
        {
            var o = new Okuma<CihazSatir>();
            try
            {
                using var wb = new XLWorkbook(dosya);
                var t = TabloBul(wb, SeriAd, ModelAd);
                if (t == null)
                {
                    o.Hata = "Dosyada \"Seri No\" ve \"Model\" başlıklı bir tablo bulunamadı. Şablonu indirip onun sütunlarını kullanın.";
                    return o;
                }
                var (ws, bas, b) = t.Value;
                o.SayfaAdi = ws.Name;
                int cSeri = Bul(b, SeriAd), cModel = Bul(b, ModelAd), cMal = Bul(b, MalzemeAd), cTur = Bul(b, TurAd),
                    cHas = Bul(b, HastaneAd), cMus = Bul(b, MusteriAd), cMulk = Bul(b, MulkiyetAd), cBas = Bul(b, BaslangicAd),
                    cKon = Bul(b, KonumAd), cAc = Bul(b, AciklamaAd);

                var son = ws.LastRowUsed()?.RowNumber() ?? bas;
                int bos = 0;
                for (int r = bas + 1; r <= son; r++)
                {
                    var row = ws.Row(r);
                    var seri = Metin(row, cSeri);
                    var model = Metin(row, cModel);
                    if (seri == "" && model == "")
                    {
                        if (++bos >= 5) break;
                        continue;
                    }
                    bos = 0;
                    var basT = Tarih(row, cBas, out var hatali);
                    o.Satirlar.Add(new CihazSatir
                    {
                        Satir = r,
                        Seri = seri,
                        Model = model,
                        Malzeme = Metin(row, cMal),
                        Tur = Metin(row, cTur),
                        Hastane = Metin(row, cHas),
                        MusteriNo = Metin(row, cMus),
                        Mulkiyet = Metin(row, cMulk),
                        Baslangic = basT,
                        BaslangicHatali = hatali,
                        Konum = Metin(row, cKon),
                        Aciklama = Metin(row, cAc)
                    });
                }
                if (o.Satirlar.Count == 0) o.Hata = "Tabloda okunacak satır yok.";
            }
            catch (Exception)
            {
                o.Hata = "Dosya okunamadı. Excel (.xlsx) dosyası olduğundan ve açık olmadığından emin olun.";
            }
            return o;
        }

        public static byte[] CihazSablonu()
        {
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Cihazlar");
            var bas = new[] { "Seri No", "Model", "Malzeme Kodu", "Tür", "Ship-to (Müşteri No)", "Hastane", "Mülkiyet", "Başlangıç", "Konum", "Açıklama" };
            var gen = new[] { 18, 26, 16, 16, 20, 34, 14, 13, 22, 30 };
            SablonBaslik(ws, bas, gen, zorunlu: 2);
            Liste(ws, 4, new[] { "Analizör", "Yazılım", "Yardımcı cihaz", "Diğer" });
            Liste(ws, 7, new[] { "RENT", "SOLD", "Bedelsiz" });
            ws.Column(8).Style.DateFormat.Format = "dd.MM.yyyy";
            ws.Column(3).Style.NumberFormat.Format = "@";
            ws.Column(5).Style.NumberFormat.Format = "@";
            ws.Column(1).Style.NumberFormat.Format = "@";

            Bilgi(wb, "Cihaz listesi nasıl doldurulur?", new[]
            {
                ("Seri No *", "Cihazın seri numarası. Aynı seri tekrar yüklenirse cihaz güncellenir, yeni kayıt açılmaz."),
                ("Model *", "Alinity c, ARCHITECT c8000, AlinIQ … (faturadaki model metni)."),
                ("Malzeme Kodu", "Tedarikçinin malzeme kodu (01DP409 gibi). Baştaki sıfır olsa da olmasa da eşleşir."),
                ("Tür", "Analizör / Yazılım / Yardımcı cihaz / Diğer. Boşsa Analizör."),
                ("Ship-to (Müşteri No)", "Abbott müşteri numarası. Hastane sütunu boşsa kurum bu numaradan bulunur (Müşteri No Eşleşmeleri ekranı)."),
                ("Hastane", "Sistemdeki hastane adıyla birebir. Ship-to doluysa boş bırakılabilir."),
                ("Mülkiyet", "RENT (kiralık) / SOLD (satış) / Bedelsiz. Boşsa RENT."),
                ("Başlangıç", "Cihazın kurumda kullanılmaya başladığı tarih. Boşsa yükleme günü."),
                ("Konum", "Birim adı ya da kodu (Biyokimya, Hormon…) yazılırsa birime bağlanır; başka bir metin konum olarak saklanır"),
                ("", ""),
                ("Kurum değişirse", "Cihaz başka kuruma yazılmışsa eski yerleşim Başlangıç'tan bir gün önce kapatılır, yeni yerleşim açılır."),
                ("Hata olursa", "Bir satırda bile hata varsa hiçbir şey kaydedilmez; hatalı satırlar ekranda listelenir.")
            });
            return Kaydet(wb);
        }

        // ── Sözleşme kalemleri ─────────────────────────────────

        public static Okuma<KalemSatir> KalemOku(Stream dosya)
        {
            var o = new Okuma<KalemSatir>();
            try
            {
                using var wb = new XLWorkbook(dosya);
                var t = TabloBul(wb, TanimAd, TutarAd);
                if (t == null)
                {
                    o.Hata = "Dosyada \"Tanım\" ve \"Dönem Tutarı\" başlıklı bir tablo bulunamadı. Şablonu indirip onun sütunlarını kullanın.";
                    return o;
                }
                var (ws, bas, b) = t.Value;
                o.SayfaAdi = ws.Name;
                int cBed = Bul(b, BedelAd), cMal = Bul(b, MalzemeAd), cTan = Bul(b, TanimAd), cHas = Bul(b, HastaneAd),
                    cMus = Bul(b, MusteriAd), cSeri = Bul(b, SeriAd), cMik = Bul(b, MiktarAd), cTut = Bul(b, TutarAd),
                    cSik = Bul(b, SiklikAd), cBas = Bul(b, BaslangicAd), cBit = Bul(b, BitisAd), cAc = Bul(b, AciklamaAd);

                var son = ws.LastRowUsed()?.RowNumber() ?? bas;
                int bos = 0;
                for (int r = bas + 1; r <= son; r++)
                {
                    var row = ws.Row(r);
                    var tanim = Metin(row, cTan);
                    var tutar = Metin(row, cTut);
                    var mal = Metin(row, cMal);
                    if (tanim == "" && tutar == "" && mal == "")
                    {
                        if (++bos >= 5) break;
                        continue;
                    }
                    if (Ad(tanim) is "toplam" or "geneltoplam") break;
                    bos = 0;
                    var t1 = Tarih(row, cBas, out var h1);
                    var t2 = Tarih(row, cBit, out var h2);
                    o.Satirlar.Add(new KalemSatir
                    {
                        Satir = r,
                        Bedel = Metin(row, cBed),
                        Malzeme = mal,
                        Tanim = tanim,
                        Hastane = Metin(row, cHas),
                        MusteriNo = Metin(row, cMus),
                        Seri = Metin(row, cSeri),
                        Miktar = Metin(row, cMik),
                        Tutar = tutar,
                        Siklik = Metin(row, cSik),
                        Baslangic = t1,
                        Bitis = t2,
                        TarihHatali = h1 || h2,
                        Aciklama = Metin(row, cAc)
                    });
                }
                if (o.Satirlar.Count == 0) o.Hata = "Tabloda okunacak satır yok.";
            }
            catch (Exception)
            {
                o.Hata = "Dosya okunamadı. Excel (.xlsx) dosyası olduğundan ve açık olmadığından emin olun.";
            }
            return o;
        }

        public static byte[] KalemSablonu()
        {
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Kalemler");
            var bas = new[] { "Tanım", "Dönem Tutarı", "Bedel Türü", "Malzeme Kodu", "Ship-to (Müşteri No)", "Hastane", "Cihaz Seri No", "Miktar", "Sıklık", "Başlangıç", "Bitiş", "Açıklama" };
            var gen = new[] { 34, 14, 13, 15, 20, 30, 16, 9, 11, 13, 13, 28 };
            SablonBaslik(ws, bas, gen, zorunlu: 2);
            Liste(ws, 3, new[] { "AOS", "Kira", "Yazılım", "Servis", "Diğer" });
            Liste(ws, 9, new[] { "Aylık", "3 aylık", "6 aylık", "Yıllık", "Tek sefer" });
            ws.Column(2).Style.NumberFormat.Format = "#,##0.00";
            ws.Column(10).Style.DateFormat.Format = "dd.MM.yyyy";
            ws.Column(11).Style.DateFormat.Format = "dd.MM.yyyy";
            ws.Column(4).Style.NumberFormat.Format = "@";
            ws.Column(5).Style.NumberFormat.Format = "@";
            ws.Column(7).Style.NumberFormat.Format = "@";

            Bilgi(wb, "Sözleşme kalemleri nasıl doldurulur?", new[]
            {
                ("Tanım *", "Faturada görünecek kalem: \"AOS Alinity c\", \"AlinIQ Starter yıllık lisans\" …"),
                ("Dönem Tutarı *", "Bir faturada beklenen tutar, sözleşme para biriminde (USD), KDV hariç. Miktar varsa birim tutar olarak çarpılır."),
                ("Bedel Türü", "AOS / Kira / Yazılım / Servis / Diğer. Boşsa AOS."),
                ("Malzeme Kodu", "Faturadaki malzeme kodu (01DP409). Faturayla eşleşmede kullanılır."),
                ("Ship-to / Hastane", "Faturanın kesileceği kurum. Boşsa dosyanın tek kurumu varsayılır."),
                ("Cihaz Seri No", "Bedel bir cihaza aitse seri numarası (önce Cihazlar ekranında tanımlı olmalı)."),
                ("Miktar", "Boşsa 1."),
                ("Sıklık", "Aylık / 3 aylık / 6 aylık / Yıllık / Tek sefer. Boşsa Aylık."),
                ("Başlangıç / Bitiş", "Boşsa sözleşmenin tarihleri. Fiyat değişirse eski satırın bitişini kapatıp yeni satır açın."),
                ("", ""),
                ("Yükleme", "Dosya okununca kalemler forma dolar; kontrol edip Kaydet'e basmadan hiçbir şey değişmez.")
            });
            return Kaydet(wb);
        }

        // ── Faturalama planı dışa aktarım ──────────────────────

        public static byte[] PlanExcel(BeklenenTabloVm t, string baslik, string altBaslik)
        {
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Faturalama Planı");
            int ayS = t.Aylar.Count;
            int ilkAy = 5, toplamS = ilkAy + ayS, sonS = toplamS;

            ws.Cell(1, 1).Value = baslik;
            ws.Cell(1, 1).Style.Font.SetBold().Font.SetFontSize(14).Font.SetFontColor(BaslikZemin);
            ws.Cell(2, 1).Value = altBaslik;
            ws.Cell(2, 1).Style.Font.SetFontColor(XLColor.FromHtml("#6B7C89"));

            int h = 4;
            ws.Cell(h, 1).Value = "Kurum";
            ws.Cell(h, 2).Value = "Takip dosyası";
            ws.Cell(h, 3).Value = "Kalem";
            ws.Cell(h, 4).Value = "Para";
            for (int i = 0; i < ayS; i++)
                ws.Cell(h, ilkAy + i).Value = TR.TextInfo.ToTitleCase(t.Aylar[i].ToString("MMM yy", TR));
            ws.Cell(h, toplamS).Value = "Toplam";
            var hr = ws.Range(h, 1, h, sonS);
            hr.Style.Font.SetBold().Font.SetFontColor(XLColor.White).Fill.SetBackgroundColor(BaslikZemin);
            hr.Style.Alignment.SetVertical(XLAlignmentVerticalValues.Center);
            ws.Range(h, ilkAy, h, sonS).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Right);
            ws.Row(h).Height = 20;

            int r = h + 1;
            foreach (var s in t.Satirlar)
            {
                ws.Cell(r, 1).Value = s.Grup;
                ws.Cell(r, 2).Value = s.DosyaAdi;
                ws.Cell(r, 3).Value = string.IsNullOrEmpty(s.Alt) ? s.Baslik : s.Baslik + " — " + s.Alt;
                ws.Cell(r, 4).Value = s.ParaBirimi;
                for (int i = 0; i < ayS; i++)
                    if (s.Tutarlar[i] != 0) ws.Cell(r, ilkAy + i).Value = s.Tutarlar[i];
                ws.Cell(r, toplamS).FormulaA1 = $"SUM({ws.Cell(r, ilkAy).Address}:{ws.Cell(r, toplamS - 1).Address})";
                r++;
            }
            int ilkVeri = h + 1, sonVeri = r - 1;

            if (sonVeri >= ilkVeri)
            {
                foreach (var pb in t.AyToplamlari.Keys.OrderBy(k => k))
                {
                    ws.Cell(r, 1).Value = "Toplam (" + pb + ")";
                    ws.Cell(r, 4).Value = pb;
                    for (int c = ilkAy; c <= toplamS; c++)
                    {
                        var kol = ws.Column(c).ColumnLetter();
                        ws.Cell(r, c).FormulaA1 = $"SUMIF($D${ilkVeri}:$D${sonVeri},\"{pb}\",{kol}{ilkVeri}:{kol}{sonVeri})";
                    }
                    var tr = ws.Range(r, 1, r, sonS);
                    tr.Style.Font.SetBold().Fill.SetBackgroundColor(Acik);
                    tr.Style.Border.SetTopBorder(XLBorderStyleValues.Thin).Border.SetTopBorderColor(BaslikZemin);
                    r++;
                }
            }
            else
            {
                ws.Cell(r, 1).Value = "Seçilen dönemde beklenen fatura yok.";
                r++;
            }

            ws.Range(ilkVeri, ilkAy, r - 1, toplamS).Style.NumberFormat.Format = "#,##0.00";
            ws.Range(ilkVeri, toplamS, r - 1, toplamS).Style.Font.SetBold();
            if (sonVeri >= ilkVeri)
            {
                var g = ws.Range(ilkVeri, 1, sonVeri, sonS);
                g.Style.Border.SetInsideBorder(XLBorderStyleValues.Hair).Border.SetInsideBorderColor(Cizgi);
                g.Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin).Border.SetOutsideBorderColor(Cizgi);
            }

            ws.Column(1).Width = 32;
            ws.Column(2).Width = 28;
            ws.Column(3).Width = 42;
            ws.Column(4).Width = 7;
            for (int c = ilkAy; c <= toplamS; c++) ws.Column(c).Width = 12;
            ws.Column(toplamS).Width = 14;
            ws.SheetView.FreezeRows(h);
            ws.SheetView.FreezeColumns(3);
            ws.PageSetup.PageOrientation = XLPageOrientation.Landscape;
            ws.PageSetup.FitToPages(1, 0);
            return Kaydet(wb);
        }

        // ── Ortak biçim ────────────────────────────────────────

        private static void SablonBaslik(IXLWorksheet ws, string[] basliklar, int[] genislik, int zorunlu)
        {
            for (int i = 0; i < basliklar.Length; i++)
            {
                var c = ws.Cell(1, i + 1);
                c.Value = basliklar[i];
                c.Style.Font.SetBold().Font.SetFontColor(XLColor.White)
                    .Fill.SetBackgroundColor(i < zorunlu ? ZorunluZemin : BaslikZemin);
                ws.Column(i + 1).Width = genislik[i];
            }
            ws.Row(1).Height = 22;
            ws.Range(1, 1, 1, basliklar.Length).Style.Alignment.SetVertical(XLAlignmentVerticalValues.Center);
            ws.SheetView.FreezeRows(1);
        }

        private static void Liste(IXLWorksheet ws, int kolon, string[] degerler)
        {
            var dv = ws.Range(2, kolon, 2000, kolon).CreateDataValidation();
            dv.List("\"" + string.Join(",", degerler) + "\"", true);
            dv.IgnoreBlanks = true;
            dv.ShowErrorMessage = false;
        }

        private static void Bilgi(XLWorkbook wb, string baslik, (string, string)[] satirlar)
        {
            var ws = wb.Worksheets.Add("Açıklama");
            ws.Cell(1, 1).Value = baslik;
            ws.Cell(1, 1).Style.Font.SetBold().Font.SetFontSize(13).Font.SetFontColor(BaslikZemin);
            ws.Cell(2, 1).Value = "* ile işaretli sütunlar zorunludur. Sütun sırası önemli değildir; başlıklar okunur.";
            ws.Cell(2, 1).Style.Font.SetItalic().Font.SetFontColor(XLColor.FromHtml("#6B7C89"));
            int r = 4;
            foreach (var (a, b) in satirlar)
            {
                ws.Cell(r, 1).Value = a;
                ws.Cell(r, 2).Value = b;
                ws.Cell(r, 1).Style.Font.SetBold();
                ws.Cell(r, 2).Style.Alignment.SetWrapText(true);
                r++;
            }
            ws.Column(1).Width = 24;
            ws.Column(2).Width = 100;
        }

        private static byte[] Kaydet(XLWorkbook wb)
        {
            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return ms.ToArray();
        }
    }
}
