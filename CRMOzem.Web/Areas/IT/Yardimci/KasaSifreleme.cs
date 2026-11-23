using System.Security.Cryptography;
using System.Text;

namespace CRMOzem.Web.Areas.IT.Yardimci
{
    
    public sealed class KasaSifreleme
    {
        public const string AyarAdi = "ItKasa:Anahtar";
        private const byte Surum = 1;
        private readonly byte[]? _anahtar;

        public KasaSifreleme(IConfiguration config)
        {
            var ham = config[AyarAdi];
            if (!string.IsNullOrWhiteSpace(ham) && ham.Trim().Length >= 32)
                _anahtar = SHA256.HashData(Encoding.UTF8.GetBytes(ham.Trim()));
        }

        public bool Hazir => _anahtar != null;

        public string? Sifrele(string? acik)
        {
            if (string.IsNullOrEmpty(acik)) return null;
            if (_anahtar == null) throw new InvalidOperationException("Kasa anahtarı tanımlı değil.");

            var veri = Encoding.UTF8.GetBytes(acik);
            var nonce = RandomNumberGenerator.GetBytes(12);
            var tag = new byte[16];
            var sifreli = new byte[veri.Length];
            using (var aes = new AesGcm(_anahtar, 16))
                aes.Encrypt(nonce, veri, sifreli, tag);

            var sonuc = new byte[1 + 12 + 16 + sifreli.Length];
            sonuc[0] = Surum;
            Buffer.BlockCopy(nonce, 0, sonuc, 1, 12);
            Buffer.BlockCopy(tag, 0, sonuc, 13, 16);
            Buffer.BlockCopy(sifreli, 0, sonuc, 29, sifreli.Length);
            return Convert.ToBase64String(sonuc);
        }

        /// <summary>Çözülemezse (anahtar farklı / bozuk veri) null döner.</summary>
        public string? Coz(string? kayit)
        {
            if (string.IsNullOrEmpty(kayit) || _anahtar == null) return null;
            try
            {
                var b = Convert.FromBase64String(kayit);
                if (b.Length < 29 || b[0] != Surum) return null;
                var nonce = b.AsSpan(1, 12);
                var tag = b.AsSpan(13, 16);
                var sifreli = b.AsSpan(29);
                var acik = new byte[sifreli.Length];
                using var aes = new AesGcm(_anahtar, 16);
                aes.Decrypt(nonce, sifreli, tag, acik);
                return Encoding.UTF8.GetString(acik);
            }
            catch
            {
                return null;
            }
        }

        // ── Kilit çerezi: kasanın açık kalma süresi ─────────────────

        public const string CerezAdi = "ozem.kasa";
        public static readonly TimeSpan AcikKalma = TimeSpan.FromMinutes(15);

        public string KilitCerezi(string userId) =>
            Sifrele($"{userId}|{DateTime.UtcNow.Add(AcikKalma).Ticks}")!;

        public bool KilitAcikMi(string? cerez, string userId)
        {
            var c = Coz(cerez);
            if (c == null) return false;
            var p = c.Split('|');
            return p.Length == 2 && p[0] == userId
                   && long.TryParse(p[1], out var t) && new DateTime(t, DateTimeKind.Utc) > DateTime.UtcNow;
        }

        /// <summary>Kasa kurulmamışken önerilecek rastgele anahtar.</summary>
        public static string YeniAnahtar() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(36));

        /// <summary>Güçlü rastgele şifre (karışıklık yaratan 0/O, 1/l/I hariç).</summary>
        public static string SifreUret(int uzunluk = 20)
        {
            const string harfler = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";
            const string isaretler = "!@#$%*-_=+?";
            var tum = harfler + isaretler;
            var sb = new StringBuilder(uzunluk);
            for (int i = 0; i < uzunluk; i++)
                sb.Append(tum[RandomNumberGenerator.GetInt32(tum.Length)]);
            // En az bir işaret ve bir rakam
            sb[RandomNumberGenerator.GetInt32(uzunluk)] = isaretler[RandomNumberGenerator.GetInt32(isaretler.Length)];
            return sb.ToString();
        }
    }
}
