using CRMOzem.Core.Interfaces.Storage;
using CRMOzem.Core.Models;
using CRMOzem.DataAccess.Context;
using CRMOzem.Web.Egitim;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text;

namespace CRMOzem.Web.Controllers
{
    /// <summary>
    /// Çalışan tarafı — Eğitimlerim. Kişiye atanmış ve yayındaki eğitimler:
    ///   · Online  : "Eğitime git" (katılım kaydı) → test varsa test, yoksa "Tamamladım"
    ///   · Doküman : PDF sayfada açılır → "Okudum, anladım" onayı
    ///   · Yüz yüze: bilgi kartı + takvime ekle; katılımı İK yoklamayla işaretler
    /// </summary>
    [Authorize]
    public class EducationController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IFileStorage _dosya;

        public EducationController(ApplicationDbContext db, UserManager<ApplicationUser> userManager, IFileStorage dosya)
        {
            _db = db;
            _userManager = userManager;
            _dosya = dosya;
        }

        public async Task<IActionResult> Index(CancellationToken ct)
        {
            var u = await _userManager.GetUserAsync(User);
            if (u == null) return Challenge();
            var hepsi = await EgitimSorgu.KullaniciEgitimleriAsync(_db, u.Id, u.UserName!, ct);
            return View(new EgitimlerimVm
            {
                Bekleyen = hepsi.Where(k => !k.Bitti)
                    .OrderByDescending(k => k.Gecikti).ThenBy(k => k.Egitim.SonTarih ?? DateTime.MaxValue).ThenBy(k => k.Egitim.TrainingDate).ToList(),
                Biten = hepsi.Where(k => k.Bitti).OrderByDescending(k => k.TamamlanmaUtc ?? k.Egitim.TrainingDate).ToList()
            });
        }

        public async Task<IActionResult> Details(int id, CancellationToken ct)
        {
            var (u, kart) = await KartAsync(id, ct);
            if (kart == null) return NotFound();

            var vm = new EgitimDetayVm { Kart = kart };
            if (kart.Egitim.Tur == EgitimTurleri.Online)
            {
                vm.Sorular = await _db.TrainingQuestions.AsNoTracking().Where(q => q.TrainingId == id).OrderBy(q => q.Id).ToListAsync(ct);
                vm.Cevaplar = (await _db.TrainingAnswers.AsNoTracking().Where(a => a.TrainingId == id && a.UserId == u!.UserName).ToListAsync(ct))
                    .GroupBy(a => a.QuestionId).ToDictionary(g => g.Key, g => g.OrderByDescending(a => a.Id).First());
            }
            return View(vm);
        }

        /// <summary>Online: katılım kaydı açar ve eğitim adresine gönderir.</summary>
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Join(int id, CancellationToken ct)
        {
            var (u, kart) = await KartAsync(id, ct);
            if (kart == null || kart.Egitim.Tur != EgitimTurleri.Online) return NotFound();
            await KatilimAsync(id, u!.UserName!, ct);
            return Redirect(kart.Egitim.Link);
        }

        [HttpGet]
        public IActionResult Join(int id) => RedirectToAction(nameof(Details), new { id });

        /// <summary>Online (testsiz): "Tamamladım".</summary>
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Complete(int id, CancellationToken ct)
        {
            var (u, kart) = await KartAsync(id, ct);
            if (kart == null || kart.Egitim.Tur != EgitimTurleri.Online) return NotFound();
            if (kart.SoruSayisi > 0)
            {
                TempData["Error"] = "Bu eğitimi tamamlamak için testi çözün.";
                return RedirectToAction(nameof(Details), new { id });
            }
            var p = await KatilimAsync(id, u!.UserName!, ct);
            if (!p.IsCompleted) { p.IsCompleted = true; p.CompletedAt = DateTime.UtcNow; await _db.SaveChangesAsync(ct); }
            TempData["Success"] = "Eğitim tamamlandı olarak işaretlendi.";
            return RedirectToAction(nameof(Details), new { id });
        }

        /// <summary>Doküman: "Okudum, anladım".</summary>
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Onayla(int id, bool okudum, CancellationToken ct)
        {
            var (u, kart) = await KartAsync(id, ct);
            if (kart == null || kart.Egitim.Tur != EgitimTurleri.Dokuman) return NotFound();
            if (!okudum)
            {
                TempData["Error"] = "Onay için \"Okudum, anladım\" kutusunu işaretleyin.";
                return RedirectToAction(nameof(Details), new { id });
            }
            var p = await KatilimAsync(id, u!.UserName!, ct);
            if (!p.IsCompleted) { p.IsCompleted = true; p.CompletedAt = DateTime.UtcNow; await _db.SaveChangesAsync(ct); }
            TempData["Success"] = "Onayınız kaydedildi. Teşekkürler.";
            return RedirectToAction(nameof(Details), new { id });
        }

