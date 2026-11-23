using ClosedXML.Excel;
using CRMOzem.Core.Enums;
using CRMOzem.Core.Interfaces.Inventory;
using CRMOzem.Core.Inventory;
using CRMOzem.Core.Models;
using CRMOzem.DataAccess.Context;
using CRMOzem.Web.Areas.IT.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using System.Globalization;

namespace CRMOzem.Web.Areas.IT.Controllers
{
    /// <summary>
    /// Zimmetler: kimde ne var, zimmet ver, iade al, devret, hareketler, tutanak.
    ///
    /// ÇİFT KAYIT DÜZELTMESİ: Eski ekranda form hem fetch ile hem de tarayıcının
    /// kendi gönderimiyle iki kez gidiyordu ("onsubmit" async fonksiyon Promise
    /// döndürdüğü için gönderim iptal olmuyordu). Artık:
    ///   · Normal form gönderimi + kaydettikten sonra yönlendirme (PRG),
    ///   · Tek kullanımlık form anahtarı (aynı form ikinci kez işlenmez),
    ///   · İşlem içinde "bu cihaz zaten açık zimmette mi?" kontrolü,
    ///   · Veritabanında: bir cihaz için en fazla bir açık zimmet (benzersiz indeks).
    /// </summary>
    [Area("IT")]
    [Authorize(Roles = "IT")]
    public class ZimmetController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IMemoryCache _cache;
        private static readonly CultureInfo Tr = new("tr-TR");

        public ZimmetController(ApplicationDbContext db, UserManager<ApplicationUser> userManager, IMemoryCache cache)
        {
            _db = db;
            _userManager = userManager;
            _cache = cache;
        }

        // ═══ KİMDE NE VAR ════════════════════════════════════════

        public async Task<IActionResult> Index(string? q, string? kategori)
        {
            var kalemler = await AktifKalemlerAsync();
            var ayrilanlar = await AyrilanAssigneeIdleriAsync();

            if (!string.IsNullOrWhiteSpace(kategori))
                kalemler = kalemler.Where(k => k.Cihaz.Category == kategori).ToList();
            if (!string.IsNullOrWhiteSpace(q))
            {
                var a = q.Trim();
                bool I(string? s) => s != null && s.Contains(a, StringComparison.CurrentCultureIgnoreCase);
                kalemler = kalemler.Where(k => I(k.Kisi) || I(k.KisiUnvan) || I(k.KisiBirim) || I(k.Cihaz.Brand) || I(k.Cihaz.Model)
                                             || I(k.Cihaz.Category) || I(k.Cihaz.SerialNumber) || I(k.Cihaz.InventoryTag)
                                             || I(k.Cihaz.ImeiNo) || I(k.Not)).ToList();
            }

            var vm = new ZimmetListeVm
            {
                Q = q,
                Kategori = kategori,
                KategoriSecenek = await _db.Assets.AsNoTracking().Select(x => x.Category).Distinct().OrderBy(x => x).ToListAsync(),
                Kisiler = kalemler.GroupBy(k => k.AssigneeId)
                    .Select(g => new ZimmetKisiOzetVm
                    {
                        AssigneeId = g.Key,
                        Kisi = g.First().Kisi,
                        Unvan = g.First().KisiUnvan,
                        Birim = g.First().KisiBirim,
                        Ayrildi = ayrilanlar.Contains(g.Key),
                        Kalemler = g.OrderBy(x => x.Cihaz.Category).ThenBy(x => x.VerilisUtc).ToList()
                    })
                    .OrderByDescending(k => k.Ayrildi).ThenBy(k => k.Kisi, StringComparer.Create(Tr, true))
                    .ToList()
            };
            return View(vm);
        }

        // ═══ KİŞİ ════════════════════════════════════════════════

