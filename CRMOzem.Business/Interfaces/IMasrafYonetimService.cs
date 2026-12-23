using CRMOzem.Core.ViewModels;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CRMOzem.Business.Interfaces
{
    /// <summary>Masraf kategorileri, eski kayıtların sınıflandırılması ve şirket kartı kullanıcıları.</summary>
    public interface IMasrafYonetimService
    {
        Task<List<MkKategoriVm>> KategoriAgaciAsync(CancellationToken ct = default);
        Task<List<MkSecenekVm>> SeceneklerAsync(CancellationToken ct = default);
        /// <summary>Ekler ya da günceller; hata varsa mesajı döner.</summary>
        Task<string?> KategoriKaydetAsync(MkKaydetVm vm, CancellationToken ct = default);
        /// <summary>Kullanılmayan kategoriyi siler; kullanılıyorsa silmez ve mesaj döner.</summary>
        Task<string?> KategoriSilAsync(int id, CancellationToken ct = default);
        Task KategoriTasiAsync(int id, int yon, CancellationToken ct = default);

        Task<MsSayfaVm> SiniflandirmaAsync(string? guven, string? ara, CancellationToken ct = default);
        /// <summary>Seçilen grupları ve istisnaları uygular; güncellenen kalem sayısını döner.</summary>
        Task<int> SiniflandirmaUygulaAsync(MsUygulaVm vm, CancellationToken ct = default);

        Task<List<KartKullaniciVm>> KartKullanicilariAsync(CancellationToken ct = default);
        Task KartAyarlaAsync(string userId, bool kartVar, int? kesimGunu, CancellationToken ct = default);
        /// <summary>Masraf raporu olan herkesi kartlı işaretler; işaretlenen kişi sayısını döner.</summary>
        Task<int> MasrafGirenleriKartliYapAsync(CancellationToken ct = default);
    }
}