        /// <summary>Online test: cevap[soruId] = "A".."D". Bir kez çözülür.</summary>
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Sinav(int id, Dictionary<int, string>? cevap, CancellationToken ct)
        {
            var (u, kart) = await KartAsync(id, ct);
            if (kart == null || kart.Egitim.Tur != EgitimTurleri.Online) return NotFound();
            if (kart.Toplam.HasValue)
            {
                TempData["Error"] = "Bu testi daha önce çözdünüz.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var sorular = await _db.TrainingQuestions.AsNoTracking().Where(q => q.TrainingId == id).ToListAsync(ct);
            cevap ??= new();
            if (sorular.Count == 0 || sorular.Any(q => !cevap.TryGetValue(q.Id, out var c) || string.IsNullOrEmpty(c)))
            {
                TempData["Error"] = "Lütfen bütün soruları cevaplayın.";
                return RedirectToAction(nameof(Details), new { id });
            }

            foreach (var q in sorular)
                _db.TrainingAnswers.Add(new TrainingAnswer
                {
                    TrainingId = id,
                    QuestionId = q.Id,
                    UserId = u!.UserName!,
                    SelectedOption = cevap[q.Id],
                    IsCorrect = string.Equals(cevap[q.Id], q.CorrectOption, StringComparison.OrdinalIgnoreCase)
                });

            var p = await KatilimAsync(id, u!.UserName!, ct);
            p.IsCompleted = true;
            p.CompletedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);

            var dogru = sorular.Count(q => string.Equals(cevap[q.Id], q.CorrectOption, StringComparison.OrdinalIgnoreCase));
            TempData["Success"] = $"Test tamamlandı: {sorular.Count} sorudan {dogru} doğru.";
            return RedirectToAction(nameof(Details), new { id });
        }

        /// <summary>Doküman eğitiminin PDF'i (yalnızca atanmış kişiye).</summary>
        public async Task<IActionResult> Dosya(int id, CancellationToken ct)
        {
            var (_, kart) = await KartAsync(id, ct);
            if (kart?.Egitim.DosyaKey == null) return NotFound();
            var (akis, _, _) = await _dosya.OpenAsync(kart.Egitim.DosyaKey, ct);
            return File(akis, "application/pdf", enableRangeProcessing: true);
        }

        /// <summary>Yüz yüze eğitimi takvime ekle (.ics).</summary>
        public async Task<IActionResult> Takvim(int id, CancellationToken ct)
        {
            var (_, kart) = await KartAsync(id, ct);
            if (kart == null) return NotFound();
            var t = kart.Egitim;
            var bas = t.TrainingDate.ToUniversalTime();
            var bit = bas.AddMinutes(t.SureDakika is > 0 ? t.SureDakika.Value : 60);
            static string E(string? s) => (s ?? "").Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\r", "").Replace("\n", "\\n");
            var ics = new StringBuilder()
                .AppendLine("BEGIN:VCALENDAR").AppendLine("VERSION:2.0").AppendLine("PRODID:-//OZEM//Egitim//TR")
                .AppendLine("BEGIN:VEVENT")
                .AppendLine($"UID:ozem-egitim-{t.Id}@ozem")
                .AppendLine($"DTSTAMP:{DateTime.UtcNow:yyyyMMddTHHmmssZ}")
                .AppendLine($"DTSTART:{bas:yyyyMMddTHHmmssZ}")
                .AppendLine($"DTEND:{bit:yyyyMMddTHHmmssZ}")
                .AppendLine($"SUMMARY:{E(t.Title)}")
                .AppendLine($"LOCATION:{E(t.Yer)}")
                .AppendLine($"DESCRIPTION:{E((t.Egitmen != null ? "Eğitmen: " + t.Egitmen + "\n" : "") + t.Description)}")
                .AppendLine("END:VEVENT").AppendLine("END:VCALENDAR").ToString();
            return File(Encoding.UTF8.GetBytes(ics), "text/calendar", $"egitim-{t.Id}.ics");
        }

        // ── Yardımcılar ──────────────────────────────────────────

        private async Task<(ApplicationUser? User, EgitimKartVm? Kart)> KartAsync(int id, CancellationToken ct)
        {
            var u = await _userManager.GetUserAsync(User);
            if (u == null) return (null, null);
            var kartlar = await EgitimSorgu.KullaniciEgitimleriAsync(_db, u.Id, u.UserName!, ct);
            return (u, kartlar.FirstOrDefault(k => k.Egitim.Id == id));
        }

        private async Task<TrainingParticipation> KatilimAsync(int id, string userName, CancellationToken ct)
        {
            var p = await _db.TrainingParticipations.FirstOrDefaultAsync(x => x.TrainingId == id && x.UserId == userName, ct);
            if (p == null)
            {
                p = new TrainingParticipation { TrainingId = id, UserId = userName, JoinedAt = DateTime.UtcNow };
                _db.TrainingParticipations.Add(p);
                await _db.SaveChangesAsync(ct);
            }
            return p;
        }
    }
}
