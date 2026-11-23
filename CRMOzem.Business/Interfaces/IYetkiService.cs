using CRMOzem.Core.Yetki;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CRMOzem.Business.Interfaces
{
    /// <summary>Bir kullanıcının o anki yetkileri (rollerinin birleşimi).</summary>
    public sealed class KullaniciYetkisi
    {
        public static readonly KullaniciYetkisi Bos = new(new List<string>(), new HashSet<string>(), false);

        public KullaniciYetkisi(IReadOnlyList<string> roller, IReadOnlySet<string> sayfalar, bool yonetici)
        {
            Roller = roller; Sayfalar = sayfalar; Yonetici = yonetici;
        }

        public IReadOnlyList<string> Roller { get; }
        /// <summary>Açık sayfa anahtarları (rollerin birleşimi + kişiye özel ayarlar).</summary>
        public IReadOnlySet<string> Sayfalar { get; }

        /// <summary>
        /// Yönetici rolünde mi? Artık "her şeyi görür" anlamına GELMEZ: Yönetici rolünün
        /// sayfaları da işaretlenir. Yalnızca kullanıcı ve yetki yönetimi her zaman açıktır.
        /// </summary>
        public bool Yonetici { get; }

        public bool Acik(string sayfaAnahtari) => Sayfalar.Contains(sayfaAnahtari);
    }

    public interface IYetkiService
    {
        /// <summary>Kullanıcının rolleri ve açık sayfaları (kısa süre önbellekte).</summary>
        Task<KullaniciYetkisi> KullaniciAsync(string? userId, CancellationToken ct = default);

        /// <summary>Rol Id → açık sayfa anahtarları.</summary>
        Task<Dictionary<string, HashSet<string>>> MatrisAsync(CancellationToken ct = default);

        /// <summary>Bir rolün açık sayfalarını verilen listeyle değiştirir.</summary>
        Task RolSayfalariniKaydetAsync(string roleId, IEnumerable<string> sayfaAnahtarlari, CancellationToken ct = default);

        /// <summary>Birden çok rolün sayfalarını tek seferde değiştirir (matris ekranı).</summary>
        Task MatrisKaydetAsync(IDictionary<string, HashSet<string>> rolSayfalari, CancellationToken ct = default);

        /// <summary>Kişiye özel ayarlar: sayfa → true (aç) / false (kapat).</summary>
        Task<Dictionary<string, bool>> KullaniciOzelAsync(string userId, CancellationToken ct = default);

        /// <summary>Kişiye özel ayarları verilen sözlükle değiştirir (sözlükte olmayan → rolden).</summary>
        Task KullaniciOzelKaydetAsync(string userId, IDictionary<string, bool> ayarlar, CancellationToken ct = default);

        /// <summary>Her kullanıcının kişiye özel ayar sayısı: (açılan, kapatılan).</summary>
        Task<Dictionary<string, (int Acik, int Kapali)>> KullaniciOzelSayilariAsync(CancellationToken ct = default);

        /// <summary>Girişte gidilecek adres ("/Lojistik/Dashboard/Index" gibi).</summary>
        Task<string> GirisAdresiAsync(string userId, CancellationToken ct = default);

        /// <summary>Rol ya da kullanıcı-rol değiştiğinde önbelleği boşaltır.</summary>
        void Gecersizlestir();
    }
}
