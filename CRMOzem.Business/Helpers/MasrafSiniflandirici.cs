using System;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace CRMOzem.Business.Helpers
{
    /// <summary>
    /// Serbest metin girilmiş eski masrafları (kategori + açıklama) standart kategorilere öneren kurallar.
    /// Öneri kesin değildir; güven "yuksek" / "orta" / "dusuk" olarak döner ve ekranda onaylanır.
    /// Hedefler <see cref="MasrafKategoriAdlari"/> içindeki tam adlardır.
    /// </summary>
    public static class MasrafSiniflandirici
    {
        public record Oneri(string Hedef, string Neden, string Guven);

        private static readonly Regex Plaka = new(@"(^| )\d{2} ?[a-z]{1,3} ?\d{2,4}( |$)", RegexOptions.Compiled);
        private static readonly Regex AlfaNum = new(@"[^a-z0-9]+", RegexOptions.Compiled);

        private static readonly string[] Sehir =
        {
            "izmir","burdur","isparta","afyon","usak","aydin","antalya","alanya","bucak","fethiye","istanbul","ankara","kutahya",
            "mugla","manisa","golhisar","ortaca","yesilova","bornova","menderes","gaziemir","tepecik","nazilli","soke","kusadasi",
            "didim","bodrum","marmaris","dalaman","koycegiz","erzurum","karsiyaka","buca","konak","torbali","odemis","salihli",
            "turgutlu","akhisar","balikesir","eskisehir","konya","mersin","adana","bursa","manavgat","serik","kemer","finike",
            "kas ","elmali","korkuteli","dinar","sandikli","bolvadin","egirdir","yalvac","senirkent","tefenni","aglasun"
        };
        private static readonly string[] YemekK = { "yemek", "yemekk", "yrmek", "yenek", "ogle", "aksam", "kahvalti", "kavhalti", "sabah kavhalti" };
        private static readonly string[] Icecek = { "kahve", "kavhe", "cay", "su ", "icecek", "atistirmalik", "cikolata", "tatli", "baklava", "pasta", "tost", "simit", "aperatif", "iftar" };
        private static readonly string[] OtoK =
        {
            "akaryakit","yakit","benzin","motorin","mazot","lpg","otogaz","adblue","add blue","addblue","sarj","arac","oto ","otomobil",
            "lastik","yikama","muayene","tuvturk","tuv turk","egzoz","hgs","ogs","otoyol","otoban","kopru","motor yag","mobil motor",
            "takograf","cam film","film kaplama","silecek","paspas","aksesuar","tamirat","ikame","ulasim","servis","bakim","yedek ayna","ayna"
        };
        private static readonly string[] TeknikK =
        {
            "teknik","cihaz","yedek parca","parca","rulman","elektronik","elektrik","kablo","ekipman","takim canta","tornavida","pense",
            "mouse","ssd","usb","hub","ethernet","ups","priz","bilgisayar","telefon","power supply","organizer","sarf","hortum","balata",
            "moltkote","yapistirici","sprey"
        };
        private static readonly string[] OfisK =
        {
            "ofis","kirtasiye","temizlik","market","mutfak","camasir","hirdavat","raf","sandalye","supurge","zuccaciye","kahve makin",
            "ambalaj","koli","strec","depo","yapi market","plastik","eldiven","tup","ev aletleri","evi","damacana","kilit","anahtar",
            "ampul","insaat","vestiyer","pil","dagitim"
        };
        private static readonly string[] DigerK =
        {
            "kargo","ekstre","kart ucret","kart","noter","harc","vergi","saglik","ilac","eczane","hastane gider","muayene ucret",
            "poliklinik","tahlil","sponsor","kongre","kopek","kozmetik","psikoteknik","saglik raporu","ihale evr","lojistik",
            "yonetim gider","satis gider","kisisel","bos","ozgu bey"
        };

        /// <summary>Türkçe harfleri sadeleştirir, küçültür, harf/rakam dışını boşluğa çevirir.</summary>
        public static string Sadelestir(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (var ch in s)
            {
                sb.Append(ch switch
                {
                    'İ' or 'I' or 'ı' or 'i' => 'i',
                    'Ş' or 'ş' => 's',
                    'Ğ' or 'ğ' => 'g',
                    'Ü' or 'ü' => 'u',
                    'Ö' or 'ö' => 'o',
                    'Ç' or 'ç' => 'c',
                    'Â' or 'â' => 'a',
                    'Î' or 'î' => 'i',
                    '\u0307' => '\0',          // birleşik nokta (i̇)
                    _ => char.ToLowerInvariant(ch)
                });
            }
            var t = sb.ToString().Replace("\0", "");
            t = AlfaNum.Replace(t, " ");
            return string.Join(' ', t.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }

        /// <summary>Sözcük başında eşleşen ilk anahtar (yoksa null).</summary>
        private static string? Var(string t, params string[] kel)
        {
            var b = " " + t + " ";
            foreach (var k in kel)
                if (b.Contains(" " + k, StringComparison.Ordinal)) return k;
            return null;
        }

        private static (string Hedef, string Neden) YemekAlt(string t)
        {
            if (Var(t, Sehir) != null) return (MasrafKategoriAdlari.Seyahat, "şehir adı");
            if (Var(t, "gidis", "donus", "seyahat", "yolda", "yol ", "otoban", "erken cikis", "erken saat", "kahvalti", "kavhalti", "sabah") != null)
                return (MasrafKategoriAdlari.Seyahat, "seyahat izi");
            if (Var(t, "aksam") != null) return (MasrafKategoriAdlari.Aksam, "akşam");
            if (Var(t, "ogle", "oglen") != null) return (MasrafKategoriAdlari.Ogle, "öğle");
            return (MasrafKategoriAdlari.Ogle, "varsayılan öğle");
        }

        public static Oneri Siniflandir(string? kategori, string? aciklama)
        {
            var k = Sadelestir(kategori);
            var a = Sadelestir(aciklama);
            var t = (k + " " + a).Trim();
            const string Y = "yuksek", O = "orta", D = "dusuk";

            // 1) Kategori alanı belirleyici
            if (Var(k, "otopark", "otapark", "park") != null) return new(MasrafKategoriAdlari.Otopark, "kat:otopark", Y);
            if (Var(k, "konaklama", "otel", "hotel") != null || k.Contains("otel harcama")) return new(MasrafKategoriAdlari.Konaklama, "kat:konaklama", Y);
            if (Var(k, "misafir", "temsil") != null || k.Contains("agirlama")) return new(MasrafKategoriAdlari.Misafir, "kat:misafir", Y);
            if (Var(k, "ikram", "ikramlik") != null) return new(MasrafKategoriAdlari.Ikram, "kat:ikram", Y);
            if (Var(k, YemekK) != null && Var(k, "konaklama") == null)
            {
                if (Var(a, "misafir", "agirlama", "temsil") != null) return new(MasrafKategoriAdlari.Misafir, "kat:yemek+misafir", O);
                if (Var(a, Icecek) != null && Var(a, "yemek", "ogle", "oglen", "aksam", "sandvic", "kahvalti", "kavhalti") == null)
                {
                    if (Var(a, "erken", "gidis", "donus", "otoban", "seyahat") != null || Var(a, Sehir) != null)
                        return new(MasrafKategoriAdlari.Seyahat, "kat:yemek+yol içeceği", O);
                    return new(MasrafKategoriAdlari.Ikram, "kat:yemek ama içecek", O);
                }
                var (alt, neden) = YemekAlt(t);
                return new(alt, "kat:yemek/" + neden, neden.StartsWith("varsay") ? D : neden == "şehir adı" ? O : Y);
            }

            // 2) Açıklamada güçlü izler
            if (Var(t, "otopark", "otapark") != null) return new(MasrafKategoriAdlari.Otopark, "açıklama:otopark", Y);
            if (Var(t, "konaklama", "otel") != null) return new(MasrafKategoriAdlari.Konaklama, "açıklama:konaklama", O);
            if (Var(t, "misafir", "misafr", "temsil") != null || t.Contains("agirlama")) return new(MasrafKategoriAdlari.Misafir, "açıklama:misafir", O);

            // 3) Kategori alanındaki anahtar sözcükler
            if (Var(k, "yonetim gider", "satis gider") != null && Var(a, "yemek", "restoran", "restorant", "cafe", "kafe") != null)
                return new(MasrafKategoriAdlari.Misafir, "yönetim/satış yemeği", O);
            if (Var(k, DigerK) is string dg) return new(MasrafKategoriAdlari.Diger, $"kat:diğer ({dg})", O);
            if (Var(k, "ofis") != null && Var(k, "arac") != null)
            {
                if (Var(a, "arac", "cam suyu", "oto", "lastik", "yikama") != null) return new(MasrafKategoriAdlari.Otomobil, "ofis&araç → araç", O);
                return new(MasrafKategoriAdlari.Ofis, "ofis&araç → ofis", O);
            }
            if (Var(k, OtoK) != null || (Plaka.IsMatch(a) && Var(k, TeknikK) == null))
            {
                if (Var(a, "otopark") != null) return new(MasrafKategoriAdlari.Otopark, "açıklama:otopark", Y);
                return new(MasrafKategoriAdlari.Otomobil, $"kat:otomobil ({Var(k, OtoK) ?? "plaka"})", Y);
            }
            if (Var(k, "hirdavat") != null)
            {
                if (Var(a, "teknik", "cihaz", "yedek", "servis", "moltkote", "sprey") != null) return new(MasrafKategoriAdlari.Teknik, "hırdavat+teknik", O);
                return new(MasrafKategoriAdlari.Ofis, "hırdavat", O);
            }
            if (Var(k, TeknikK) is string tk) return new(MasrafKategoriAdlari.Teknik, $"kat:teknik ({tk})", Y);
            if (Var(k, Icecek) != null || Var(k, "market") != null)
            {
                if (Var(a, "damacana") != null || (Var(a, "ofis", "depo") != null && Var(a, "ikram") == null)) return new(MasrafKategoriAdlari.Ofis, "içecek/market+ofis", O);
                if (Var(k, "market") != null && Var(a, "camasir", "temizlik", "gida", "ihtiyac") != null) return new(MasrafKategoriAdlari.Ofis, "market+temizlik", O);
                return new(MasrafKategoriAdlari.Ikram, "kat:içecek/atıştırmalık", O);
            }
            if (Var(k, OfisK) is string of)
            {
                if (Var(a, "ikram", "ikramlik") != null || Var(k, "ikram") != null) return new(MasrafKategoriAdlari.Ikram, "ofis ikram", O);
                if (Var(a, "teknik servis", "cihaz", "balata") != null) return new(MasrafKategoriAdlari.Teknik, "ofis kat+teknik açıklama", O);
                return new(MasrafKategoriAdlari.Ofis, $"kat:ofis ({of})", Y);
            }

            // 4) Açıklamadan son tahmin
            if (Var(a, "kargo", "muayene ucret", "dahiliye", "poliklinik", "tahlil", "ekstre", "kart ucret") is string dz)
                return new(MasrafKategoriAdlari.Diger, "açıklama:" + dz, O);
            if (Var(a, "kahvalti") != null) return new(MasrafKategoriAdlari.Ikram, "açıklama:kahvaltı", D);
            foreach (var (kume, hedef) in new[] { (OtoK, MasrafKategoriAdlari.Otomobil), (TeknikK, MasrafKategoriAdlari.Teknik), (OfisK, MasrafKategoriAdlari.Ofis), (Icecek, MasrafKategoriAdlari.Ikram), (DigerK, MasrafKategoriAdlari.Diger) })
                if (Var(a, kume) is string x) return new(hedef, "açıklama:" + x, D);
            return new(MasrafKategoriAdlari.Diger, "eşleşme yok", D);
        }
    }

    /// <summary>Standart kategori ağacı ve tam adları (ilk kurulumda bu liste yüklenir).</summary>
    public static class MasrafKategoriAdlari
    {
        public const string YemekAna = "Yemek";
        public const string Ogle = "Yemek › Öğle yemeği";
        public const string Aksam = "Yemek › Akşam yemeği";
        public const string Seyahat = "Yemek › Seyahat";

        public const string Ofis = "Ofis İhtiyaçları";
        public const string Otomobil = "Şirket Otomobil Harcamaları";
        public const string Otopark = "Otopark";
        public const string Misafir = "Misafir Ağırlama";
        public const string Konaklama = "Konaklama";
        public const string Ikram = "İkram";
        public const string Teknik = "Teknik İhtiyaçlar";
        public const string Diger = "Diğer";

        /// <summary>(Ana kategori, alt kategoriler, ipucu) — sıra ekrandaki sıradır.</summary>
        public static readonly (string Ad, string[] Altlar, string Ipucu)[] Standart =
        {
            ("Yemek", new[] { "Öğle yemeği", "Akşam yemeği", "Seyahat" }, "Personel yemeği; şehir dışı yolculukta yenen yemek Seyahat"),
            ("Ofis İhtiyaçları", Array.Empty<string>(), "Kırtasiye, temizlik, mutfak, su, ofis/depo malzemesi"),
            ("Şirket Otomobil Harcamaları", Array.Empty<string>(), "Yakıt, şarj, AdBlue, lastik, bakım, yıkama, muayene, HGS/otoyol"),
            ("Otopark", Array.Empty<string>(), "Otopark ücretleri"),
            ("Misafir Ağırlama", Array.Empty<string>(), "Müşteri, doktor, kurum temsilcisi ağırlama"),
            ("Konaklama", Array.Empty<string>(), "Otel ve konaklama"),
            ("İkram", Array.Empty<string>(), "Çay, kahve, atıştırmalık, ziyaret ikramlığı"),
            ("Teknik İhtiyaçlar", Array.Empty<string>(), "Teknik servis malzemesi, yedek parça, elektronik, ekipman"),
            ("Diğer", Array.Empty<string>(), "Yukarıdakilere uymayanlar — açıklamayı ayrıntılı yazın"),
        };

    }
}
