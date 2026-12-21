using ClosedXML.Excel;
using CRMOzem.Core.ViewModels;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace CRMOzem.Business.Services
{
    /// <summary>
    /// İhale takip Excel'i — hastanelerin kullandığı şablonla aynı düzen:
    /// her ay ayrı sayfa (kırmızı kilitli / yeşil giriş / gri formül) + ÖZET sayfası.
    /// Gri sütunlar gerçek Excel formülüdür. Kalan test bir önceki ayın sayfasından
    /// devralınır, yani birikimli düşer. "Kalan toplam puan" sütunu şablona eklendi.
    /// </summary>
    internal static class IhaleTakipExcel
    {
        private static readonly CultureInfo TR = CultureInfo.GetCultureInfo("tr-TR");

        // Şablon renkleri
        private static readonly XLColor Baslik = XLColor.FromHtml("#17365D");
        private static readonly XLColor Aciklama = XLColor.FromHtml("#EAF2F8");
        private static readonly XLColor AciklamaYazi = XLColor.FromHtml("#1F4E79");
        private static readonly XLColor SutunBaslik = XLColor.FromHtml("#244062");
        private static readonly XLColor Kilitli = XLColor.FromHtml("#FCE4D6");
        private static readonly XLColor KilitliPuan = XLColor.FromHtml("#F4CCCC");
        private static readonly XLColor KilitliPuanYazi = XLColor.FromHtml("#9C0006");
        private static readonly XLColor Giris = XLColor.FromHtml("#D9EAD3");
        private static readonly XLColor Formul = XLColor.FromHtml("#E7E6E6");
        private static readonly XLColor ToplamVurgu = XLColor.FromHtml("#00B0F0");
        private static readonly XLColor KartBaslik = XLColor.FromHtml("#1F4E79");
        private static readonly XLColor KartDeger = XLColor.FromHtml("#F8FAFC");

        private const string FmtAdet = "#,##0";
        private const string FmtPuan = "#,##0.00";
        private const string FmtKalan = "#,##0;[Red]-#,##0";
        private const string FmtKalanPuan = "#,##0.00;[Red]-#,##0.00";
        private const string FmtYuzde = "0.00%";
        private const string Font = "Calibri";
        private const int IlkSatir = 5;

        private static readonly string[] Basliklar =
        {
            "SIRA\n(KİLİTLİ)", "SUT KODU\n(KİLİTLİ)", "TEST\n(KİLİTLİ)", "İHALE SUT PUANI\n(KİLİTLİ)",
            "İHALE TEST SAYISI\n(GİRİŞ)", "ÇALIŞILAN TEST SAYISI\n(GİRİŞ)", "GÜNCEL SUT PUANI\n(KİLİTLİ)",
            "ÇALIŞILAN TOPLAM SUT PUANI\n(FORMÜL)", "ÇALIŞILAN GÜNCEL SUT PUANI\n(FORMÜL)", "SUT PUAN FARKI\n(FORMÜL)",
            "KALAN TEST SAYISI\n(FORMÜL)", "İHALE TOPLAM PUAN\n(FORMÜL)", "KALAN TOPLAM PUAN\n(FORMÜL)"
        };
        private static readonly double[] Genislikler = { 8, 13, 40, 14, 14, 16, 14, 18, 18, 15, 15, 18, 18 };

        public static byte[] Olustur(string hastane, string? ihaleNo,
            List<(DateTime Ay, List<IhaleTakipKalemSatirVm> Satirlar)> aylar, DateTime ihaleBaslangic)
        {
            using var wb = new XLWorkbook();
            wb.Style.Font.FontName = Font;
            wb.Style.Font.FontSize = 11;

            // Sayfa adları: tek yıl ise "OCAK", birden çok yıl ise "OCAK 2027"
            bool tekYil = aylar.Select(a => a.Ay.Year).Distinct().Count() == 1;
            var adlar = aylar.Select(a => SayfaAdi(a.Ay, tekYil)).ToList();

            // İlk sayfa ihalenin ilk ayı değilse (60 aydan uzun ihale) önceki çalışılan devir olarak yazılır
            bool devirVar = aylar.Count > 0 && aylar[0].Ay > ihaleBaslangic;

            for (int i = 0; i < aylar.Count; i++)
                AySayfasi(wb.Worksheets.Add(adlar[i]), hastane, ihaleNo, aylar[i].Ay, aylar[i].Satirlar,
                    i == 0 ? null : adlar[i - 1], i == 0 && devirVar);

            OzetSayfasi(wb.Worksheets.Add("ÖZET"), hastane, ihaleNo, aylar, adlar);

            // Son ayın sayfası açık gelsin
            if (aylar.Count > 0)
            {
                foreach (var w in wb.Worksheets) w.TabSelected = false;
                var son = wb.Worksheet(adlar[^1]);
                son.SetTabActive();
                son.TabSelected = true;
            }

            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return ms.ToArray();
        }

        private static string SayfaAdi(DateTime ay, bool tekYil)
        {
            var ad = ay.ToString("MMMM", TR).ToUpper(TR);
            return tekYil ? ad : $"{ad} {ay.Year}";
        }

        private static string Ref(string sayfa, string hucre) => $"'{sayfa.Replace("'", "''")}'!{hucre}";

        private static void Kenar(IXLRange r)
        {
            r.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            r.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
            r.Style.Border.OutsideBorderColor = XLColor.FromHtml("#808080");
            r.Style.Border.InsideBorderColor = XLColor.FromHtml("#808080");
        }

        // ═══ Ay sayfası ═══
        private static void AySayfasi(IXLWorksheet ws, string hastane, string? ihaleNo, DateTime ay,
            List<IhaleTakipKalemSatirVm> satirlar, string? oncekiSayfa, bool devir)
        {
            const int SonSutun = 13;   // M

            // 1 — başlık
            var t = ws.Range(1, 1, 1, SonSutun).Merge();
            t.Value = $"{ay.ToString("MMMM yyyy", TR).ToUpper(TR)}  ·  {hastane.ToUpper(TR)}";
            t.Style.Fill.BackgroundColor = Baslik;
            t.Style.Font.SetBold().Font.SetFontSize(16).Font.SetFontColor(XLColor.White);
            t.Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center).Alignment.SetVertical(XLAlignmentVerticalValues.Center);
            ws.Row(1).Height = 28;

            // 2 — açıklama
            var a = ws.Range(2, 1, 2, SonSutun).Merge();
            a.Value = (string.IsNullOrWhiteSpace(ihaleNo) ? "" : $"İhale No: {ihaleNo}  ·  ")
                      + "Kırmızı alanlar kilitli / değiştirilemez, yeşil alanlar veri girişi, gri alanlar otomatik formüldür."
                      + (devir ? "  Kalan test, önceki aylarda çalışılan düşülerek başlar." : "");
            a.Style.Fill.BackgroundColor = Aciklama;
            a.Style.Font.SetItalic().Font.SetFontColor(AciklamaYazi);
            a.Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

            // 4 — sütun başlıkları
            for (int c = 0; c < Basliklar.Length; c++)
            {
                var h = ws.Cell(4, c + 1);
                h.Value = Basliklar[c];
                ws.Column(c + 1).Width = Genislikler[c];
            }
            var bas = ws.Range(4, 1, 4, SonSutun);
            bas.Style.Fill.BackgroundColor = SutunBaslik;
            bas.Style.Font.SetBold().Font.SetFontSize(10).Font.SetFontColor(XLColor.White);
            bas.Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center)
                .Alignment.SetVertical(XLAlignmentVerticalValues.Center).Alignment.SetWrapText();
            ws.Row(4).Height = 42;

            // 5.. — kalemler
            int r = IlkSatir;
            foreach (var s in satirlar)
            {
                ws.Cell(r, 1).Value = s.Sira;
                ws.Cell(r, 2).Value = s.SutKodu;
                ws.Cell(r, 3).Value = s.TestAdi;
                ws.Cell(r, 4).Value = s.IhaleSutPuani;
                ws.Cell(r, 5).Value = s.IhaleTestSayisi;
                ws.Cell(r, 6).Value = s.Calisilan;
                ws.Cell(r, 7).Value = s.GuncelSutPuani;
                ws.Cell(r, 8).FormulaA1 = $"D{r}*F{r}";
                ws.Cell(r, 9).FormulaA1 = $"G{r}*F{r}";
                ws.Cell(r, 10).FormulaA1 = $"I{r}-H{r}";
                if (oncekiSayfa != null)
                    ws.Cell(r, 11).FormulaA1 = $"{Ref(oncekiSayfa, $"K{r}")}-F{r}";
                else if (devir)
                    ws.Cell(r, 11).FormulaA1 = $"E{r}-{s.OncekiKumulatif}-F{r}";
                else
                    ws.Cell(r, 11).FormulaA1 = $"E{r}-F{r}";
                ws.Cell(r, 12).FormulaA1 = $"D{r}*E{r}";
                ws.Cell(r, 13).FormulaA1 = $"K{r}*D{r}";
                r++;
            }
            int sonVeri = r - 1;

            if (satirlar.Count > 0)
            {
                var veri = ws.Range(IlkSatir, 1, sonVeri, SonSutun);
                veri.Style.Alignment.SetVertical(XLAlignmentVerticalValues.Center);
                Kenar(veri);

                ws.Range(IlkSatir, 1, sonVeri, 3).Style.Fill.BackgroundColor = Kilitli;
                ws.Range(IlkSatir, 1, sonVeri, 1).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
                ws.Range(IlkSatir, 3, sonVeri, 3).Style.Alignment.SetWrapText();
                foreach (var c in new[] { 4, 7 })
                {
                    var k = ws.Range(IlkSatir, c, sonVeri, c);
                    k.Style.Fill.BackgroundColor = KilitliPuan;
                    k.Style.Font.FontColor = KilitliPuanYazi;
                    k.Style.NumberFormat.Format = FmtPuan;
                }
                var g = ws.Range(IlkSatir, 5, sonVeri, 6);
                g.Style.Fill.BackgroundColor = Giris;
                g.Style.NumberFormat.Format = FmtAdet;
                var f = ws.Range(IlkSatir, 8, sonVeri, SonSutun);
                f.Style.Fill.BackgroundColor = Formul;
                f.Style.NumberFormat.Format = FmtPuan;
                ws.Range(IlkSatir, 11, sonVeri, 11).Style.NumberFormat.Format = FmtKalan;
                ws.Range(IlkSatir, 13, sonVeri, 13).Style.NumberFormat.Format = FmtKalanPuan;
            }

            // Toplam satırı
            int tr = r;
            ws.Cell(tr, 3).Value = "TOPLAM";
            foreach (var c in new[] { 5, 6, 8, 9, 10, 11, 12, 13 })
            {
                var col = XLHelper.GetColumnLetterFromNumber(c);
                ws.Cell(tr, c).FormulaA1 = satirlar.Count > 0 ? $"SUM({col}{IlkSatir}:{col}{sonVeri})" : "0";
            }
            var top = ws.Range(tr, 1, tr, SonSutun);
            top.Style.Fill.BackgroundColor = Baslik;
            top.Style.Font.SetBold().Font.SetFontColor(XLColor.White);
            top.Style.NumberFormat.Format = FmtPuan;
            top.Style.Alignment.SetVertical(XLAlignmentVerticalValues.Center);
            ws.Range(tr, 5, tr, 6).Style.NumberFormat.Format = FmtAdet;
            ws.Cell(tr, 11).Style.NumberFormat.Format = FmtKalan;
            ws.Cell(tr, 8).Style.Font.FontColor = ToplamVurgu;
            ws.Cell(tr, 13).Style.Font.FontColor = ToplamVurgu;
            Kenar(top);
            ws.Row(tr).Height = 18;

            ws.SheetView.FreezeRows(4);
            ws.PageSetup.PageOrientation = XLPageOrientation.Landscape;
            ws.PageSetup.FitToPages(1, 0);
            ws.PageSetup.PrintAreas.Add(1, 1, tr, SonSutun);
            ws.PageSetup.SetRowsToRepeatAtTop(4, 4);
        }

        /// <summary>Ay sayfasındaki toplam satırının numarası.</summary>
        private static int ToplamSatiri(int kalemSayisi) => IlkSatir + kalemSayisi;

        // ═══ Özet sayfası ═══
        private static void OzetSayfasi(IXLWorksheet ws, string hastane, string? ihaleNo,
            List<(DateTime Ay, List<IhaleTakipKalemSatirVm> Satirlar)> aylar, List<string> adlar)
        {
            const int SonSutun = 11;   // K

            var t = ws.Range(1, 1, 1, SonSutun).Merge();
            t.Value = $"{hastane.ToUpper(TR)}  ·  İHALE ÖZETİ";
            t.Style.Fill.BackgroundColor = Baslik;
            t.Style.Font.SetBold().Font.SetFontSize(18).Font.SetFontColor(XLColor.White);
            t.Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center).Alignment.SetVertical(XLAlignmentVerticalValues.Center);
            ws.Row(1).Height = 32;

            var a = ws.Range(2, 1, 2, SonSutun).Merge();
            a.Value = (string.IsNullOrWhiteSpace(ihaleNo) ? "" : $"İhale No: {ihaleNo}  ·  ")
                      + "Bu sayfa ay sekmelerindeki toplam satırlarından otomatik beslenir.";
            a.Style.Fill.BackgroundColor = Aciklama;
            a.Style.Font.SetItalic().Font.SetFontColor(AciklamaYazi);
            a.Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

            int ilkAySatir = 9;
            int sonAySatir = ilkAySatir + aylar.Count - 1;
            int topSatir = sonAySatir + 1;

            // Kartlar (4. satır başlık, 5. satır değer)
            void Kart(int c1, int c2, string ad, string formul, string fmt)
            {
                var b = ws.Range(4, c1, 4, c2).Merge();
                b.Value = ad;
                b.Style.Fill.BackgroundColor = KartBaslik;
                b.Style.Font.SetBold().Font.SetFontColor(XLColor.White);
                b.Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
                var d = ws.Range(5, c1, 5, c2).Merge();
                d.FirstCell().FormulaA1 = formul;
                d.Style.Fill.BackgroundColor = KartDeger;
                d.Style.Font.SetBold().Font.SetFontSize(16);
                d.Style.NumberFormat.Format = fmt;
                d.Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center).Alignment.SetVertical(XLAlignmentVerticalValues.Center);
                Kenar(ws.Range(4, c1, 5, c2));
            }

            if (aylar.Count > 0)
            {
                Kart(1, 2, "İHALE TOPLAM TEST", $"C{topSatir}", FmtAdet);
                Kart(3, 4, "TOPLAM ÇALIŞILAN TEST", $"D{topSatir}", FmtAdet);
                Kart(5, 6, "KALAN TEST SAYISI", $"E{topSatir}", FmtKalan);
                Kart(7, 8, "KALAN TOPLAM PUAN", $"I{topSatir}", FmtKalanPuan);
                Kart(9, 11, "GERÇEKLEŞME %", $"J{topSatir}", FmtYuzde);
            }
            ws.Row(4).Height = 18;
            ws.Row(5).Height = 26;

            string[] bas =
            {
                "Ay", "İhale Toplam Puan", "İhale Test Sayısı", "Çalışılan Test Sayısı", "Kalan Test Sayısı",
                "Çalışılan Toplam SUT", "Güncel Toplam SUT", "SUT Puan Farkı", "Kalan Toplam Puan",
                "Gerçekleşme %", "Performans Notu"
            };
            double[] gen = { 17, 17, 15, 17, 15, 18, 17, 15, 18, 15, 16 };
            for (int c = 0; c < bas.Length; c++)
            {
                ws.Cell(8, c + 1).Value = bas[c];
                ws.Column(c + 1).Width = gen[c];
            }
            var bh = ws.Range(8, 1, 8, SonSutun);
            bh.Style.Fill.BackgroundColor = SutunBaslik;
            bh.Style.Font.SetBold().Font.SetFontColor(XLColor.White);
            bh.Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center)
                .Alignment.SetVertical(XLAlignmentVerticalValues.Center).Alignment.SetWrapText();
            ws.Row(8).Height = 40;

            static string Not(string hucre)
                => $"IF({hucre}>=1,\"Tamamlandı\",IF({hucre}>=0.75,\"İyi\",IF({hucre}>=0.5,\"Orta\",\"Düşük\")))";

            for (int i = 0; i < aylar.Count; i++)
            {
                int r = ilkAySatir + i;
                var s = adlar[i];
                int t2 = ToplamSatiri(aylar[i].Satirlar.Count);
                ws.Cell(r, 1).Value = s;
                ws.Cell(r, 2).FormulaA1 = Ref(s, $"L{t2}");
                ws.Cell(r, 3).FormulaA1 = Ref(s, $"E{t2}");
                ws.Cell(r, 4).FormulaA1 = Ref(s, $"F{t2}");
                ws.Cell(r, 5).FormulaA1 = Ref(s, $"K{t2}");
                ws.Cell(r, 6).FormulaA1 = Ref(s, $"H{t2}");
                ws.Cell(r, 7).FormulaA1 = Ref(s, $"I{t2}");
                ws.Cell(r, 8).FormulaA1 = Ref(s, $"J{t2}");
                ws.Cell(r, 9).FormulaA1 = Ref(s, $"M{t2}");
                ws.Cell(r, 10).FormulaA1 = $"IFERROR((B{r}-I{r})/B{r},0)";
                ws.Cell(r, 11).FormulaA1 = Not($"J{r}");
            }

            if (aylar.Count > 0)
            {
                var g = ws.Range(ilkAySatir, 1, sonAySatir, SonSutun);
                g.Style.NumberFormat.Format = FmtPuan;
                g.Style.Alignment.SetVertical(XLAlignmentVerticalValues.Center);
                Kenar(g);
                ws.Range(ilkAySatir, 3, sonAySatir, 4).Style.NumberFormat.Format = FmtAdet;
                ws.Range(ilkAySatir, 5, sonAySatir, 5).Style.NumberFormat.Format = FmtKalan;
                ws.Range(ilkAySatir, 9, sonAySatir, 9).Style.NumberFormat.Format = FmtKalanPuan;
                ws.Range(ilkAySatir, 10, sonAySatir, 10).Style.NumberFormat.Format = FmtYuzde;
                ws.Range(ilkAySatir, 11, sonAySatir, 11).Style.Font.SetBold()
                    .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

                // Dönem toplamı: ihale puan/test sabittir; kalan ve gerçekleşme son ayınkidir
                ws.Cell(topSatir, 1).Value = "DÖNEM TOPLAMI";
                ws.Cell(topSatir, 2).FormulaA1 = $"B{sonAySatir}";
                ws.Cell(topSatir, 3).FormulaA1 = $"C{sonAySatir}";
                ws.Cell(topSatir, 4).FormulaA1 = $"SUM(D{ilkAySatir}:D{sonAySatir})";
                ws.Cell(topSatir, 5).FormulaA1 = $"E{sonAySatir}";
                ws.Cell(topSatir, 6).FormulaA1 = $"SUM(F{ilkAySatir}:F{sonAySatir})";
                ws.Cell(topSatir, 7).FormulaA1 = $"SUM(G{ilkAySatir}:G{sonAySatir})";
                ws.Cell(topSatir, 8).FormulaA1 = $"SUM(H{ilkAySatir}:H{sonAySatir})";
                ws.Cell(topSatir, 9).FormulaA1 = $"I{sonAySatir}";
                ws.Cell(topSatir, 10).FormulaA1 = $"IFERROR((B{topSatir}-I{topSatir})/B{topSatir},0)";
                ws.Cell(topSatir, 11).FormulaA1 = Not($"J{topSatir}");

                var top = ws.Range(topSatir, 1, topSatir, SonSutun);
                top.Style.Fill.BackgroundColor = Baslik;
                top.Style.Font.SetBold().Font.SetFontColor(XLColor.White);
                top.Style.NumberFormat.Format = FmtPuan;
                Kenar(top);
                ws.Range(topSatir, 3, topSatir, 4).Style.NumberFormat.Format = FmtAdet;
                ws.Cell(topSatir, 5).Style.NumberFormat.Format = FmtKalan;
                ws.Cell(topSatir, 9).Style.NumberFormat.Format = FmtKalanPuan;
                ws.Cell(topSatir, 10).Style.NumberFormat.Format = FmtYuzde;
                ws.Cell(topSatir, 11).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
            }

            ws.SheetView.FreezeRows(8);
            ws.PageSetup.PageOrientation = XLPageOrientation.Landscape;
            ws.PageSetup.FitToPages(1, 0);
        }
    }
}
