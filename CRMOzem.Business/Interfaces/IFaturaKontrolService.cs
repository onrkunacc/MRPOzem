using CRMOzem.Core.Enums;
using CRMOzem.Core.ViewModels;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace CRMOzem.Business.Interfaces
{
    /// <summary>
    /// Gelen tedarikçi faturaları: XML yükleme, tanım önerisi, aylık kontrol ve ay kapanışı.
    /// Kurallar FaturaKontrolMotoru'ndadır; bu servis veriyi toplar ve kararları saklar.
    /// </summary>
    public interface IFaturaKontrolService
    {
        Task<AyKontrolVm> AyKontrolAsync(DateTime? ay, int? tedarikciId, CancellationToken ct = default);

        Task<FkYuklemeVm> YuklemeFormAsync(int? tedarikciId, CancellationToken ct = default);
        Task<FkYuklemeVm> YukleAsync(int tedarikciId, IReadOnlyList<(string Ad, Stream Icerik)> dosyalar, string? kullanici, CancellationToken ct = default);

        /// <summary>Seçilenlerden yalnız şu an "uyuyor" olanları onaylar; onaylanan sayısını Id'de döner.</summary>
        Task<CtSonuc> TopluOnayAsync(int tedarikciId, DateTime ay, IReadOnlyCollection<int> faturaIdler, string? kullanici, CancellationToken ct = default);
        /// <summary>Kabul ve itirazda not zorunludur. <see cref="FaturaKarar.Yok"/> kararı geri alır.</summary>
        Task<CtSonuc> KararAsync(int faturaId, FaturaKarar karar, string? not, string? kullanici, CancellationToken ct = default);
        Task<CtSonuc> GelmeyenKararAsync(int tedarikciId, DateTime ay, IReadOnlyCollection<int> kalemIdler, GelmeyenKarar? karar, string? not, string? kullanici, CancellationToken ct = default);

        Task<CtSonuc> DonemDegistirAsync(int faturaId, DateTime ay, CancellationToken ct = default);
        Task<CtSonuc> KapsamAsync(int faturaId, bool kapsamDisi, CancellationToken ct = default);
        Task<CtSonuc> FaturaSilAsync(int faturaId, CancellationToken ct = default);

        Task<CtSonuc> AyKapatAsync(int tedarikciId, DateTime ay, string? kullanici, CancellationToken ct = default);
        Task<CtSonuc> AyAcAsync(int tedarikciId, DateTime ay, CancellationToken ct = default);

        Task<FkOnerilerVm> OnerilerAsync(int? tedarikciId, CancellationToken ct = default);
        Task<CtSonuc> OneriKaydetAsync(FkOneriKartVm kart, string? kullanici, CancellationToken ct = default);

        Task<FkMalzemelerVm> MalzemelerAsync(int? tedarikciId, CancellationToken ct = default);
        Task<CtSonuc> MalzemeKaydetAsync(FkMalzemeVm vm, string? kullanici, CancellationToken ct = default);

        Task<CtSonuc> SozlesmeDogrulaAsync(int sozlesmeId, bool dogrulandi, string? kullanici, CancellationToken ct = default);
    }
}
