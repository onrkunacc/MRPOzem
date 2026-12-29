using CRMOzem.Core.Enums;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace CRMOzem.Business.Helpers
{
    /// <summary>
    /// e-Fatura XML'ini (UBL-TR) okur. Abbott'un notlarda taşıdığı alanlar:
    /// "Ship to Customer #", "SAP Sözleşme #", "SAP Fatura #", "Sipariş Tarihi", "USD Kuru", "EUR Kuru", "Vade Net 90 Gün";
    /// seri no satır açıklamasındadır: "… Instrument : 3R6701 AC07404".
    /// </summary>
    public static class UblFaturaOkuyucu
    {
        public sealed class Fatura
        {
            public string DosyaAdi = "";
            public string FaturaNo = "";
            public string? Ettn, Tip, SaticiVkn, SaticiAd;
            public DateTime Tarih;
            public string? SapFaturaNo, SapSozlesmeNo, MusteriNo, MusteriAd, SiparisRef;
            public DateTime? SiparisTarihi, VadeTarihi;
            public int? VadeGun;
            public string ParaBirimi = "TRY";
            public decimal? UsdKuru, EurKuru;
            public decimal KdvHaric, Odenecek;
            public List<Satir> Satirlar = new();
        }

        public sealed class Satir
        {
            public int No;
            public string? MalzemeKodu, Tanim, ModelMetni, SeriNo;
            public decimal Miktar, Tutar;
            public decimal? KdvOrani;
        }

        public const int MaksBelge = 3000;
        private const long MaksXml = 20L * 1024 * 1024;

        private static readonly CultureInfo INV = CultureInfo.InvariantCulture;
        private static readonly XNamespace Cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";
        private static readonly XNamespace Cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
        private const RegexOptions RO = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

        /// <summary>.xml ya da .zip (içinde xml ve bir kat zip) dosyasındaki bütün faturaları okur.</summary>
        public static void Oku(string dosyaAdi, Stream icerik, List<Fatura> faturalar, List<string> hatalar)
            => Oku(dosyaAdi, icerik, faturalar, hatalar, 0);

        private static void Oku(string ad, Stream icerik, List<Fatura> faturalar, List<string> hatalar, int derinlik)
        {
            var uzanti = Path.GetExtension(ad).ToLowerInvariant();
            if (uzanti == ".xml")
            {
                try { faturalar.Add(XmlOku(ad, icerik)); }
                catch (FaturaDegilException) { /* uygulama yanıtı, irsaliye vb.: sessizce atla */ }
                catch (Exception ex) when (ex is XmlException or FormatException or InvalidDataException)
                { hatalar.Add($"{ad}: okunamadı ({ex.Message})"); }
                return;
            }
            if (uzanti != ".zip")
            {
                if (derinlik == 0) hatalar.Add($"{ad}: yalnızca .xml ya da .zip yüklenebilir.");
                return;
            }

            try
            {
                using var zip = new ZipArchive(icerik, ZipArchiveMode.Read, leaveOpen: true);
                foreach (var g in zip.Entries)
                {
                    if (g.Length == 0 || g.FullName.Contains("__MACOSX", StringComparison.Ordinal)) continue;
                    var u = Path.GetExtension(g.Name).ToLowerInvariant();
                    if (u != ".xml" && !(u == ".zip" && derinlik == 0)) continue;
                    if (faturalar.Count >= MaksBelge) { hatalar.Add($"Tek seferde en çok {MaksBelge} fatura okunur; kalanlar atlandı."); return; }

                    var bellek = new MemoryStream();
                    using (var s = g.Open())
                    {
                        // Bildirilen boyuta güvenilmez; okurken sınırlanır
                        var sinir = u == ".zip" ? MaksXml * 5 : MaksXml;
                        var tampon = new byte[81920];
                        int n; var asildi = false;
                        while ((n = s.Read(tampon, 0, tampon.Length)) > 0)
                        {
                            if (bellek.Length + n > sinir) { asildi = true; break; }
                            bellek.Write(tampon, 0, n);
                        }
                        if (asildi) { hatalar.Add($"{g.Name}: dosya çok büyük, atlandı."); continue; }
                    }
                    bellek.Position = 0;
                    Oku(g.Name, bellek, faturalar, hatalar, derinlik + 1);
                }
            }
            catch (InvalidDataException) { hatalar.Add($"{ad}: zip dosyası açılamadı."); }
        }

        private sealed class FaturaDegilException : Exception { }

        public static Fatura XmlOku(string dosyaAdi, Stream icerik)
        {
            var ayar = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaksXml };
            using var r = XmlReader.Create(icerik, ayar);
            var kok = XDocument.Load(r).Root ?? throw new FaturaDegilException();
            // Zarf (StandardBusinessDocument) içinde de gelebilir
            var inv = kok.Name.LocalName == "Invoice" ? kok : kok.Descendants().FirstOrDefault(e => e.Name.LocalName == "Invoice");
            if (inv == null) throw new FaturaDegilException();

            var f = new Fatura
            {
                DosyaAdi = dosyaAdi,
                FaturaNo = Kisalt(Metin(inv, Cbc + "ID"), 30) ?? throw new FormatException("fatura numarası yok"),
                Ettn = Kisalt(Metin(inv, Cbc + "UUID"), 50),
                Tip = Kisalt(Metin(inv, Cbc + "InvoiceTypeCode"), 20),
                Tarih = Gun(Metin(inv, Cbc + "IssueDate")) ?? throw new FormatException("fatura tarihi yok"),
                ParaBirimi = (Kisalt(Metin(inv, Cbc + "DocumentCurrencyCode"), 3) ?? "TRY").ToUpperInvariant()
            };
            if (f.ParaBirimi == "TRL") f.ParaBirimi = "TRY";

            var satici = inv.Element(Cac + "AccountingSupplierParty")?.Element(Cac + "Party");
            f.SaticiVkn = Kisalt(satici?.Elements(Cac + "PartyIdentification").Elements(Cbc + "ID")
                .FirstOrDefault(e => (string?)e.Attribute("schemeID") is "VKN" or "TCKN")?.Value?.Trim(), 20);
            f.SaticiAd = satici?.Element(Cac + "PartyName")?.Element(Cbc + "Name")?.Value?.Trim();

            NotlariOku(inv.Elements(Cbc + "Note").Select(n => (n.Value ?? "").Trim()).Where(n => n.Length > 0).ToList(), f);

            var sip = inv.Element(Cac + "OrderReference");
            f.SiparisRef = Kisalt(sip?.Element(Cbc + "ID")?.Value, 100);
            f.SiparisTarihi ??= Gun(sip?.Element(Cbc + "IssueDate")?.Value);
            f.VadeTarihi = Gun(inv.Elements(Cac + "PaymentMeans").Elements(Cbc + "PaymentDueDate").FirstOrDefault()?.Value)
                        ?? (f.VadeGun.HasValue ? f.Tarih.AddDays(f.VadeGun.Value) : null);
            if (!f.VadeGun.HasValue && f.VadeTarihi.HasValue) f.VadeGun = (f.VadeTarihi.Value - f.Tarih).Days;

            var top = inv.Element(Cac + "LegalMonetaryTotal");
            f.KdvHaric = Sayi(top?.Element(Cbc + "TaxExclusiveAmount")?.Value) ?? 0m;
            f.Odenecek = Sayi(top?.Element(Cbc + "PayableAmount")?.Value) ?? 0m;

            // Belge dövizle kesilmişse kur PricingExchangeRate'te durur
            var kur = Sayi(inv.Element(Cac + "PricingExchangeRate")?.Element(Cbc + "CalculationRate")?.Value);
            if (kur > 0 && f.ParaBirimi == "USD") f.UsdKuru ??= kur;
            if (kur > 0 && f.ParaBirimi == "EUR") f.EurKuru ??= kur;

            int sira = 0;
            foreach (var l in inv.Elements(Cac + "InvoiceLine"))
            {
                sira++;
                var urun = l.Element(Cac + "Item");
                var ad = urun?.Element(Cbc + "Name")?.Value?.Trim();
                var kod = urun?.Element(Cac + "SellersItemIdentification")?.Element(Cbc + "ID")?.Value?.Trim();
                var aciklama = urun?.Element(Cbc + "Description")?.Value?.Trim();
                if (string.IsNullOrEmpty(kod)) kod = ad;
                if (string.IsNullOrEmpty(aciklama)) aciklama = ad;
                var (tanim, model, seri) = AciklamaCoz(aciklama);
                f.Satirlar.Add(new Satir
                {
                    No = int.TryParse(Metin(l, Cbc + "ID"), NumberStyles.Integer, INV, out var no) ? no : sira,
                    MalzemeKodu = Kisalt(kod, 40),
                    Tanim = Kisalt(tanim, 300),
                    ModelMetni = Kisalt(model, 150),
                    SeriNo = Kisalt(seri, 60),
                    Miktar = Sayi(l.Element(Cbc + "InvoicedQuantity")?.Value) is decimal m && m != 0 ? m : 1m,
                    Tutar = Sayi(l.Element(Cbc + "LineExtensionAmount")?.Value) ?? 0m,
                    KdvOrani = Sayi(l.Elements(Cac + "TaxTotal").Elements(Cac + "TaxSubtotal").Elements(Cbc + "Percent").FirstOrDefault()?.Value)
                               ?? Sayi(l.Descendants(Cbc + "Percent").FirstOrDefault()?.Value)
                });
            }
            if (f.KdvHaric == 0m) f.KdvHaric = f.Satirlar.Sum(x => x.Tutar);
            return f;
        }

        private static void NotlariOku(List<string> notlar, Fatura f)
        {
            for (int i = 0; i < notlar.Count; i++)
            {
                var n = notlar[i];
                if (Yakala(n, @"Ship\s*to\s*Customer\s*#?\s*:?\s*(\S+)") is string st)
                {
                    f.MusteriNo ??= Kisalt(st, 30);
                    if (f.MusteriAd == null && i + 1 < notlar.Count) f.MusteriAd = Kisalt(notlar[i + 1], 250);
                }
                else if (Yakala(n, @"SAP\s*S[öo]zle[şs]me\s*#?\s*:?\s*(\d+)") is string sz) f.SapSozlesmeNo ??= Kisalt(sz, 30);
                else if (Yakala(n, @"SAP\s*Fatura\s*#?\s*:?\s*(\d+)") is string sf) f.SapFaturaNo ??= Kisalt(sf, 30);
                else if (Yakala(n, @"USD\s*Kuru\s*:?\s*([\d.,]+)") is string uk) f.UsdKuru ??= Sayi(uk);
                else if (Yakala(n, @"EUR\s*Kuru\s*:?\s*([\d.,]+)") is string ek) f.EurKuru ??= Sayi(ek);
                else if (Yakala(n, @"Sipari[şs]\s*Tarihi\s*:?\s*([\d.]+)") is string sp) f.SiparisTarihi ??= Gun(sp);
                else if (Yakala(n, @"Vade\s*Net\s*(\d+)\s*G[üu]n") is string vd && int.TryParse(vd, out var g)) f.VadeGun ??= g;
            }
        }

        /// <summary>"ALNTY C AOS 2DR SERVIS BEDELI Instrument : 3R6701 AC07419" → tanım, model, seri (son kelime).</summary>
        public static (string? tanim, string? model, string? seri) AciklamaCoz(string? aciklama)
        {
            if (string.IsNullOrWhiteSpace(aciklama)) return (null, null, null);
            var a = Regex.Replace(aciklama, @"\s+", " ").Trim();
            var m = Regex.Match(a, @"^(.*?)\s*Instrument\s*:\s*(.*)$", RO);
            if (!m.Success) return (a, null, null);
            var tanim = m.Groups[1].Value.Trim();
            var p = m.Groups[2].Value.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (p.Length == 0) return (tanim, null, null);
            var seri = p[^1];
            return (tanim, p.Length > 1 ? string.Join(' ', p[..^1]) : null, seri.Any(char.IsDigit) ? seri : null);
        }

        // ── Taslak çıkarırken kullanılan tahminler (kullanıcı onaylar) ──

        public static BedelTuru BedelTahmin(string? tanim)
        {
            var t = " " + ReferansKoduSade(tanim) + " ";
            if (t.Contains("aliniq") || t.Contains("starter") || t.Contains(" ams") || t.Contains("link") || t.Contains("yazilim") || t.Contains("software") || t.Contains("lisans"))
                return BedelTuru.Yazilim;
            if (t.Contains(" aos ")) return BedelTuru.Aos;
            if (t.Contains("kira") || t.Contains("rent")) return BedelTuru.Kira;
            if (t.Contains("hizmet") || t.Contains("servis") || t.Contains("bakim") || t.Contains("service")) return BedelTuru.Servis;
            return BedelTuru.Diger;
        }

        private static string ReferansKoduSade(string? s) => (s ?? "").ToLower(CultureInfo.GetCultureInfo("tr-TR"))
            .Replace('ı', 'i').Replace('ğ', 'g').Replace('ü', 'u').Replace('ş', 's').Replace('ö', 'o').Replace('ç', 'c');

        /// <summary>Faturadaki model metnini okunur ada çevirir; tanınmayan metin sadeleştirilip aynen döner.</summary>
        public static string ModelTahmin(string? modelMetni, string? tanim)
        {
            var m = (modelMetni ?? "").ToUpperInvariant().Replace('İ', 'I');
            var t = (tanim ?? "").ToUpperInvariant().Replace('İ', 'I');
            if (m.Contains("3R6701") || t.StartsWith("ALNTY C ", StringComparison.Ordinal)) return "Alinity c";
            if (m.Contains("3R6501") || t.StartsWith("ALNTY I ", StringComparison.Ordinal)) return "Alinity i";
            if (m.Contains("8H6703") || m.Contains("RUBY") || t.Contains("RUBY")) return "CELL-DYN Ruby";
            if (m.Contains("C8000")) return "ARCHITECT c8000";
            if (m.Contains("C4 PROC") || m.Contains("C4000") || t.Contains("C4000")) return "ARCHITECT c4000";
            if (m.Contains("I1000") || t.Contains("I1000")) return "ARCHITECT i1000SR";
            if (m.Contains("I2000") || t.Contains("I2000")) return "ARCHITECT i2000SR";
            var sade = Regex.Replace(modelMetni ?? "", @"\((EACH|EA)\)", "", RO).Trim();
            return sade.Length > 0 ? sade : (tanim ?? "Bilinmeyen model");
        }

        // ── küçük yardımcılar ──

        private static string? Metin(XElement e, XName ad) => e.Element(ad)?.Value?.Trim();
        private static string? Yakala(string s, string desen) { var m = Regex.Match(s, desen, RO); return m.Success ? m.Groups[1].Value.Trim() : null; }
        private static string? Kisalt(string? s, int n) { s = s?.Trim(); return string.IsNullOrEmpty(s) ? null : s.Length <= n ? s : s[..n]; }

        private static DateTime? Gun(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            string[] b = { "yyyy-MM-dd", "dd.MM.yyyy", "d.M.yyyy" };
            var t = s.Trim(); if (t.Length > 10 && t[4] == '-') t = t[..10];
            return DateTime.TryParseExact(t, b, INV, DateTimeStyles.None, out var d) ? d : null;
        }

        private static decimal? Sayi(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            var t = s.Trim();
            if (t.Contains(',')) t = t.LastIndexOf(',') > t.LastIndexOf('.') ? t.Replace(".", "").Replace(',', '.') : t.Replace(",", "");
            return decimal.TryParse(t, NumberStyles.Number, INV, out var d) ? d : null;
        }
    }
}
