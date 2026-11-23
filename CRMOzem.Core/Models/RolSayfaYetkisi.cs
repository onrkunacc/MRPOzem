using System.ComponentModel.DataAnnotations;

namespace CRMOzem.Core.Models
{
    /// <summary>
    /// Bir rolün bir sayfayı görebildiğini gösterir. Satır varsa rol o sayfayı
    /// menüde görür ve açabilir; yoksa sayfa menüden gizlenir ve kilitlenir.
    /// Sayfaların listesi kodda: <see cref="CRMOzem.Core.Yetki.SayfaKatalogu"/>.
    /// Yönetici rolü bu tablodan etkilenmez — her şeyi görür.
    /// </summary>
    public class RolSayfaYetkisi
    {
        public int ID { get; set; }

        /// <summary>AspNetRoles.Id</summary>
        [Required, MaxLength(450)]
        public string RoleId { get; set; } = "";

        /// <summary>SayfaKatalogu'ndaki anahtar, ör. "lojistik.dashboard".</summary>
        [Required, MaxLength(100)]
        public string SayfaAnahtari { get; set; } = "";
    }
}
