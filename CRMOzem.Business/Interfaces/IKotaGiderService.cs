using CRMOzem.Core.Models;
using CRMOzem.Core.ViewModels;

namespace CRMOzem.Business.Interfaces
{
    /// <summary>
    /// Kota gider hesaplama: proforma fiyat listesi (kotaya bağlı tablo) × aylık stok Excel'i.
    /// </summary>
    public interface IKotaGiderService
    {
        Task<KotaGiderIndexVm> IndexAsync(int? kotaId, CancellationToken ct = default);
        Task<KotaGiderKotaVm?> KotaAsync(int kotaId, CancellationToken ct = default);

        // ── Proforma ──
        KotaExcelOkuma ProformaOku(Stream dosya, string dosyaAdi);
        Task<KotaProformaVm?> ProformaAsync(int kotaId, CancellationToken ct = default);
        Task<ProformaOnizlemeVm> ProformaOnizleAsync(int kotaId, KotaExcelOkuma okuma, CancellationToken ct = default);
        Task<ProformaKaydetSonuc> ProformaKaydetAsync(int kotaId, List<KotaExcelSatir> satirlar, bool listedeOlmayanlariSil, string? kullanici, CancellationToken ct = default);
        Task<string?> ProformaKalemKaydetAsync(int kotaId, int? kalemId, string refNo, string? urunAdi, decimal birimFiyatUsd, string? kullanici, CancellationToken ct = default);
        Task ProformaKalemSilAsync(int kotaId, int kalemId, string? kullanici, CancellationToken ct = default);
        Task<byte[]?> ProformaExcelAsync(int kotaId, CancellationToken ct = default);

        // ── Hesap ──
        KotaExcelOkuma StokOku(Stream dosya, string dosyaAdi);
        Task<KotaGiderHesap> HesaplaAsync(int kotaId, int yil, int ay, KotaExcelOkuma stok, string? kullanici, CancellationToken ct = default);
        Task<KotaGiderHesapVm?> HesapAsync(int hesapId, CancellationToken ct = default);
        Task<string?> HesapGuncelleAsync(int hesapId, List<KotaGiderKalemFiyat> fiyatlar, decimal? elleKur, DateTime? kurTarihi,
            bool elleFiyatlariProformayaIsle, string? aciklama, string? kullanici, CancellationToken ct = default);
        Task<int?> HesapSilAsync(int hesapId, CancellationToken ct = default);
        Task<(byte[] Dosya, string Ad)?> HesapExcelAsync(int hesapId, CancellationToken ct = default);

        /// <summary>Ay için varsayılan kur tarihi: geçmiş ayda ayın son günü, bu ay/gelecekte bugün.</summary>
        DateTime VarsayilanKurTarihi(int yil, int ay);
        Task<(decimal? Kur, DateTime? Tarih)> KurAsync(DateTime tarih, CancellationToken ct = default);
    }
}
