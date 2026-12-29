using CRMOzem.Core.ViewModels;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace CRMOzem.Business.Interfaces
{
    /// <summary>
    /// Cihaz Takip (Faz 1): takip dosyaları, sözleşmeler ve faturalama planı, cihazlar ve
    /// yerleşimleri, tedarikçi müşteri no (Ship-to) eşleşmeleri.
    /// </summary>
    public interface ICihazTakipService
    {
        // Takip dosyası
        Task<TakipDosyasiListeVm> DosyalarAsync(int? tedarikciId, string? durum, CancellationToken ct = default);
        Task<TakipDosyasiFormVm?> DosyaFormAsync(int? id, CancellationToken ct = default);
        Task SeceneklerDoldurAsync(TakipDosyasiFormVm vm, CancellationToken ct = default);
        Task<CtSonuc> DosyaKaydetAsync(TakipDosyasiFormVm vm, string? kullanici, CancellationToken ct = default);
        Task<TakipDosyasiDetayVm?> DosyaDetayAsync(int id, DateTime? takvimBaslangic, CancellationToken ct = default);
        Task<CtSonuc> DosyaSilAsync(int id, CancellationToken ct = default);

        // Sözleşme + faturalama planı
        Task<SozlesmeFormVm?> SozlesmeFormAsync(int takipDosyasiId, int? sozlesmeId, CancellationToken ct = default);
        Task<bool> SozlesmeSecenekleriAsync(SozlesmeFormVm vm, CancellationToken ct = default);
        Task<CtSonuc> SozlesmeKaydetAsync(SozlesmeFormVm vm, string? kullanici, CancellationToken ct = default);
        Task<CtSonuc> SozlesmeSilAsync(int sozlesmeId, CancellationToken ct = default);
        /// <summary>Excel'deki kalemleri forma doldurur (kaydetmez). Hata/uyarılar vm'e yazılır.</summary>
        Task KalemExcelOkuAsync(SozlesmeFormVm vm, Stream dosya, string dosyaAdi, CancellationToken ct = default);

        Task<FaturalamaPlaniVm> PlanAsync(int yil, int? tedarikciId, int? hospitalId, bool kalemli, CancellationToken ct = default);

        // Cihaz
        Task<CtCihazListeVm> CihazlarAsync(int? tedarikciId, int? hospitalId, CancellationToken ct = default);
        Task<CtCihazFormVm?> CihazFormAsync(int? id, int? hospitalId, int? takipDosyasiId, CancellationToken ct = default);
        Task SeceneklerDoldurAsync(CtCihazFormVm vm, CancellationToken ct = default);
        Task<CtSonuc> CihazKaydetAsync(CtCihazFormVm vm, string? kullanici, CancellationToken ct = default);
        /// <summary>İhale dosyasından bir hastaneye aynı modelden birden çok cihaz ekler (her satırda bir seri no).</summary>
        Task<CtSonuc> CihazTopluEkleAsync(CtCihazTopluVm vm, string? kullanici, CancellationToken ct = default);
        Task<CtCihazDetayVm?> CihazDetayAsync(int id, CancellationToken ct = default);
        Task<CtSonuc> YerlestirAsync(CtYerlesimFormVm vm, string? kullanici, CancellationToken ct = default);
        Task<CtSonuc> YerlesimiKapatAsync(int yerlesimId, DateTime bitis, CancellationToken ct = default);
        Task<CtSonuc> YerlesimSilAsync(int yerlesimId, CancellationToken ct = default);
        Task<CtSonuc> CihazSilAsync(int id, CancellationToken ct = default);
        Task<CtCihazAktarimSonucVm> CihazExcelAktarAsync(Stream dosya, string dosyaAdi, int tedarikciId, string? kullanici, CancellationToken ct = default);

        // Müşteri no (Ship-to)
        Task<MusteriNoListeVm> MusteriNolarAsync(int? tedarikciId, CancellationToken ct = default);
        Task<CtSonuc> MusteriNoKaydetAsync(MusteriNoFormVm vm, string? kullanici, CancellationToken ct = default);
        Task<CtSonuc> MusteriNoSilAsync(int id, CancellationToken ct = default);
    }
}
