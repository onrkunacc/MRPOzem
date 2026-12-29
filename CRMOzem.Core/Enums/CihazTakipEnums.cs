namespace CRMOzem.Core.Enums
{
    /// <summary>Takip dosyasının dayanağı: hastane ihalesi ya da ticari (doğrudan) anlaşma.</summary>
    public enum TakipDosyasiTuru
    {
        Ihale = 1,
        Ticari = 2
    }

    public enum TakipDosyasiDurum
    {
        Taslak = 0,
        Aktif = 1,
        Kapandi = 2
    }

    /// <summary>Cihazın kurumdaki statüsü (Abbott listesindeki RENT / SOLD).</summary>
    public enum CihazMulkiyet
    {
        Kira = 1,
        Satis = 2,
        Bedelsiz = 3
    }

    public enum CihazTuru
    {
        Analizor = 1,
        Yazilim = 2,
        Yardimci = 3,
        Diger = 9
    }

    /// <summary>Faturalanan bedelin türü.</summary>
    public enum BedelTuru
    {
        Aos = 1,
        Kira = 2,
        Yazilim = 3,
        Servis = 4,
        Diger = 9
    }

    /// <summary>Değer = kaç ayda bir faturalandığı (TekSefer = 0).</summary>
    public enum FaturaSikligi
    {
        TekSefer = 0,
        Aylik = 1,
        UcAylik = 3,
        AltiAylik = 6,
        Yillik = 12
    }

    /// <summary>Kullanıcının fatura hakkındaki kararı.</summary>
    public enum FaturaKarar
    {
        Yok = 0,
        Onaylandi = 1,
        Itiraz = 2
    }

    /// <summary>Kontrol motorunun fatura için bulduğu sonuç.</summary>
    public enum FaturaSonuc
    {
        Uyuyor = 1,
        Farkli = 2,
        /// <summary>SAP sözleşme numarası tanımlı değil; karşılaştıracak plan yok.</summary>
        Tanimsiz = 3
    }

    /// <summary>Beklenen ama gelmeyen kalem için karar.</summary>
    public enum GelmeyenKarar
    {
        /// <summary>Tedarikçiye soruldu, takipte.</summary>
        Soruldu = 1,
        /// <summary>Bu ay kesilmeyeceği biliniyor.</summary>
        Beklenmiyor = 2
    }

    /// <summary>Ekranlarda ve Excel'de görünen adlar; Excel okurken ters çeviri.</summary>
    public static class CihazTakipAdlar
    {
        public static string Ad(TakipDosyasiTuru t) => t switch
        {
            TakipDosyasiTuru.Ihale => "İhale",
            TakipDosyasiTuru.Ticari => "Ticari",
            _ => t.ToString()
        };

        public static string Ad(TakipDosyasiDurum d) => d switch
        {
            TakipDosyasiDurum.Taslak => "Taslak",
            TakipDosyasiDurum.Aktif => "Aktif",
            TakipDosyasiDurum.Kapandi => "Kapandı",
            _ => d.ToString()
        };

        public static string Ad(CihazMulkiyet m) => m switch
        {
            CihazMulkiyet.Kira => "Kiralık (RENT)",
            CihazMulkiyet.Satis => "Satış (SOLD)",
            CihazMulkiyet.Bedelsiz => "Bedelsiz",
            _ => m.ToString()
        };

        public static string KisaAd(CihazMulkiyet m) => m switch
        {
            CihazMulkiyet.Kira => "RENT",
            CihazMulkiyet.Satis => "SOLD",
            CihazMulkiyet.Bedelsiz => "Bedelsiz",
            _ => m.ToString()
        };

        public static string Ad(CihazTuru t) => t switch
        {
            CihazTuru.Analizor => "Analizör",
            CihazTuru.Yazilim => "Yazılım",
            CihazTuru.Yardimci => "Yardımcı cihaz",
            CihazTuru.Diger => "Diğer",
            _ => t.ToString()
        };

        public static string Ad(BedelTuru b) => b switch
        {
            BedelTuru.Aos => "AOS",
            BedelTuru.Kira => "Kira",
            BedelTuru.Yazilim => "Yazılım",
            BedelTuru.Servis => "Servis / bakım",
            BedelTuru.Diger => "Diğer",
            _ => b.ToString()
        };

        public static string Ad(FaturaSikligi s) => s switch
        {
            FaturaSikligi.TekSefer => "Tek sefer",
            FaturaSikligi.Aylik => "Aylık",
            FaturaSikligi.UcAylik => "3 aylık",
            FaturaSikligi.AltiAylik => "6 aylık",
            FaturaSikligi.Yillik => "Yıllık",
            _ => s.ToString()
        };

        // ── Excel'den okuma (büyük/küçük harf, Türkçe karakter ve boşluk duyarsız) ──

        private static string Sade(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            var k = s.Trim().ToLowerInvariant()
                .Replace('ı', 'i').Replace('İ', 'i').Replace('ğ', 'g').Replace('ü', 'u')
                .Replace('ş', 's').Replace('ö', 'o').Replace('ç', 'c');
            var sb = new System.Text.StringBuilder(k.Length);
            foreach (var c in k) if (char.IsLetterOrDigit(c)) sb.Append(c);
            return sb.ToString();
        }

        public static CihazMulkiyet? MulkiyetOku(string? s) => Sade(s) switch
        {
            "" => null,
            "rent" or "kira" or "kiralik" or "kiralikrent" => CihazMulkiyet.Kira,
            "sold" or "satis" or "satildi" or "satilik" or "satissold" => CihazMulkiyet.Satis,
            "bedelsiz" or "free" or "hibe" or "loan" => CihazMulkiyet.Bedelsiz,
            _ => (CihazMulkiyet)(-1)
        };

        public static CihazTuru? CihazTuruOku(string? s) => Sade(s) switch
        {
            "" => null,
            "analizor" or "analyzer" or "cihaz" or "instrument" => CihazTuru.Analizor,
            "yazilim" or "software" => CihazTuru.Yazilim,
            "yardimci" or "yardimcicihaz" or "aksesuar" => CihazTuru.Yardimci,
            "diger" or "other" => CihazTuru.Diger,
            _ => (CihazTuru)(-1)
        };

        public static BedelTuru? BedelTuruOku(string? s) => Sade(s) switch
        {
            "" => null,
            "aos" => BedelTuru.Aos,
            "kira" or "rent" or "rental" => BedelTuru.Kira,
            "yazilim" or "software" or "lisans" => BedelTuru.Yazilim,
            "servis" or "bakim" or "servisbakim" or "service" => BedelTuru.Servis,
            "diger" or "other" => BedelTuru.Diger,
            _ => (BedelTuru)(-1)
        };

        public static FaturaSikligi? SiklikOku(string? s) => Sade(s) switch
        {
            "" => null,
            "aylik" or "1" or "1aylik" or "monthly" or "heray" => FaturaSikligi.Aylik,
            "3aylik" or "3" or "ucaylik" or "quarter" or "quarterly" or "ceyrek" or "ceyreklik" => FaturaSikligi.UcAylik,
            "6aylik" or "6" or "altiaylik" => FaturaSikligi.AltiAylik,
            "yillik" or "12" or "12aylik" or "yearly" or "annual" => FaturaSikligi.Yillik,
            "teksefer" or "tek" or "0" or "birkez" or "once" => FaturaSikligi.TekSefer,
            _ => (FaturaSikligi)(-1)
        };
    }
}
