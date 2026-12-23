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
    }
}