        public async Task<IActionResult> Kisi(int id)
        {
            var kisi = await _db.Assignees.AsNoTracking().Include(a => a.User).FirstOrDefaultAsync(a => a.Id == id);
            if (kisi == null) return NotFound();

            var kalemler = await KalemSorgu().Where(i => i.Assignment!.AssigneeId == id).ToListAsync();
            var vm = new ZimmetKisiVm
            {
                Kisi = kisi,
                Ayrildi = kisi.User?.IstenCikisTarihi != null && kisi.User.IstenCikisTarihi <= DateTime.Today,
                Aktif = kalemler.Where(k => k.ReturnedAtUtc == null).Select(Donustur).OrderBy(k => k.VerilisUtc).ToList(),
                Gecmis = kalemler.Where(k => k.ReturnedAtUtc != null).Select(Donustur).OrderByDescending(k => k.IadeUtc).ToList()
            };

            var zimmetler = await _db.Assignments.AsNoTracking().Where(a => a.AssigneeId == id)
                .OrderByDescending(a => a.AssignedAtUtc)
                .Select(a => new { a.Id, a.AssignedAtUtc, N = a.Items.Count }).ToListAsync();
            var ids = zimmetler.Select(z => z.Id).ToList();
            var belgeler = await _db.Documents.AsNoTracking().Where(d => ids.Contains(d.AssignmentId)).OrderByDescending(d => d.CreatedAtUtc).ToListAsync();
            vm.Tutanaklar = zimmetler.Select(z => (z.Id, z.AssignedAtUtc, z.N, belgeler.Where(b => b.AssignmentId == z.Id).ToList())).ToList();

            ViewBag.KisiSecenekleri = (await KisiSecenekleriAsync()).Where(s => s.Deger != $"a:{id}").ToList();

            return View(vm);
        }

        // ═══ ZİMMET VER ══════════════════════════════════════════

        public async Task<IActionResult> Ver(string? kisi, int? cihaz)
        {
            var vm = new ZimmetVerVm { Kisi = kisi, FormAnahtari = Guid.NewGuid().ToString("N") };
            if (cihaz.HasValue) vm.CihazIdleri.Add(cihaz.Value);
            await VerDoldurAsync(vm);
            return View(vm);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Ver(ZimmetVerVm vm)
        {
            // Aynı form ikinci kez gelirse (çift tıklama, geri+yenile) işleme alma
            var anahtar = "zimmet-form:" + (vm.FormAnahtari ?? "");
            if (!string.IsNullOrEmpty(vm.FormAnahtari) && _cache.TryGetValue(anahtar, out int oncekiKisi))
                return RedirectToAction(nameof(Kisi), new { id = oncekiKisi });

            if (vm.CihazIdleri.Count == 0) ModelState.AddModelError("", "En az bir cihaz seçin.");
            if (!vm.YeniKisi && string.IsNullOrEmpty(vm.Kisi)) ModelState.AddModelError("", "Zimmetlenecek kişiyi seçin.");
            if (vm.YeniKisi && string.IsNullOrWhiteSpace(vm.YeniAd)) ModelState.AddModelError("", "Yeni kişinin adını yazın.");
            if (vm.Tarih.Date > DateTime.Today) ModelState.AddModelError("", "Zimmet tarihi ileri bir gün olamaz.");
            if (!ModelState.IsValid) { await VerDoldurAsync(vm); return View(vm); }

            var strategy = _db.Database.CreateExecutionStrategy();
            string? hata = null;
            int assigneeId = 0;

            await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await _db.Database.BeginTransactionAsync();

                var ids = vm.CihazIdleri.Distinct().ToList();
                var cihazlar = await _db.Assets.Where(a => ids.Contains(a.Id)).ToListAsync();
                var acikta = await _db.AssignmentItems.Where(i => ids.Contains(i.AssetId) && i.ReturnedAtUtc == null)
                    .Select(i => i.AssetId).ToListAsync();

                if (cihazlar.Count != ids.Count) { hata = "Seçilen cihazlardan biri bulunamadı."; return; }
                var dolu = cihazlar.Where(c => acikta.Contains(c.Id) || c.Status == AssetStatus.Retired).ToList();
                if (dolu.Count > 0)
                {
                    hata = "Şu cihaz(lar) zaten zimmette ya da hurdada: " + string.Join(", ", dolu.Select(ItMetin.CihazAdi));
                    return;
                }

                assigneeId = await AssigneeBulVeyaOlusturAsync(vm);
                if (assigneeId == 0) { hata = "Kişi bulunamadı."; return; }

                var verilis = vm.Tarih.Date == DateTime.Today ? DateTime.UtcNow : DateTime.SpecifyKind(vm.Tarih.Date.AddHours(9), DateTimeKind.Local).ToUniversalTime();
                var zimmet = new Assignment { AssigneeId = assigneeId, AssignedAtUtc = verilis, Notes = NotOlustur(vm) };
                foreach (var c in cihazlar)
                {
                    zimmet.Items.Add(new AssignmentItem { AssetId = c.Id, ConditionOut = Bos(vm.TeslimDurumu) });
                    c.Status = AssetStatus.InUse;
                }
                _db.Assignments.Add(zimmet);
                await _db.SaveChangesAsync();
                await tx.CommitAsync();
            });

