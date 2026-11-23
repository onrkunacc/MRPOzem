using System;
using System.ComponentModel.DataAnnotations;

namespace CRMOzem.Core.Models
{
    /// <summary>
    /// Kişiye özel sayfa yetkisi — rolden geleni değiştirir:
    ///   Izin = true  → rolü vermese de bu kişiye AÇ
    ///   Izin = false → rolü verse de bu kişiye KAPAT
    /// Satır yoksa rolden gelen geçerlidir. Yönetici'yi etkilemez.
    /// </summary>
    public class KullaniciSayfaYetkisi
    {
        public int ID { get; set; }

        [Required, MaxLength(450)]
        public string UserId { get; set; } = "";

        [Required, MaxLength(100)]
        public string SayfaAnahtari { get; set; } = "";

        public bool Izin { get; set; }
    }

    /// <summary>
    /// Hangi katalog sayfasının varsayılan yetkileri yazıldı? Her sayfa bir kez
    /// tohumlanır; Yönetici'nin sonradan kaldırdığı işaretler geri gelmez.
    /// </summary>
    public class YetkiTohumu
    {
        [Key, MaxLength(100)]
        public string SayfaAnahtari { get; set; } = "";
        public DateTime TarihUtc { get; set; } = DateTime.UtcNow;
    }
}
