using CRMOzem.Core.ViewModels;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CRMOzem.Business.Interfaces
{
    /// <summary>Test grupları: istatistik testi (TSH) ← ürünler/referanslar.</summary>
    public interface ITestGrupService
    {
        Task<TgSayfaVm> SayfaAsync(string? ara, CancellationToken ct = default);
        Task<TgOnizlemeVm> OnizleAsync(TgIstekVm istek, CancellationToken ct = default);
        /// <summary>Yeni grup oluşturur ya da mevcut gruba ürün ekler; ürünlerin istatistiğini ana teste taşır.</summary>
        Task<TgSonucVm> GrubaAlAsync(TgIstekVm istek, CancellationToken ct = default);
        /// <summary>Birden çok öneriyi tek seferde önizler; aynı ürün iki grupta seçiliyse ikincisi hatalı olur.</summary>
        Task<TgTopluOnizlemeVm> TopluOnizleAsync(List<TgIstekVm> istekler, CancellationToken ct = default);
        /// <summary>Her grubu kendi işleminde (transaction) gruba alır; biri hata verirse diğerleri etkilenmez.</summary>
        Task<TgTopluSonucVm> TopluGrubaAlAsync(List<TgIstekVm> istekler, CancellationToken ct = default);
        Task<TgSonucVm> GruptanCikarAsync(int urunId, CancellationToken ct = default);
        Task<TgSonucVm> AdDegistirAsync(int anaTestId, string? ad, CancellationToken ct = default);
        /// <summary>
        /// Grubu siler: ürünler serbest kalır, ana test silinir. Grubun verileri (istatistik, gönderim,
        /// test seti, aylık hacim, SUT puanı, sayım/sipariş eşleşmesi) <paramref name="hedefUrunId"/>
        /// verilirse o ürüne taşınır, verilmezse silinir.
        /// </summary>
        /// <summary>
        /// Ürünü başka bir gruba taşır (sürükle-bırak). Yalnız ürünün grubu değişir; hiçbir kayıt
        /// taşınmaz ya da toplanmaz. Ürünün kendi sayım, sipariş ve istatistik kayıtları artık yeni
        /// grubun altında hesaplanır. <paramref name="hedefAnaTestId"/> boşsa ürün gruptan çıkar.
        /// </summary>
        Task<TgSonucVm> TasiAsync(int urunId, int? hedefAnaTestId, CancellationToken ct = default);
        Task<TgSonucVm> GrupSilAsync(int anaTestId, int? hedefUrunId, CancellationToken ct = default);
    }
}
