using CRMOzem.Business.Interfaces;
using CRMOzem.Core.Models;
using CRMOzem.Core.ViewModels;
using CRMOzem.DataAccess.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CRMOzem.Web.Areas.Istatistik.Controllers
{
    /// <summary>
    /// İhale Takip — hastanenin ihalede aldığı test sayıları, aylık istatistik girişiyle
    /// birikimli düşülür; kalan test ve kalan puan her ay için gösterilir, Excel'e aktarılır.
    /// İstatistik verisini yalnızca okur; lojistik hesaplarını etkilemez.
    /// </summary>
    [Area("Istatistik")]
    [Authorize(Roles = "Yönetici,İstatistik")]
    public class IhaleTakipController : Controller
    {
        private const long MaksDosya = 10 * 1024 * 1024;
        private static readonly string[] Uzantilar = { ".xlsx", ".xlsm" };

        private readonly IIhaleTakipService _svc;
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _um;
        private readonly ILogger<IhaleTakipController> _log;

        public IhaleTakipController(IIhaleTakipService svc, ApplicationDbContext db,
            UserManager<ApplicationUser> um, ILogger<IhaleTakipController> log)
        {
            _svc = svc;
            _db = db;
            _um = um;
            _log = log;
        }

        private async Task<string?> KullaniciAsync()
        {
            var u = await _um.GetUserAsync(User);
            return string.IsNullOrWhiteSpace(u?.FullName) ? User.Identity?.Name : u!.FullName;
        }

        private async Task HastanelerAsync(int? secili, CancellationToken ct)
        {
            ViewBag.Hastaneler = await _db.Hospitals.AsNoTracking()
                .Where(x => x.Aktif || x.HospitalID == secili)
                .OrderBy(x => x.HospitalName)
                .Select(x => new SelectListItem
                {
                    Value = x.HospitalID.ToString(),
                    Text = x.HospitalName,
                    Selected = x.HospitalID == secili
                })
                .ToListAsync(ct);
        }

        private async Task<IActionResult> FormGoster(IhaleTanimFormVm vm, CancellationToken ct)
        {
            await _svc.FormuZenginlestirAsync(vm, ct);
            await HastanelerAsync(vm.HospitalID, ct);
            return View("Tanim", vm);
        }

        // ═══ Liste ═══
        public async Task<IActionResult> Index(CancellationToken ct)
        {
            var vm = await _svc.IndexAsync(ct);
            return View(vm);
        }

        // ═══ Tanım ═══
        [HttpGet]
        public async Task<IActionResult> Yeni(int? hospitalId, CancellationToken ct)
        {
            var vm = await _svc.YeniFormAsync(hospitalId, ct);
            await HastanelerAsync(vm.HospitalID, ct);
            return View("Tanim", vm);
        }

        [HttpGet]
        public async Task<IActionResult> Duzenle(int id, CancellationToken ct)
        {
            var vm = await _svc.DuzenleFormAsync(id, ct);
            if (vm == null) return NotFound();
            await HastanelerAsync(vm.HospitalID, ct);
            return View("Tanim", vm);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Kaydet(IhaleTanimFormVm vm, CancellationToken ct)
        {
            vm.Kalemler ??= new();
            var sonuc = await _svc.KaydetAsync(vm, await KullaniciAsync(), ct);
            if (!sonuc.Basarili)
            {
                ViewBag.Hatalar = sonuc.Hatalar;
                return await FormGoster(vm, ct);
            }

            var mesaj = vm.Yeni ? "İhale kaydedildi." : "İhale güncellendi.";
            if (sonuc.OncekiPasifeAlindi) mesaj += " Hastanenin önceki ihalesi geçmişe alındı.";
            if (sonuc.GuncellenenTestKodu > 0) mesaj += $" {sonuc.GuncellenenTestKodu} testin SUT kodu kaydedildi.";
            if (sonuc.KaldirilanTestKodu > 0) mesaj += $" {sonuc.KaldirilanTestKodu} testin SUT kodu kaldırıldı.";
            if (sonuc.YazilanSutPuani > 0) mesaj += $" {vm.GuncelSutYili} SUT puan tablosunda {sonuc.YazilanSutPuani} puan güncellendi.";
            TempData["SuccessMessage"] = mesaj;
            return RedirectToAction(nameof(Detay), new { id = sonuc.HastaneIhaleID });
        }

        /// <summary>Formdaki kalemleri ihale Excel'inden doldurur (kaydetmez).</summary>
        [HttpPost, ValidateAntiForgeryToken]
        [RequestSizeLimit(MaksDosya + 1024 * 1024)]
        public async Task<IActionResult> ExcelOku(IhaleTanimFormVm vm, IFormFile? dosya, CancellationToken ct)
        {
            vm.Kalemler ??= new();
            if (dosya == null || dosya.Length == 0)
            {
                ViewBag.Hatalar = new List<string> { "Excel dosyası seçin." };
                return await FormGoster(vm, ct);
            }
            if (dosya.Length > MaksDosya)
            {
                ViewBag.Hatalar = new List<string> { "Dosya 10 MB'tan büyük olamaz." };
                return await FormGoster(vm, ct);
            }
            var uzanti = Path.GetExtension(dosya.FileName).ToLowerInvariant();
            if (!Uzantilar.Contains(uzanti))
            {
                ViewBag.Hatalar = new List<string> { "Yalnızca .xlsx dosyası yüklenebilir." };
                return await FormGoster(vm, ct);
            }

            await using var s = dosya.OpenReadStream();
            var okuma = _svc.ExcelOku(s, dosya.FileName);
            if (!okuma.Basarili)
            {
                ViewBag.Hatalar = new List<string> { okuma.Hata ?? "Dosya okunamadı." };
                return await FormGoster(vm, ct);
            }

            // Önceki test bağlantıları aynı SUT kodlu kalemlerde korunur
            var eskiBag = vm.Kalemler
                .Where(k => !string.IsNullOrWhiteSpace(k.SutKodu) && k.TestIdleri?.Count > 0)
                .GroupBy(k => CRMOzem.Business.Helpers.SutKodu.Anahtar(k.SutKodu))
                .ToDictionary(g => g.Key, g => g.First().TestIdleri);
            foreach (var k in okuma.Kalemler)
                if (eskiBag.TryGetValue(CRMOzem.Business.Helpers.SutKodu.Anahtar(k.SutKodu), out var ids)) k.TestIdleri = ids.ToList();

            vm.Kalemler = okuma.Kalemler;
            vm.Uyarilar = okuma.Uyarilar;
            var onerilen = await _svc.TestleriOnerAsync(vm, ct);
            var bagsiz = vm.Kalemler.Count(k => k.TestIdleri.Count == 0);
            vm.KaynakDosya = $"{Path.GetFileName(dosya.FileName)} · {okuma.SayfaAdi} sayfası · {okuma.Kalemler.Count} kalem"
                + (onerilen > 0 ? $" · {onerilen} kaleme test önerildi" : "")
                + (bagsiz > 0 ? $" · {bagsiz} kaleme test bağlanmadı" : "");
            if (vm.HospitalID <= 0) vm.Uyarilar.Insert(0, "Hastane seçilmediği için testler eşleştirilmedi. Hastaneyi seçip \"Testleri eşleştir\"e basın.");
            ModelState.Clear();   // formdaki eski kalem değerleri yerine okunanlar görünsün
            return await FormGoster(vm, ct);
        }

        /// <summary>Hastanenin test setinde olup hiçbir kaleme bağlı olmayan testleri kalem olarak ekler (kaydetmez).</summary>
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> TestSetindenDoldur(IhaleTanimFormVm vm, CancellationToken ct)
        {
            vm.Kalemler ??= new();
            var once = vm.Kalemler.Count;
            await _svc.TestSetindenDoldurAsync(vm, ct);
            if (vm.HospitalID <= 0) ViewBag.Hatalar = new List<string> { "Önce hastane seçin." };
            else if (vm.Kalemler.Count == once) vm.Uyarilar.Add("Hastanenin test setindeki bütün testler zaten bir kaleme bağlı.");
            else vm.Uyarilar.Add($"{vm.Kalemler.Count - once} test kalem olarak eklendi. Bu kalemlerin SUT kodunu ve ihale test sayısını girin.");
            ModelState.Clear();
            return await FormGoster(vm, ct);
        }

        /// <summary>Testi bağlanmamış kalemlere test önerir (kaydetmez).</summary>
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> TestleriEslestir(IhaleTanimFormVm vm, CancellationToken ct)
        {
            vm.Kalemler ??= new();
            if (vm.HospitalID <= 0)
            {
                ViewBag.Hatalar = new List<string> { "Önce hastane seçin." };
                return await FormGoster(vm, ct);
            }
            var n = await _svc.TestleriOnerAsync(vm, ct);
            var bagsiz = vm.Kalemler.Count(k => (k.TestIdleri?.Count ?? 0) == 0);
            vm.Uyarilar.Add(n > 0
                ? $"{n} kaleme test önerildi (sarı işaretli). Kontrol edip kaydedin." + (bagsiz > 0 ? $" {bagsiz} kalemi elle bağlayın." : "")
                : bagsiz > 0 ? $"Öneri bulunamadı; {bagsiz} kalemi listeden elle bağlayın." : "Bütün kalemlere test bağlı.");
            ModelState.Clear();
            return await FormGoster(vm, ct);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Sil(int id, CancellationToken ct)
        {
            var ok = await _svc.SilAsync(id, ct);
            TempData[ok ? "SuccessMessage" : "Error"] = ok ? "İhale silindi." : "İhale bulunamadı.";
            return RedirectToAction(nameof(Index));
        }

        // ═══ Aylık takip ═══
        public async Task<IActionResult> Detay(int id, DateTime? ay, CancellationToken ct)
        {
            var vm = await _svc.DetayAsync(id, ay, ct);
            if (vm == null) return NotFound();
            return View(vm);
        }

        public async Task<IActionResult> Excel(int id, DateTime? ay, CancellationToken ct)
        {
            try
            {
                var dosya = await _svc.ExcelOlusturAsync(id, ay, ct);
                if (dosya == null) return NotFound();
                return File(dosya.Value.Icerik,
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    dosya.Value.DosyaAdi);
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "İhale takip Excel'i oluşturulamadı ({Id})", id);
                TempData["Error"] = "Excel oluşturulamadı. Lütfen tekrar deneyin.";
                return RedirectToAction(nameof(Detay), new { id, ay = ay?.ToString("yyyy-MM") });
            }
        }
    }
}