            if (hata != null)
            {
                ModelState.AddModelError("", hata);
                await VerDoldurAsync(vm);
                return View(vm);
            }

            if (!string.IsNullOrEmpty(vm.FormAnahtari))
                _cache.Set(anahtar, assigneeId, TimeSpan.FromHours(2));

            TempData["Basari"] = $"{vm.CihazIdleri.Count} cihaz zimmetlendi. Tutanağı aşağıdan oluşturabilirsiniz.";
            return RedirectToAction(nameof(Kisi), new { id = assigneeId });
        }

        // ═══ İADE / DEVİR ════════════════════════════════════════

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Iade(int itemId, string? durum, DateTime? tarih, bool ariza = false, string? donus = null)
        {
            var item = await _db.AssignmentItems.Include(i => i.Asset).Include(i => i.Assignment).FirstOrDefaultAsync(i => i.Id == itemId);
            if (item == null) return NotFound();

            if (item.ReturnedAtUtc == null)
            {
                item.ReturnedAtUtc = TarihUtc(tarih);
                item.ConditionIn = Bos(durum);
                if (item.Asset != null) item.Asset.Status = ariza ? AssetStatus.Repair : AssetStatus.Available;
                await _db.SaveChangesAsync();
                TempData["Basari"] = $"{(item.Asset != null ? ItMetin.CihazAdi(item.Asset) : "Cihaz")} iade alındı.";
            }
            return Donus(donus, item.Assignment!.AssigneeId);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> TumunuIade(int assigneeId, string? durum)
        {
            var items = await _db.AssignmentItems.Include(i => i.Asset)
                .Where(i => i.Assignment!.AssigneeId == assigneeId && i.ReturnedAtUtc == null).ToListAsync();
            foreach (var i in items)
            {
                i.ReturnedAtUtc = DateTime.UtcNow;
                i.ConditionIn = Bos(durum);
                if (i.Asset != null) i.Asset.Status = AssetStatus.Available;
            }
            await _db.SaveChangesAsync();
            TempData["Basari"] = $"{items.Count} cihaz iade alındı.";
            return RedirectToAction(nameof(Kisi), new { id = assigneeId });
        }

        /// <summary>Cihazı iade alıp aynı anda başka kişiye zimmetler.</summary>
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Devret(int itemId, string kisi, string? not)
        {
            var item = await _db.AssignmentItems.Include(i => i.Asset).Include(i => i.Assignment).FirstOrDefaultAsync(i => i.Id == itemId);
            if (item == null || item.ReturnedAtUtc != null || item.Asset == null)
            {
                TempData["Hata"] = "Bu cihaz artık zimmette değil.";
                return RedirectToAction(nameof(Index));
            }
            var eski = item.Assignment!.AssigneeId;

            var strategy = _db.Database.CreateExecutionStrategy();
            int yeniId = 0;
            await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await _db.Database.BeginTransactionAsync();
                yeniId = await AssigneeBulVeyaOlusturAsync(new ZimmetVerVm { Kisi = kisi });
                if (yeniId == 0 || yeniId == eski) return;

                item.ReturnedAtUtc = DateTime.UtcNow;
                item.ConditionIn = "Devredildi";
                await _db.SaveChangesAsync();   // önce kapat: açık zimmet indeksi çakışmasın

                var z = new Assignment { AssigneeId = yeniId, Notes = Bos(not) };
                z.Items.Add(new AssignmentItem { AssetId = item.AssetId, ConditionOut = item.ConditionOut });
                _db.Assignments.Add(z);
                await _db.SaveChangesAsync();
                await tx.CommitAsync();
            });

            if (yeniId == 0 || yeniId == eski)
            {
                TempData["Hata"] = "Devredilecek kişiyi seçin.";
                return RedirectToAction(nameof(Kisi), new { id = eski });
            }
            TempData["Basari"] = $"{ItMetin.CihazAdi(item.Asset)} devredildi.";
            return RedirectToAction(nameof(Kisi), new { id = yeniId });
        }

        // ═══ TUTANAK ═════════════════════════════════════════════

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Tutanak(int assignmentId, [FromServices] IAssignmentPdfService pdf)
        {
            var z = await _db.Assignments.AsNoTracking().FirstOrDefaultAsync(a => a.Id == assignmentId);
            if (z == null) return NotFound();
            try
            {
                var (fileKey, fileName) = await pdf.CreateAndStoreAsync(assignmentId, HttpContext.RequestAborted);
                _db.Documents.Add(new Document { AssignmentId = assignmentId, FileKey = fileKey, FileName = fileName, ContentType = "application/pdf" });
                await _db.SaveChangesAsync();
                TempData["Basari"] = "Zimmet tutanağı oluşturuldu.";
            }
            catch (Exception ex)
            {
                TempData["Hata"] = "Tutanak oluşturulamadı: " + ex.GetBaseException().Message;
            }
            return RedirectToAction(nameof(Kisi), new { id = z.AssigneeId });
        }

        /// <summary>Kaydedilmiş zimmet tutanağını indir.</summary>
        [HttpGet]
        public async Task<IActionResult> TutanakIndir(int docId, [FromServices] CRMOzem.Core.Interfaces.Storage.IFileStorage dosya, CancellationToken ct)
        {
            var d = await _db.Documents.AsNoTracking().FirstOrDefaultAsync(x => x.Id == docId, ct);
            if (d == null) return NotFound();
            var (akis, tur, ad) = await dosya.OpenAsync(d.FileKey, ct);
            return File(akis, string.IsNullOrEmpty(d.ContentType) ? tur : d.ContentType, d.FileName ?? ad);
        }

        // ═══ HAREKETLER ══════════════════════════════════════════

        public async Task<IActionResult> Hareketler(DateTime? bas, DateTime? bit, string? q)
        {
            var b = (bas ?? DateTime.Today.AddMonths(-3)).Date;
            var e = (bit ?? DateTime.Today).Date;
            var bUtc = b.ToUniversalTime(); var eUtc = e.AddDays(1).ToUniversalTime();

            var kalemler = await KalemSorgu()
                .Where(i => (i.Assignment!.AssignedAtUtc >= bUtc && i.Assignment.AssignedAtUtc < eUtc)
                         || (i.ReturnedAtUtc >= bUtc && i.ReturnedAtUtc < eUtc))
                .ToListAsync();

            var hareketler = new List<ZimmetHareketVm>();
            foreach (var i in kalemler)
            {
                var kisi = i.Assignment!.Assignee!.FullName;
                if (i.Assignment.AssignedAtUtc >= bUtc && i.Assignment.AssignedAtUtc < eUtc)
                    hareketler.Add(new ZimmetHareketVm { ZamanUtc = i.Assignment.AssignedAtUtc, AssigneeId = i.Assignment.AssigneeId, Kisi = kisi, Cihaz = i.Asset!, Durum = i.ConditionOut });
                if (i.ReturnedAtUtc is DateTime r && r >= bUtc && r < eUtc)
                    hareketler.Add(new ZimmetHareketVm { ZamanUtc = r, Iade = true, AssigneeId = i.Assignment.AssigneeId, Kisi = kisi, Cihaz = i.Asset!, Durum = i.ConditionIn });
            }
            if (!string.IsNullOrWhiteSpace(q))
            {
                var a = q.Trim();
                hareketler = hareketler.Where(h => h.Kisi.Contains(a, StringComparison.CurrentCultureIgnoreCase)
                    || ItMetin.CihazAdi(h.Cihaz).Contains(a, StringComparison.CurrentCultureIgnoreCase)
                    || (h.Cihaz.SerialNumber ?? "").Contains(a, StringComparison.CurrentCultureIgnoreCase)).ToList();
            }

            return View(new HareketListeVm { Bas = b, Bit = e, Q = q, Hareketler = hareketler.OrderByDescending(h => h.ZamanUtc).ToList() });
        }

        // ═══ EXCEL ═══════════════════════════════════════════════

        public async Task<IActionResult> Excel()
        {
            var aktif = await AktifKalemlerAsync();
            var cihazlar = await _db.Assets.AsNoTracking().OrderBy(a => a.Category).ThenBy(a => a.Brand).ThenBy(a => a.Model).ToListAsync();
            var kimde = aktif.ToDictionary(k => k.Cihaz.Id);

            using var wb = new XLWorkbook();

            var s1 = wb.Worksheets.Add("Kimde ne var");
            string[] b1 = { "Kişi", "Unvan", "Birim", "Kategori", "Marka", "Model", "Seri No", "Demirbaş No", "IMEI", "Veriliş", "Süre", "Teslim durumu", "Not" };
            for (int c = 0; c < b1.Length; c++) s1.Cell(1, c + 1).Value = b1[c];
            int r = 2;
            foreach (var k in aktif.OrderBy(x => x.Kisi, StringComparer.Create(Tr, true)).ThenBy(x => x.Cihaz.Category))
            {
                s1.Cell(r, 1).Value = k.Kisi; s1.Cell(r, 2).Value = k.KisiUnvan; s1.Cell(r, 3).Value = k.KisiBirim;
                s1.Cell(r, 4).Value = k.Cihaz.Category; s1.Cell(r, 5).Value = k.Cihaz.Brand; s1.Cell(r, 6).Value = k.Cihaz.Model;
                s1.Cell(r, 7).Value = k.Cihaz.SerialNumber; s1.Cell(r, 8).Value = k.Cihaz.InventoryTag; s1.Cell(r, 9).Value = k.Cihaz.ImeiNo;
                s1.Cell(r, 10).Value = k.VerilisUtc.ToLocalTime().Date; s1.Cell(r, 10).Style.DateFormat.Format = "dd.MM.yyyy";
                s1.Cell(r, 11).Value = ItMetin.Sure(k.VerilisUtc); s1.Cell(r, 12).Value = k.TeslimDurumu; s1.Cell(r, 13).Value = k.Not;
                r++;
            }
            Bicimle(s1, b1.Length);

            var s2 = wb.Worksheets.Add("Tüm cihazlar");
            string[] b2 = { "Kategori", "Marka", "Model", "Seri No", "Demirbaş No", "IMEI", "Barkod", "Durum", "Kimde", "Konum", "Alış", "Garanti bitiş", "Not" };
            for (int c = 0; c < b2.Length; c++) s2.Cell(1, c + 1).Value = b2[c];
            r = 2;
            foreach (var a in cihazlar)
            {
                s2.Cell(r, 1).Value = a.Category; s2.Cell(r, 2).Value = a.Brand; s2.Cell(r, 3).Value = a.Model;
                s2.Cell(r, 4).Value = a.SerialNumber; s2.Cell(r, 5).Value = a.InventoryTag; s2.Cell(r, 6).Value = a.ImeiNo; s2.Cell(r, 7).Value = a.BarcodeNo;
                s2.Cell(r, 8).Value = ItMetin.Durum(a.Status);
                s2.Cell(r, 9).Value = kimde.TryGetValue(a.Id, out var z) ? z.Kisi : "";
                s2.Cell(r, 10).Value = a.Konum;
                if (a.AlisTarihi.HasValue) { s2.Cell(r, 11).Value = a.AlisTarihi.Value; s2.Cell(r, 11).Style.DateFormat.Format = "dd.MM.yyyy"; }
                if (a.GarantiBitis.HasValue) { s2.Cell(r, 12).Value = a.GarantiBitis.Value; s2.Cell(r, 12).Style.DateFormat.Format = "dd.MM.yyyy"; }
                s2.Cell(r, 13).Value = a.Notlar;
                r++;
            }
            Bicimle(s2, b2.Length);

            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return File(ms.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"Zimmet-Listesi-{DateTime.Today:yyyy-MM-dd}.xlsx");
        }

        private static void Bicimle(IXLWorksheet s, int kolon)
        {
            var bas = s.Range(1, 1, 1, kolon);
            bas.Style.Font.Bold = true;
            bas.Style.Fill.BackgroundColor = XLColor.FromHtml("#E6F2F3");
            s.SheetView.FreezeRows(1);
            s.RangeUsed()?.SetAutoFilter();
            s.Columns().AdjustToContents(1, 200, 8, 45);
        }

        // ═══ Yardımcılar ═════════════════════════════════════════

        private IQueryable<AssignmentItem> KalemSorgu() =>
            _db.AssignmentItems.AsNoTracking()
                .Include(i => i.Asset)
                .Include(i => i.Assignment).ThenInclude(a => a!.Assignee);

        private async Task<List<ZimmetKalemVm>> AktifKalemlerAsync() =>
            (await KalemSorgu().Where(i => i.ReturnedAtUtc == null).ToListAsync()).Select(Donustur).ToList();

        private async Task<HashSet<int>> AyrilanAssigneeIdleriAsync() =>
            (await _db.Assignees.AsNoTracking()
                .Where(a => a.User != null && a.User.IstenCikisTarihi != null && a.User.IstenCikisTarihi <= DateTime.Today)
                .Select(a => a.Id).ToListAsync()).ToHashSet();

        private static ZimmetKalemVm Donustur(AssignmentItem i) => new()
        {
            ItemId = i.Id,
            AssignmentId = i.AssignmentId,
            AssigneeId = i.Assignment!.AssigneeId,
            Kisi = i.Assignment.Assignee?.FullName ?? "?",
            KisiUnvan = i.Assignment.Assignee?.Title,
            KisiBirim = i.Assignment.Assignee?.Department,
            Cihaz = i.Asset!,
            VerilisUtc = i.Assignment.AssignedAtUtc,
            IadeUtc = i.ReturnedAtUtc,
            TeslimDurumu = i.ConditionOut,
            IadeDurumu = i.ConditionIn,
            Not = i.Assignment.Notes
        };

        /// <summary>Kayıtlı zimmet kişileri + henüz zimmet kişisi olmayan aktif kullanıcılar, tek listede.</summary>
        private async Task<List<KisiSecenekVm>> KisiSecenekleriAsync()
        {
            var kisiler = await _db.Assignees.AsNoTracking()
                .Select(a => new { a.Id, a.FullName, a.Title, a.Department, a.UserId }).ToListAsync();
            var bagliKullanicilar = kisiler.Where(k => k.UserId != null).Select(k => k.UserId!).ToHashSet();
            var kullanicilar = await _userManager.Users.AsNoTracking()
                .Where(u => u.IsApproved && (u.IstenCikisTarihi == null || u.IstenCikisTarihi > DateTime.Today))
                .Select(u => new { u.Id, u.FullName, u.Title }).ToListAsync();

            // Aynı kullanıcıya bağlı birden çok zimmet kişisi varsa ilkini göster
            var liste = kisiler.GroupBy(k => k.UserId ?? ("x" + k.Id)).Select(g => g.OrderBy(x => x.Id).First())
                .Select(k => new KisiSecenekVm { Deger = $"a:{k.Id}", Ad = k.FullName, Alt = string.Join(" · ", new[] { k.Title, k.Department }.Where(x => !string.IsNullOrWhiteSpace(x))) })
                .ToList();
            liste.AddRange(kullanicilar.Where(u => !bagliKullanicilar.Contains(u.Id))
                .Select(u => new KisiSecenekVm { Deger = $"u:{u.Id}", Ad = u.FullName, Alt = u.Title }));
            return liste.OrderBy(x => x.Ad, StringComparer.Create(Tr, true)).ToList();
        }

        private async Task VerDoldurAsync(ZimmetVerVm vm)
        {
            vm.FormAnahtari ??= Guid.NewGuid().ToString("N");
            vm.KisiSecenekleri = await KisiSecenekleriAsync();
            var acikta = _db.AssignmentItems.Where(i => i.ReturnedAtUtc == null).Select(i => i.AssetId);
            vm.BostaCihazlar = await _db.Assets.AsNoTracking()
                .Where(a => a.Status != AssetStatus.Retired && !acikta.Contains(a.Id))
                .OrderBy(a => a.Category).ThenBy(a => a.Brand).ThenBy(a => a.Model).ToListAsync();
        }

        private async Task<int> AssigneeBulVeyaOlusturAsync(ZimmetVerVm vm)
        {
            if (vm.YeniKisi)
            {
                var ad = vm.YeniAd!.Trim();
                // Aynı adla dış kişi varsa onu kullan — çift kişi kaydı olmasın
                var var = await _db.Assignees.FirstOrDefaultAsync(a => a.UserId == null && a.FullName == ad);
                if (var != null) return var.Id;
                var yeni = new Assignee { FullName = ad, Title = Bos(vm.YeniUnvan), Department = Bos(vm.YeniBirim), Phone = Bos(vm.YeniTelefon) };
                _db.Assignees.Add(yeni);
                await _db.SaveChangesAsync();
                return yeni.Id;
            }

            var d = vm.Kisi ?? "";
            if (d.StartsWith("a:") && int.TryParse(d[2..], out var aid))
                return await _db.Assignees.AnyAsync(a => a.Id == aid) ? aid : 0;

            if (d.StartsWith("u:"))
            {
                var uid = d[2..];
                var mevcut = await _db.Assignees.Where(a => a.UserId == uid).OrderBy(a => a.Id).FirstOrDefaultAsync();
                if (mevcut != null) return mevcut.Id;
                var u = await _userManager.FindByIdAsync(uid);
                if (u == null) return 0;
                var a = new Assignee { UserId = u.Id, FullName = u.FullName, Title = u.Title, Department = u.Departman, Phone = u.PhoneNumber, Email = u.Email };
                _db.Assignees.Add(a);
                await _db.SaveChangesAsync();
                return a.Id;
            }
            return 0;
        }

        /// <summary>Tutanak servisinin okuduğu biçim: "Operator=..;HatNo=..;Intl=..; Not"</summary>
        private static string? NotOlustur(ZimmetVerVm vm)
        {
            var p = new List<string>();
            if (!string.IsNullOrWhiteSpace(vm.HatOperator)) p.Add($"Operator={vm.HatOperator.Trim()}");
            if (!string.IsNullOrWhiteSpace(vm.HatNo)) p.Add($"HatNo={vm.HatNo.Trim()}");
            if (!string.IsNullOrWhiteSpace(vm.HatYurtdisi)) p.Add($"Intl={vm.HatYurtdisi.Trim()}");
            if (!string.IsNullOrWhiteSpace(vm.Not)) p.Add(vm.Not.Trim().Replace(";", ","));
            return p.Count == 0 ? null : string.Join("; ", p);
        }

        private static DateTime TarihUtc(DateTime? t) =>
            t == null || t.Value.Date >= DateTime.Today ? DateTime.UtcNow
                : DateTime.SpecifyKind(t.Value.Date.AddHours(17), DateTimeKind.Local).ToUniversalTime();

        private IActionResult Donus(string? donus, int assigneeId) =>
            Url.IsLocalUrl(donus) ? Redirect(donus!) : RedirectToAction(nameof(Kisi), new { id = assigneeId });

        private static string? Bos(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
    }
}
