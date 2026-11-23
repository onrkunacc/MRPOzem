using CRMOzem.Core.Enums;
using CRMOzem.Core.Inventory;
using CRMOzem.DataAccess.Context;
using CRMOzem.Web.Areas.IT.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMOzem.Web.Areas.IT.Controllers
{
    /// <summary>Cihazlar (envanter): liste, ekle, düzenle, durum, cihaz geçmişi.</summary>
    [Area("IT")]
    [Authorize(Roles = "IT")]
    public class InventoryController : Controller
    {
        private const int SayfaBoyu = 50;
        private readonly ApplicationDbContext _db;

        public InventoryController(ApplicationDbContext db) => _db = db;

        public async Task<IActionResult> Index(string? q, string? kategori, AssetStatus? durum, string? konum, int sayfa = 1)
        {
            var sorgu = _db.Assets.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(kategori)) sorgu = sorgu.Where(a => a.Category == kategori);
            if (durum.HasValue) sorgu = sorgu.Where(a => a.Status == durum);
            if (!string.IsNullOrWhiteSpace(konum)) sorgu = sorgu.Where(a => a.Konum == konum);
            if (!string.IsNullOrWhiteSpace(q))
            {
                var t = q.Trim();
                // Kişi adına göre de ara (kimdeyse)
                var kisidekiler = _db.AssignmentItems.Where(i => i.ReturnedAtUtc == null && i.Assignment!.Assignee!.FullName.Contains(t)).Select(i => i.AssetId);
                sorgu = sorgu.Where(a => a.Brand.Contains(t) || a.Model.Contains(t) || a.Category.Contains(t)
                    || (a.SerialNumber != null && a.SerialNumber.Contains(t)) || (a.InventoryTag != null && a.InventoryTag.Contains(t))
                    || (a.ImeiNo != null && a.ImeiNo.Contains(t)) || (a.BarcodeNo != null && a.BarcodeNo.Contains(t))
                    || (a.Konum != null && a.Konum.Contains(t)) || (a.Notlar != null && a.Notlar.Contains(t))
                    || kisidekiler.Contains(a.Id));
            }

            var vm = new CihazListeVm
            {
                Q = q,
                Kategori = kategori,
                Durum = durum,
                Konum = konum,
                Toplam = await sorgu.CountAsync(),
                Konumlar = await _db.Assets.AsNoTracking().Where(a => a.Konum != null && a.Konum != "").Select(a => a.Konum!).Distinct().OrderBy(x => x).ToListAsync(),
                KategoriSecenek = await _db.Assets.AsNoTracking().Select(a => a.Category).Distinct().OrderBy(x => x).ToListAsync(),
                DurumSayilari = (await _db.Assets.AsNoTracking().GroupBy(a => a.Status).Select(g => new { g.Key, N = g.Count() }).ToListAsync())
                    .ToDictionary(x => x.Key, x => x.N)
            };
            vm.ToplamSayfa = Math.Max(1, (int)Math.Ceiling(vm.Toplam / (double)SayfaBoyu));
            vm.Sayfa = Math.Clamp(sayfa, 1, vm.ToplamSayfa);

            var cihazlar = await sorgu.OrderBy(a => a.Category).ThenBy(a => a.Brand).ThenBy(a => a.Model).ThenBy(a => a.Id)
                .Skip((vm.Sayfa - 1) * SayfaBoyu).Take(SayfaBoyu).ToListAsync();
            var ids = cihazlar.Select(c => c.Id).ToList();
            var kimde = await _db.AssignmentItems.AsNoTracking()
                .Where(i => i.ReturnedAtUtc == null && ids.Contains(i.AssetId))
                .Select(i => new { i.AssetId, i.Assignment!.AssigneeId, i.Assignment.Assignee!.FullName, i.Assignment.AssignedAtUtc })
                .ToListAsync();

            vm.Satirlar = cihazlar.Select(c =>
            {
                var k = kimde.FirstOrDefault(x => x.AssetId == c.Id);
                return new CihazSatirVm { Cihaz = c, Kimde = k?.FullName, KimdeAssigneeId = k?.AssigneeId, VerilisUtc = k?.AssignedAtUtc };
            }).ToList();

            return View(vm);
        }

        public async Task<IActionResult> Detay(int id)
        {
            var c = await _db.Assets.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id);
            if (c == null) return NotFound();
            var gecmis = await _db.AssignmentItems.AsNoTracking()
                .Include(i => i.Assignment).ThenInclude(a => a!.Assignee)
                .Where(i => i.AssetId == id)
                .OrderByDescending(i => i.Assignment!.AssignedAtUtc).ToListAsync();

            return View(new CihazDetayVm
            {
                Cihaz = c,
                Gecmis = gecmis.Select(i => new ZimmetKalemVm
                {
                    ItemId = i.Id,
                    AssignmentId = i.AssignmentId,
                    AssigneeId = i.Assignment!.AssigneeId,
                    Kisi = i.Assignment.Assignee?.FullName ?? "?",
                    KisiUnvan = i.Assignment.Assignee?.Title,
                    Cihaz = c,
                    VerilisUtc = i.Assignment.AssignedAtUtc,
                    IadeUtc = i.ReturnedAtUtc,
                    TeslimDurumu = i.ConditionOut,
                    IadeDurumu = i.ConditionIn,
                    Not = i.Assignment.Notes
                }).ToList()
            });
        }

        public async Task<IActionResult> Ekle()
        {
            var vm = new CihazFormVm();
            await SecenekleriDoldurAsync(vm);
            return View("Form", vm);
        }

        public async Task<IActionResult> Duzenle(int id)
        {
            var a = await _db.Assets.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (a == null) return NotFound();
            var vm = new CihazFormVm
            {
                Id = a.Id,
                Category = a.Category,
                Brand = a.Brand,
                Model = a.Model,
                SerialNumber = a.SerialNumber,
                InventoryTag = a.InventoryTag,
                ImeiNo = a.ImeiNo,
                BarcodeNo = a.BarcodeNo,
                Konum = a.Konum,
                AlisTarihi = a.AlisTarihi,
                GarantiBitis = a.GarantiBitis,
                Notlar = a.Notlar
            };
            await SecenekleriDoldurAsync(vm);
            return View("Form", vm);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Kaydet(CihazFormVm vm)
        {
            var sn = Bos(vm.SerialNumber);
            if (sn != null && await _db.Assets.AnyAsync(a => a.SerialNumber == sn && a.Id != (vm.Id ?? 0)))
                ModelState.AddModelError(nameof(vm.SerialNumber), "Bu seri numarasıyla kayıtlı bir cihaz zaten var.");
            var tag = Bos(vm.InventoryTag);
            if (tag != null && await _db.Assets.AnyAsync(a => a.InventoryTag == tag && a.Id != (vm.Id ?? 0)))
                ModelState.AddModelError(nameof(vm.InventoryTag), "Bu demirbaş numarası başka bir cihazda kayıtlı.");
            if (vm.Id == null && vm.Adet > 1 && (sn != null || tag != null))
                ModelState.AddModelError(nameof(vm.Adet), "Toplu eklemede seri no / demirbaş no boş bırakılmalı (her cihazınki farklıdır).");

            if (!ModelState.IsValid) { await SecenekleriDoldurAsync(vm); return View("Form", vm); }

            Asset a;
            if (vm.Id is int id)
            {
                a = await _db.Assets.FirstOrDefaultAsync(x => x.Id == id) ?? throw new KeyNotFoundException();
                Doldur(a, vm);
            }
            else
            {
                a = new Asset { Status = AssetStatus.Available };
                Doldur(a, vm);
                _db.Assets.Add(a);
                for (int i = 1; i < vm.Adet; i++)
                {
                    var b = new Asset { Status = AssetStatus.Available };
                    Doldur(b, vm);
                    _db.Assets.Add(b);
                }
            }
            await _db.SaveChangesAsync();

            TempData["Basari"] = vm.Id == null && vm.Adet > 1 ? $"{vm.Adet} cihaz eklendi." : $"{ItMetin.CihazAdi(a)} kaydedildi.";
            return vm.Id == null && vm.Adet > 1 ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Detay), new { id = a.Id });
        }

        /// <summary>Boşta / Arızalı / Hurdaya — zimmetteki cihaz için önce iade gerekir.</summary>
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Durum(int id, AssetStatus durum)
        {
            var a = await _db.Assets.FirstOrDefaultAsync(x => x.Id == id);
            if (a == null) return NotFound();
            if (await _db.AssignmentItems.AnyAsync(i => i.AssetId == id && i.ReturnedAtUtc == null))
                TempData["Hata"] = "Cihaz zimmette. Durumunu değiştirmeden önce iade alın.";
            else if (durum == AssetStatus.InUse)
                TempData["Hata"] = "Zimmete vermek için \"Zimmet ver\"i kullanın.";
            else
            {
                a.Status = durum;
                await _db.SaveChangesAsync();
                TempData["Basari"] = $"Durum: {ItMetin.Durum(durum)}.";
            }
            return RedirectToAction(nameof(Detay), new { id });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Sil(int id)
        {
            var a = await _db.Assets.FirstOrDefaultAsync(x => x.Id == id);
            if (a == null) return NotFound();
            if (await _db.AssignmentItems.AnyAsync(i => i.AssetId == id))
            {
                TempData["Hata"] = "Bu cihazın zimmet geçmişi var; silinmez. Kullanılmıyorsa \"Hurdaya çıkar\"ı seçin.";
                return RedirectToAction(nameof(Detay), new { id });
            }
            _db.Assets.Remove(a);
            await _db.SaveChangesAsync();
            TempData["Basari"] = $"{ItMetin.CihazAdi(a)} silindi.";
            return RedirectToAction(nameof(Index));
        }

        // Eski ekranın tablo uçları (başka yerden çağrılırsa) → yeni liste
        public IActionResult AssetsTable() => RedirectToAction(nameof(Index));
        public IActionResult ActiveAssignmentsTable() => RedirectToAction("Index", "Zimmet");
        public IActionResult BrandSummaryTable() => RedirectToAction(nameof(Index));

        private static void Doldur(Asset a, CihazFormVm vm)
        {
            a.Category = vm.Category.Trim(); a.Brand = vm.Brand.Trim(); a.Model = vm.Model.Trim();
            a.SerialNumber = Bos(vm.SerialNumber); a.InventoryTag = Bos(vm.InventoryTag); a.ImeiNo = Bos(vm.ImeiNo);
            a.BarcodeNo = Bos(vm.BarcodeNo); a.Konum = Bos(vm.Konum); a.AlisTarihi = vm.AlisTarihi; a.GarantiBitis = vm.GarantiBitis;
            a.Notlar = Bos(vm.Notlar);
        }

        private async Task SecenekleriDoldurAsync(CihazFormVm vm)
        {
            vm.Konumlar = await _db.Assets.AsNoTracking().Where(a => a.Konum != null).Select(a => a.Konum!).Distinct().OrderBy(x => x).ToListAsync();
            vm.Markalar = await _db.Assets.AsNoTracking().Select(a => a.Brand).Distinct().OrderBy(x => x).ToListAsync();
        }

        private static string? Bos(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
    }
}
