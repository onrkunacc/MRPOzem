using CRMOzem.Core.ViewModels;

namespace CRMOzem.Business.Interfaces
{
    /// <summary>
    /// Hastane ihale takibi: ihale başında tanımlanan test sayıları, aylık istatistik girişindeki
    /// çalışılan testlerle (SUT koduna göre) birikimli düşülür; kalan test ve kalan puan hesaplanır.
    /// Lojistik hesaplarını etkilemez — istatistik verisini yalnızca okur.
    /// </summary>
    public interface IIhaleTakipService
    {
        Task<IhaleTakipIndexVm> IndexAsync(CancellationToken ct = default);

        // ── Tanım ──
        Task<IhaleTanimFormVm> YeniFormAsync(int? hospitalId, CancellationToken ct = default);
        Task<IhaleTanimFormVm?> DuzenleFormAsync(int hastaneIhaleId, CancellationToken ct = default);
        /// <summary>Test seçeneklerini, bağlanmamış testleri ve pasife düşecek ihaleyi doldurur (kaydetmez).</summary>
        Task FormuZenginlestirAsync(IhaleTanimFormVm vm, CancellationToken ct = default);
        /// <summary>Hastanenin test setinde olup hiçbir kaleme bağlı olmayan testler için kalem ekler (kaydetmez).</summary>
        Task TestSetindenDoldurAsync(IhaleTanimFormVm vm, CancellationToken ct = default);
        /// <summary>Testi bağlanmamış kalemlere test önerir: önce önceki ihalelerde aynı SUT koduna bağlanan testler,
        /// sonra test adı benzerliği. Önerilen sayısını döner (kaydetmez).</summary>
        Task<int> TestleriOnerAsync(IhaleTanimFormVm vm, CancellationToken ct = default);
        IhaleExcelOkuma ExcelOku(Stream dosya, string dosyaAdi);
        Task<IhaleKayitSonuc> KaydetAsync(IhaleTanimFormVm vm, string? kullaniciAd, CancellationToken ct = default);
        Task<bool> SilAsync(int hastaneIhaleId, CancellationToken ct = default);

        // ── Takip ──
        Task<IhaleTakipDetayVm?> DetayAsync(int hastaneIhaleId, DateTime? ay, CancellationToken ct = default);
        /// <summary>İhale başından sonAy'a kadar her ay bir sayfa + ÖZET sayfası (müşteri Excel'iyle aynı düzen).</summary>
        Task<(byte[] Icerik, string DosyaAdi)?> ExcelOlusturAsync(int hastaneIhaleId, DateTime? sonAy, CancellationToken ct = default);

        /// <summary>İstatistik giriş ekranı için: TestID → bağlı olduğu kalemin ihale miktarı ve kalanı (o ay dahil).</summary>
        Task<Dictionary<int, IhaleGirisBilgi>> GirisBilgileriAsync(int hospitalId, DateTime ay, CancellationToken ct = default);
    }
}
