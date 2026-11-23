using ClosedXML.Excel;
using CRMOzem.Core.Interfaces.Storage;
using CRMOzem.Core.Models;
using CRMOzem.DataAccess.Context;
using CRMOzem.Web.Egitim;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMOzem.Web.Areas.InsanKaynaklari.Controllers
{
    /// <summary>
    /// İK — Eğitim yönetimi. Üç tür eğitim:
    ///   · Online     : link (video, Teams, sunum) + isteğe bağlı çoktan seçmeli test
    ///   · Doküman    : PDF yüklenir, çalışan okuyup "Okudum, anladım" onayı verir
    ///   · Yüz yüze   : yer, saat, eğitmen; katılım yoklamasını İK işaretler
    /// Atama kişi kişi; formda departmana göre toplu seçim var. Son tarih
    /// verilirse geciken çalışanlar ayrıca görünür.
    /// </summary>
    [Area("InsanKaynaklari")]
    [Authorize(Roles = "İnsan Kaynakları,Yönetici")]
    public class TrainingController : Controller
    {
        private const long AzamiDosya = 25 * 1024 * 1024;
        private readonly ApplicationDbContext _db;
        private readonly IFileStorage _dosya;
        private readonly ILogger<TrainingController> _logger;

        public TrainingController(ApplicationDbContext db, IFileStorage dosya, ILogger<TrainingController> logger)
        {
            _db = db;
            _dosya = dosya;
            _logger = logger;
        }

        // ═══ LİSTE ═══════════════════════════════════════════════

        [HttpGet]
        public async Task<IActionResult> List(string? tur, string? q)
        {
            var egitimler = await _db.Trainings.AsNoTracking().OrderByDescending(t => t.TrainingDate).ToListAsync();
            var vm = new IkEgitimListeVm
            {
                Tur = tur,
                Q = q,
                TurSayilari = egitimler.GroupBy(t => t.Tur).ToDictionary(g => g.Key, g => g.Count())
            };
            if (!string.IsNullOrEmpty(tur)) egitimler = egitimler.Where(t => t.Tur == tur).ToList();
            if (!string.IsNullOrWhiteSpace(q))
                egitimler = egitimler.Where(t => t.Title.Contains(q.Trim(), StringComparison.CurrentCultureIgnoreCase)
                                              || (t.Description ?? "").Contains(q.Trim(), StringComparison.CurrentCultureIgnoreCase)).ToList();

            var ids = egitimler.Select(t => t.Id).ToList();
            var atamalar = await (from v in _db.TrainingVisibleUsers
                                  join u in _db.Users on v.UserId equals u.Id
                                  where ids.Contains(v.TrainingId)
                                  select new { v.TrainingId, u.UserName }).ToListAsync();
            var katilimlar = await _db.TrainingParticipations.AsNoTracking().Where(p => ids.Contains(p.TrainingId)).ToListAsync();

            foreach (var t in egitimler)
            {
                var kisiler = atamalar.Where(a => a.TrainingId == t.Id).Select(a => a.UserName).ToList();
                var tamam = kisiler.Count(un => EgitimSorgu.DurumHesapla(t, katilimlar.FirstOrDefault(p => p.TrainingId == t.Id && p.UserId == un)) == EgitimDurumu.Tamamlandi);
                var gecikme = t.SonTarih.HasValue && t.SonTarih.Value.Date < DateTime.Today ? kisiler.Count - tamam : 0;
                vm.Satirlar.Add(new IkEgitimSatirVm { Egitim = t, Atanan = kisiler.Count, Tamamlayan = tamam, Geciken = gecikme });
            }
            return View(vm);
        }

        // ═══ YENİ / DÜZENLE ══════════════════════════════════════

        [HttpGet]
        public async Task<IActionResult> Create(string? tur)
        {
            var vm = new IkEgitimFormVm { Tur = TurGecerli(tur) };
            await KisileriDoldurAsync(vm);
            return View("Form", vm);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var t = await _db.Trainings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (t == null) return NotFound();

            var vm = new IkEgitimFormVm
            {
                Id = t.Id,
                Tur = t.Tur,
                Baslik = t.Title,
                Aciklama = t.Description,
                Tarih = t.TrainingDate,
                SonTarih = t.SonTarih,
                Link = t.Link,
                Yer = t.Yer,
                Egitmen = t.Egitmen,
                SureDakika = t.SureDakika,
                MevcutDosyaAdi = t.DosyaAdi,
                Yayinda = t.IsPublished,
                AtananIdler = await _db.TrainingVisibleUsers.Where(v => v.TrainingId == id).Select(v => v.UserId).ToListAsync(),
                Sorular = await _db.TrainingQuestions.AsNoTracking().Where(q => q.TrainingId == id).OrderBy(q => q.Id)
                    .Select(q => new SoruFormVm { Metin = q.QuestionText, A = q.OptionA, B = q.OptionB, C = q.OptionC, D = q.OptionD, Dogru = q.CorrectOption })
                    .ToListAsync(),
                SorularKilitli = await _db.TrainingAnswers.AnyAsync(a => a.TrainingId == id)
            };
            await KisileriDoldurAsync(vm);
            return View("Form", vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(30 * 1024 * 1024)]
        public async Task<IActionResult> Kaydet(IkEgitimFormVm vm, CancellationToken ct)
        {
            vm.Tur = TurGecerli(vm.Tur);
            Training? t = vm.Id is int id ? await _db.Trainings.FirstOrDefaultAsync(x => x.Id == id, ct) : null;
            if (vm.Id != null && t == null) return NotFound();

            var sorular = (vm.Sorular ?? new()).Where(s => !string.IsNullOrWhiteSpace(s.Metin)).ToList();

            if (vm.Tur == EgitimTurleri.Online)
            {
                if (string.IsNullOrWhiteSpace(vm.Link) || !Uri.TryCreate(vm.Link.Trim(), UriKind.Absolute, out _))
                    ModelState.AddModelError(nameof(vm.Link), "Online eğitim için geçerli bir adres (https://…) girin.");
                foreach (var s in sorular)
                    if (new[] { s.A, s.B, s.C, s.D }.Any(string.IsNullOrWhiteSpace))
                    { ModelState.AddModelError("", $"\"{s.Metin}\" sorusunun dört şıkkı da dolu olmalı."); break; }
            }
            if (vm.Tur == EgitimTurleri.Dokuman)
            {
                if (vm.Dosya == null && string.IsNullOrEmpty(t?.DosyaKey))
                    ModelState.AddModelError(nameof(vm.Dosya), "Okunacak dokümanı (PDF) yükleyin.");
                if (vm.Dosya != null && (vm.Dosya.Length > AzamiDosya || !vm.Dosya.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)))
                    ModelState.AddModelError(nameof(vm.Dosya), "Yalnızca PDF, en fazla 25 MB.");
            }
            if (vm.Tur == EgitimTurleri.YuzYuze && string.IsNullOrWhiteSpace(vm.Yer))
                ModelState.AddModelError(nameof(vm.Yer), "Yüz yüze eğitimin yerini yazın.");
            if (vm.SonTarih.HasValue && vm.SonTarih.Value.Date < vm.Tarih.Date)
                ModelState.AddModelError(nameof(vm.SonTarih), "Son tarih eğitim tarihinden önce olamaz.");
            ModelState.Remove(nameof(vm.Kisiler));

            if (!ModelState.IsValid)
            {
                vm.MevcutDosyaAdi = t?.DosyaAdi;
                vm.SorularKilitli = t != null && await _db.TrainingAnswers.AnyAsync(a => a.TrainingId == t.Id, ct);
                await KisileriDoldurAsync(vm);
                return View("Form", vm);
            }

            var yeni = t == null;
            if (yeni)
            {
                t = new Training { CreatedAt = DateTime.UtcNow, CreatedBy = User.Identity?.Name ?? "ik" };
                _db.Trainings.Add(t);
            }

            t!.Tur = vm.Tur;
            t.Title = vm.Baslik.Trim();
            t.Description = Bos(vm.Aciklama);
            t.TrainingDate = vm.Tarih;
            t.SonTarih = vm.SonTarih?.Date;
            t.IsPublished = vm.Yayinda;
            t.Link = vm.Tur == EgitimTurleri.Online ? vm.Link!.Trim() : (Bos(vm.Link) ?? "");
            t.Yer = vm.Tur == EgitimTurleri.YuzYuze ? Bos(vm.Yer) : null;
            t.Egitmen = vm.Tur == EgitimTurleri.YuzYuze ? Bos(vm.Egitmen) : null;
            t.SureDakika = vm.Tur == EgitimTurleri.YuzYuze ? vm.SureDakika : null;

            if (vm.Tur == EgitimTurleri.Dokuman && vm.Dosya != null)
            {
                await using var akis = vm.Dosya.OpenReadStream();
                t.DosyaKey = await _dosya.SaveAsync(Path.GetFileName(vm.Dosya.FileName), "application/pdf", akis, ct);
                t.DosyaAdi = Path.GetFileName(vm.Dosya.FileName);
            }

            await _db.SaveChangesAsync(ct);

            // Sorular: henüz cevap verilmemişse formdakiyle değiştir
            if (!await _db.TrainingAnswers.AnyAsync(a => a.TrainingId == t.Id, ct))
            {
                _db.TrainingQuestions.RemoveRange(_db.TrainingQuestions.Where(q => q.TrainingId == t.Id));
                if (vm.Tur == EgitimTurleri.Online)
                    _db.TrainingQuestions.AddRange(sorular.Select(s => new TrainingQuestion
                    {
                        TrainingId = t.Id,
                        QuestionText = s.Metin!.Trim(),
                        OptionA = s.A!.Trim(),
                        OptionB = s.B!.Trim(),
                        OptionC = s.C!.Trim(),
                        OptionD = s.D!.Trim(),
                        CorrectOption = "ABCD".Contains(s.Dogru) ? s.Dogru : "A"
                    }));
            }

            // Atamalar
            var istenen = (vm.AtananIdler ?? new()).Distinct().ToHashSet();
            var mevcut = await _db.TrainingVisibleUsers.Where(v => v.TrainingId == t.Id).ToListAsync(ct);
            _db.TrainingVisibleUsers.RemoveRange(mevcut.Where(m => !istenen.Contains(m.UserId)));
            var olan = mevcut.Select(m => m.UserId).ToHashSet();
            _db.TrainingVisibleUsers.AddRange(istenen.Where(u => !olan.Contains(u)).Select(u => new TrainingVisibleUser { TrainingId = t.Id, UserId = u }));

            await _db.SaveChangesAsync(ct);

            TempData["Success"] = yeni ? $"\"{t.Title}\" oluşturuldu ve {istenen.Count} kişiye atandı." : $"\"{t.Title}\" güncellendi.";
            return RedirectToAction(nameof(Detay), new { id = t.Id });
        }

        // ═══ DETAY / YOKLAMA ═════════════════════════════════════

        [HttpGet]
        public async Task<IActionResult> Detay(int id)
        {
            var vm = await DetayYukleAsync(id);
            return vm == null ? NotFound() : View(vm);
        }

        [HttpGet]
        public IActionResult Report(int? trainingId) =>
            trainingId.HasValue ? RedirectToAction(nameof(Detay), new { id = trainingId }) : RedirectToAction(nameof(List));

        /// <summary>Yüz yüze eğitim yoklaması. y[userId] = "1" katıldı, "0" katılmadı, "" işaretlenmedi.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Yoklama(int id, Dictionary<string, string>? y, CancellationToken ct)
        {
            var t = await _db.Trainings.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (t == null) return NotFound();

            var atananlar = await (from v in _db.TrainingVisibleUsers
                                   join u in _db.Users on v.UserId equals u.Id
                                   where v.TrainingId == id
                                   select new { u.Id, u.UserName }).ToListAsync(ct);
            var katilimlar = await _db.TrainingParticipations.Where(p => p.TrainingId == id).ToListAsync(ct);
            var isaretleyen = User.Identity?.Name ?? "İK";
            int n = 0;

            foreach (var kisi in atananlar.Where(x => x.UserName != null))
            {
                var un = kisi.UserName!;
                var deger = y != null && y.TryGetValue(kisi.Id, out var d) ? d : "";
                bool? yeni = deger == "1" ? true : deger == "0" ? false : null;
                var p = katilimlar.FirstOrDefault(x => x.UserId == un);

                if (p == null && yeni == null) continue;
                if (p == null)
                {
                    p = new TrainingParticipation { TrainingId = id, UserId = un, JoinedAt = DateTime.UtcNow };
                    _db.TrainingParticipations.Add(p);
                }
                if (p.YoklamaKatildi == yeni) continue;

                p.YoklamaKatildi = yeni;
                p.YoklamaIsaretleyen = yeni == null ? null : isaretleyen;
                p.IsCompleted = yeni == true;
                p.CompletedAt = yeni == true ? (t.TrainingDate.ToUniversalTime()) : null;
                n++;
            }
            await _db.SaveChangesAsync(ct);
            TempData["Success"] = n == 0 ? "Değişiklik yok." : $"Yoklama kaydedildi ({n} kişi).";
            return RedirectToAction(nameof(Detay), new { id });
        }

        // ═══ YAYIN / SİL ═════════════════════════════════════════

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TogglePublish(int id, CancellationToken ct)
        {
            var t = await _db.Trainings.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (t == null) return NotFound();
            t.IsPublished = !t.IsPublished;
            await _db.SaveChangesAsync(ct);
            TempData["Success"] = t.IsPublished ? "Eğitim yayına alındı — atanan kişiler görür." : "Eğitim yayından kaldırıldı.";
            return RedirectToAction(nameof(Detay), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id, CancellationToken ct)
        {
            var t = await _db.Trainings.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (t == null) return NotFound();
            try
            {
                _db.TrainingAnswers.RemoveRange(_db.TrainingAnswers.Where(a => a.TrainingId == id));
                _db.TrainingResults.RemoveRange(_db.TrainingResults.Where(a => a.TrainingId == id));
                _db.TrainingQuestions.RemoveRange(_db.TrainingQuestions.Where(a => a.TrainingId == id));
                _db.TrainingVisibleUsers.RemoveRange(_db.TrainingVisibleUsers.Where(a => a.TrainingId == id));
                _db.TrainingParticipations.RemoveRange(_db.TrainingParticipations.Where(a => a.TrainingId == id));
                _db.Trainings.Remove(t);
                await _db.SaveChangesAsync(ct);
                TempData["Success"] = $"\"{t.Title}\" silindi.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Eğitim silinemedi");
                TempData["Error"] = "Eğitim silinemedi: " + ex.GetBaseException().Message;
                return RedirectToAction(nameof(Detay), new { id });
            }
            return RedirectToAction(nameof(List));
        }

        // ═══ DOSYA / DIŞA AKTARIM ════════════════════════════════

        [HttpGet]
        public async Task<IActionResult> Dosya(int id, CancellationToken ct)
        {
            var t = await _db.Trainings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
            if (t?.DosyaKey == null) return NotFound();
            var (akis, tur, ad) = await _dosya.OpenAsync(t.DosyaKey, ct);
            return File(akis, "application/pdf", enableRangeProcessing: true);
        }

        [HttpGet]
        public async Task<IActionResult> Excel(int id)
        {
            var vm = await DetayYukleAsync(id);
            if (vm == null) return NotFound();
            var t = vm.Egitim;

            using var wb = new XLWorkbook();
            var s = wb.Worksheets.Add("Katılım");
            s.Cell(1, 1).Value = t.Title;
            s.Cell(1, 1).Style.Font.Bold = true; s.Cell(1, 1).Style.Font.FontSize = 13;
            s.Cell(2, 1).Value = $"{EgitimTurleri.Ad(t.Tur)} · {t.TrainingDate:dd.MM.yyyy HH:mm}" + (t.SonTarih.HasValue ? $" · Son tarih {t.SonTarih:dd.MM.yyyy}" : "");
            string[] b = { "Ad Soyad", "Unvan", "Departman", "Durum", "Tamamlanma", "Test" };
            for (int c = 0; c < b.Length; c++) s.Cell(4, c + 1).Value = b[c];
            int r = 5;
            foreach (var k in vm.Katilimcilar)
            {
                s.Cell(r, 1).Value = k.Ad; s.Cell(r, 2).Value = k.Unvan; s.Cell(r, 3).Value = k.Departman;
                s.Cell(r, 4).Value = EgitimMetin.Durum(k.Durum, t.Tur) + (k.Gecikti ? " (gecikti)" : "");
                if (k.TamamlanmaUtc.HasValue) { s.Cell(r, 5).Value = k.TamamlanmaUtc.Value.ToLocalTime(); s.Cell(r, 5).Style.DateFormat.Format = "dd.MM.yyyy"; }
                if (k.Toplam.HasValue) s.Cell(r, 6).Value = $"{k.Dogru}/{k.Toplam}";
                r++;
            }
            var bas = s.Range(4, 1, 4, b.Length);
            bas.Style.Font.Bold = true; bas.Style.Fill.BackgroundColor = XLColor.FromHtml("#E6F2F3");
            s.Columns().AdjustToContents(1, 200, 8, 45);
            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            var dosyaAdi = new string(t.Title.Where(ch => !Path.GetInvalidFileNameChars().Contains(ch)).ToArray());
            return File(ms.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"Egitim-{dosyaAdi}.xlsx");
        }

        // ═══ Yardımcılar ═════════════════════════════════════════

        private async Task<IkEgitimDetayVm?> DetayYukleAsync(int id)
        {
            var t = await _db.Trainings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (t == null) return null;

            var kisiler = await (from v in _db.TrainingVisibleUsers
                                 join u in _db.Users on v.UserId equals u.Id
                                 where v.TrainingId == id
                                 select new { u.Id, u.UserName, u.FullName, u.Title, u.Departman }).ToListAsync();
            var katilimlar = await _db.TrainingParticipations.AsNoTracking().Where(p => p.TrainingId == id).ToListAsync();
            var cevaplar = await _db.TrainingAnswers.AsNoTracking().Where(a => a.TrainingId == id)
                .Select(a => new { a.UserId, a.QuestionId, a.IsCorrect, a.Id }).ToListAsync();

            var vm = new IkEgitimDetayVm
            {
                Egitim = t,
                SoruSayisi = await _db.TrainingQuestions.CountAsync(q => q.TrainingId == id)
            };
            foreach (var k in kisiler)
            {
                var p = katilimlar.FirstOrDefault(x => x.UserId == k.UserName);
                var c = cevaplar.Where(x => x.UserId == k.UserName).GroupBy(x => x.QuestionId)
                    .Select(g => g.OrderByDescending(x => x.Id).First()).ToList();
                var durum = EgitimSorgu.DurumHesapla(t, p);
                vm.Katilimcilar.Add(new IkKatilimciVm
                {
                    UserId = k.Id,
                    UserName = k.UserName ?? "",
                    Ad = k.FullName,
                    Unvan = k.Title,
                    Departman = k.Departman,
                    Durum = durum,
                    KatilimUtc = p?.JoinedAt,
                    TamamlanmaUtc = p?.CompletedAt,
                    Yoklama = p?.YoklamaKatildi,
                    YoklamaIsaretleyen = p?.YoklamaIsaretleyen,
                    Dogru = c.Count > 0 ? c.Count(x => x.IsCorrect) : null,
                    Toplam = c.Count > 0 ? c.Count : null,
                    Gecikti = durum != EgitimDurumu.Tamamlandi && durum != EgitimDurumu.Katilmadi
                              && t.SonTarih.HasValue && t.SonTarih.Value.Date < DateTime.Today
                });
            }
            vm.Katilimcilar = vm.Katilimcilar.OrderBy(k => k.Durum == EgitimDurumu.Tamamlandi).ThenBy(k => k.Ad).ToList();
            return vm;
        }

        private async Task KisileriDoldurAsync(IkEgitimFormVm vm)
        {
            vm.Kisiler = await _db.Users.AsNoTracking()
                .Where(u => u.IsApproved && (u.IstenCikisTarihi == null || u.IstenCikisTarihi > DateTime.Today))
                .OrderBy(u => u.Departman).ThenBy(u => u.FullName)
                .Select(u => new KisiSecimVm { Id = u.Id, Ad = u.FullName, Unvan = u.Title, Departman = u.Departman })
                .ToListAsync();
        }

        private static string TurGecerli(string? tur) =>
            tur == EgitimTurleri.Dokuman || tur == EgitimTurleri.YuzYuze ? tur : EgitimTurleri.Online;

        private static string? Bos(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
    }
}
