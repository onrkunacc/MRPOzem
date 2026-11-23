using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CRMOzem.Core.Models
{
    public class Training
    {
        public int Id { get; set; } // eğitim kimliği


        [Required, MaxLength(200)]
        public string Title { get; set; } = string.Empty; // eğitim başlığı


        [MaxLength(500)]
        public string? Description { get; set; } // eğitim açıklaması 


        [Required]
        public DateTime TrainingDate { get; set; } // eğitim tarihi


        /// <summary>Online eğitimde eğitim adresi (video, Teams, sunum…). Diğer türlerde boş olabilir.</summary>
        [MaxLength(1000)]
        public string Link { get; set; } = string.Empty; // eğitim linki


        public bool IsPublished { get; set; } = false; // yayında mı


        public string CreatedBy { get; set; } = string.Empty; // eğitimi oluşturan kullanıcı
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow; // oluşturulma tarihi


        public ICollection<TrainingParticipation> Participations { get; set; } = new List<TrainingParticipation>(); // katılımlar
        public ICollection<TrainingQuestion>? Questions { get; set; } // eğitim soruları

        // ── Eğitim türü ve türe özel alanlar ────────────────────────
        /// <summary>"Online" (link + isteğe bağlı test), "Dokuman" (okudum-anladım onayı), "YuzYuze" (sınıf; yoklama İK'da).</summary>
        [Required, MaxLength(20)]
        public string Tur { get; set; } = EgitimTurleri.Online;

        /// <summary>Çalışanın tamamlaması gereken son gün (isteğe bağlı).</summary>
        public DateTime? SonTarih { get; set; }

        /// <summary>Yüz yüze: yer (salon, şube, adres).</summary>
        [MaxLength(200)]
        public string? Yer { get; set; }

        /// <summary>Yüz yüze: eğitmen.</summary>
        [MaxLength(150)]
        public string? Egitmen { get; set; }

        /// <summary>Yüz yüze: süre (dakika).</summary>
        public int? SureDakika { get; set; }

        /// <summary>Doküman: yüklenen dosyanın depolama anahtarı (IFileStorage).</summary>
        [MaxLength(400)]
        public string? DosyaKey { get; set; }

        [MaxLength(255)]
        public string? DosyaAdi { get; set; }

    }

    public static class EgitimTurleri
    {
        public const string Online = "Online";
        public const string Dokuman = "Dokuman";
        public const string YuzYuze = "YuzYuze";

        public static string Ad(string? tur) => tur switch
        {
            Dokuman => "Doküman okuma",
            YuzYuze => "Yüz yüze",
            _ => "Online"
        };

        public static string Ikon(string? tur) => tur switch
        {
            Dokuman => "fe-file-text",
            YuzYuze => "fe-users",
            _ => "fe-play-circle"
        };
    }
}
