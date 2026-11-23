using CRMOzem.Core.Models;
using CRMOzem.DataAccess.Context;
using Microsoft.EntityFrameworkCore;

namespace CRMOzem.Web.Egitim
{
    /// <summary>
    /// Eğitim durumlarını tek yerden hesaplar (Eğitimlerim, ana sayfa, İK detay).
    /// Not: TrainingParticipations / TrainingAnswers tablolarında UserId alanı
    /// tarihsel olarak KULLANICI ADI tutar; atama (TrainingVisibleUsers) ise Id tutar.
    /// </summary>
    public static class EgitimSorgu
    {
        public static EgitimDurumu DurumHesapla(Training t, TrainingParticipation? p)
        {
            if (t.Tur == EgitimTurleri.YuzYuze)
            {
                if (p?.YoklamaKatildi == true) return EgitimDurumu.Tamamlandi;
                if (p?.YoklamaKatildi == false) return EgitimDurumu.Katilmadi;
                return t.TrainingDate.Date < DateTime.Today ? EgitimDurumu.YoklamaBekliyor : EgitimDurumu.Bekliyor;
            }
            if (p == null) return EgitimDurumu.Bekliyor;
            return p.IsCompleted ? EgitimDurumu.Tamamlandi : EgitimDurumu.Basladi;
        }

        /// <summary>Kişiye atanmış, yayındaki eğitimler ve durumları.</summary>
        public static async Task<List<EgitimKartVm>> KullaniciEgitimleriAsync(ApplicationDbContext db, string userId, string userName, CancellationToken ct = default)
        {
            var ids = db.TrainingVisibleUsers.Where(v => v.UserId == userId).Select(v => v.TrainingId);
            var egitimler = await db.Trainings.AsNoTracking()
                .Where(t => t.IsPublished && ids.Contains(t.Id))
                .ToListAsync(ct);
            var tIds = egitimler.Select(t => t.Id).ToList();

            var katilimlar = await db.TrainingParticipations.AsNoTracking()
                .Where(p => p.UserId == userName && tIds.Contains(p.TrainingId)).ToListAsync(ct);
            var soruSayilari = await db.TrainingQuestions.AsNoTracking()
                .Where(q => tIds.Contains(q.TrainingId)).GroupBy(q => q.TrainingId)
                .Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct);
            var cevaplar = await db.TrainingAnswers.AsNoTracking()
                .Where(a => a.UserId == userName && tIds.Contains(a.TrainingId))
                .Select(a => new { a.TrainingId, a.QuestionId, a.IsCorrect, a.Id }).ToListAsync(ct);

            return egitimler.Select(t =>
            {
                var p = katilimlar.FirstOrDefault(x => x.TrainingId == t.Id);
                var c = cevaplar.Where(x => x.TrainingId == t.Id)
                    .GroupBy(x => x.QuestionId).Select(g => g.OrderByDescending(x => x.Id).First()).ToList();
                return new EgitimKartVm
                {
                    Egitim = t,
                    Durum = DurumHesapla(t, p),
                    TamamlanmaUtc = p?.CompletedAt,
                    SoruSayisi = soruSayilari.FirstOrDefault(x => x.Key == t.Id)?.N ?? 0,
                    Dogru = c.Count > 0 ? c.Count(x => x.IsCorrect) : null,
                    Toplam = c.Count > 0 ? c.Count : null
                };
            }).ToList();
        }
    }
}
