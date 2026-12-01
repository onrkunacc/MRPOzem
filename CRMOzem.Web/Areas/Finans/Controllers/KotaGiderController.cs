using CRMOzem.Business.Helpers;
using CRMOzem.Business.Interfaces;
using CRMOzem.Core.Models;
using CRMOzem.Core.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Globalization;
using System.Text.Json;

namespace CRMOzem.Web.Areas.Finans.Controllers
{
    /// <summary>
    /// Gider Hesaplama — kotanın proforma fiyat listesi (bir kez Excel'den) × aylık stok Excel'i.
    /// Birim fiyat USD; dip toplam TCMB kuruyla TL'ye çevrilir. Yalnızca kota yetkisi olanlar.
    /// </summary>
    [Area("Finans")]
    [Authorize(Roles = "Yönetici,KotaTakip")]
    public class KotaGiderController : Controller
    {
        private const long MaksDosya = 20 * 1024 * 1024;
        private readonly IKotaGiderService _svc;
        private readonly UserManager<ApplicationUser> _um;

        public KotaGiderController(IKotaGiderService svc, UserManager<ApplicationUser> um)
        {
            _svc = svc;
            _um = um;
        }

        private async Task<string?> KullaniciAsync()
        {
            var u = await _um.GetUserAsync(User);
            return string.IsNullOrWhiteSpace(u?.FullName) ? User.Identity?.Name : u!.FullName;
        }

        // ═══ Ana ekran ═══
        public async Task<IActionResult> Index(int? kotaId, CancellationToken ct)
        {
            var vm = await _svc.IndexAsync(kotaId, ct);
            return View(vm);
        }

        // ═══ Proforma fiyat listesi ═══
        public async Task<IActionResult> Proforma(int kotaId, CancellationToken ct)
        {
            var vm = await _svc.ProformaAsync(kotaId, ct);
            if (vm == null) return NotFound();
            return View(vm);
        }

        [HttpPost, ValidateAntiForgeryToken]
        [RequestSizeLimit(MaksDosya)]
        public async Task<IActionResult> ProformaYukle(int kotaId, IFormFile? dosya, CancellationToken ct)
        {
            if (await _svc.KotaAsync(kotaId, ct) == null) return NotFound();
            var hata = DosyaKontrol(dosya);
            if (hata != null) { TempData["Error"] = hata; return RedirectToAction(nameof(Proforma), new { kotaId }); }

            await using var s = dosya!.OpenReadStream();
            var okuma = _svc.ProformaOku(s, Path.GetFileName(dosya.FileName));
            if (!okuma.Basarili) { TempData["Error"] = okuma.Hata ?? "Dosya okunamadı."; return RedirectToAction(nameof(Proforma), new { kotaId }); }

            var vm = await _svc.ProformaOnizleAsync(kotaId, okuma, ct);
            return View("ProformaOnizleme", vm);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ProformaOnayla(int kotaId, string veriJson, bool listedeOlmayanlariSil, CancellationToken ct)
        {
            if (await _svc.KotaAsync(kotaId, ct) == null) return NotFound();
            List<KotaExcelSatir>? satirlar;
            try { satirlar = JsonSerializer.Deserialize<List<KotaExcelSatir>>(veriJson ?? "[]"); }
            catch { satirlar = null; }
            if (satirlar == null || satirlar.Count == 0)
            {
                TempData["Error"] = "Kaydedilecek satır bulunamadı. Dosyayı yeniden yükleyin.";
                return RedirectToAction(nameof(Proforma), new { kotaId });
            }
            var r = await _svc.ProformaKaydetAsync(kotaId, satirlar, listedeOlmayanlariSil, await KullaniciAsync(), ct);
            var parcalar = new List<string>();
            if (r.Eklenen > 0) parcalar.Add($"{r.Eklenen} yeni ürün");
            if (r.Guncellenen > 0) parcalar.Add($"{r.Guncellenen} fiyat değişikliği");
            if (r.Silinen > 0) parcalar.Add($"{r.Silinen} ürün listeden çıkarıldı");
            if (r.Ayni > 0) parcalar.Add($"{r.Ayni} ürün aynı");
            TempData["SuccessMessage"] = "Proforma fiyat listesi kaydedildi: " + string.Join(", ", parcalar) + ".";
            return RedirectToAction(nameof(Proforma), new { kotaId });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ProformaKalemKaydet(int kotaId, int? kalemId, string refNo, string? urunAdi, string? birimFiyat, CancellationToken ct)
        {
            var fiyat = KotaExcelOkuyucu.SayiCoz(birimFiyat);
            if (fiyat == null) TempData["Error"] = "Birim fiyat sayı olmalı.";
            else
            {
                var hata = await _svc.ProformaKalemKaydetAsync(kotaId, kalemId, refNo, urunAdi, fiyat.Value, await KullaniciAsync(), ct);
                if (hata != null) TempData["Error"] = hata;
                else TempData["SuccessMessage"] = kalemId is > 0 ? $"{refNo} güncellendi." : $"{refNo} listeye eklendi.";
            }
            return RedirectToAction(nameof(Proforma), new { kotaId });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ProformaKalemSil(int kotaId, int kalemId, CancellationToken ct)
        {
            await _svc.ProformaKalemSilAsync(kotaId, kalemId, await KullaniciAsync(), ct);
            TempData["SuccessMessage"] = "Ürün listeden çıkarıldı.";
            return RedirectToAction(nameof(Proforma), new { kotaId });
        }

        public async Task<IActionResult> ProformaExcel(int kotaId, CancellationToken ct)
        {
            var kota = await _svc.KotaAsync(kotaId, ct);
            var dosya = await _svc.ProformaExcelAsync(kotaId, ct);
            if (kota == null || dosya == null) return NotFound();
            return File(dosya, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"proforma-{kota.KotaKodu ?? "kota" + kotaId}.xlsx");
        }

        // ═══ Hesap ═══
        [HttpPost, ValidateAntiForgeryToken]
        [RequestSizeLimit(MaksDosya)]
        public async Task<IActionResult> Hesapla(int kotaId, string? ay, IFormFile? dosya, CancellationToken ct)
        {
            var kota = await _svc.KotaAsync(kotaId, ct);
            if (kota == null) return NotFound();
            if (!DateTime.TryParseExact((ay ?? "") + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var donem))
            {
                TempData["Error"] = "Hesap ayını seçin.";
                return RedirectToAction(nameof(Index), new { kotaId });
            }
            var hata = DosyaKontrol(dosya);
            if (hata != null) { TempData["Error"] = hata; return RedirectToAction(nameof(Index), new { kotaId }); }

            await using var s = dosya!.OpenReadStream();
            var okuma = _svc.StokOku(s, Path.GetFileName(dosya.FileName));
            if (!okuma.Basarili) { TempData["Error"] = okuma.Hata ?? "Stok dosyası okunamadı."; return RedirectToAction(nameof(Index), new { kotaId }); }

            var h = await _svc.HesaplaAsync(kotaId, donem.Year, donem.Month, okuma, await KullaniciAsync(), ct);

            var bilgi = $"{okuma.Satirlar.Count} kalem okundu ({okuma.KolonOzeti}).";
            if (h.EslesmeyenSayisi > 0) bilgi += $" {h.EslesmeyenSayisi} kalem proforma listesinde yok — birim fiyatını girin.";
            if (h.Kur <= 0) bilgi += " TCMB kuru alınamadı, kuru elle girin.";
            TempData["Info"] = bilgi;
            if (okuma.Uyarilar.Count > 0)
                TempData["Warning"] = string.Join(" · ", okuma.Uyarilar.Take(6)) + (okuma.Uyarilar.Count > 6 ? $" · (+{okuma.Uyarilar.Count - 6} uyarı)" : "");
            return RedirectToAction(nameof(Hesap), new { id = h.KotaGiderHesapID });
        }

        public async Task<IActionResult> Hesap(int id, CancellationToken ct)
        {
            var vm = await _svc.HesapAsync(id, ct);
            if (vm == null) return NotFound();
            return View(vm);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> HesapKaydet(int id, string? fiyatlarJson, string? kur, string? kurTarihi, bool kurElle,
            bool proformayaIsle, string? aciklama, CancellationToken ct)
        {
            List<KotaGiderKalemFiyat> fiyatlar;
            try
            {
                var ham = JsonSerializer.Deserialize<List<HamFiyat>>(fiyatlarJson ?? "[]") ?? new();
                fiyatlar = ham.Select(x => new KotaGiderKalemFiyat { Id = x.id, Fiyat = KotaExcelOkuyucu.SayiCoz(x.f) }).ToList();
            }
            catch { fiyatlar = new(); }

            DateTime? kt = DateTime.TryParseExact(kurTarihi ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
            decimal? elleKur = kurElle ? KotaExcelOkuyucu.SayiCoz(kur) : null;
            if (kurElle && elleKur is not > 0)
            {
                TempData["Error"] = "Elle kur seçiliyken geçerli bir kur yazın (ör. 34,5612).";
                return RedirectToAction(nameof(Hesap), new { id });
            }

            var hata = await _svc.HesapGuncelleAsync(id, fiyatlar, elleKur, kt, proformayaIsle, aciklama, await KullaniciAsync(), ct);
            if (hata != null) TempData["Error"] = hata;
            else TempData["SuccessMessage"] = proformayaIsle ? "Hesap kaydedildi; elle girilen fiyatlar proforma listesine de işlendi." : "Hesap kaydedildi.";
            return RedirectToAction(nameof(Hesap), new { id });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> HesapSil(int id, CancellationToken ct)
        {
            var kotaId = await _svc.HesapSilAsync(id, ct);
            if (kotaId == null) return NotFound();
            TempData["SuccessMessage"] = "Hesap silindi.";
            return RedirectToAction(nameof(Index), new { kotaId });
        }

        public async Task<IActionResult> HesapExcel(int id, CancellationToken ct)
        {
            var r = await _svc.HesapExcelAsync(id, ct);
            if (r == null) return NotFound();
            return File(r.Value.Dosya, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", r.Value.Ad);
        }

        /// <summary>Hesap ekranında tarih değişince kuru göstermek için.</summary>
        [HttpGet]
        public async Task<IActionResult> Kur(string tarih, CancellationToken ct)
        {
            if (!DateTime.TryParseExact(tarih ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
                return BadRequest();
            var (kur, t) = await _svc.KurAsync(d, ct);
            return Json(new { kur, tarih = t?.ToString("dd.MM.yyyy") });
        }

        /// <summary>Boş şablonlar: tur = proforma / stok</summary>
        public IActionResult Sablon(string tur)
        {
            var proforma = tur == "proforma";
            using var wb = new ClosedXML.Excel.XLWorkbook();
            var ws = wb.Worksheets.Add(proforma ? "Proforma" : "Stok");
            ws.Cell(1, 1).Value = "Ref Numarası";
            ws.Cell(1, 2).Value = "Ürün Adı";
            ws.Cell(1, 3).Value = proforma ? "Birim Fiyat (USD)" : "Adet";
            ws.Range(1, 1, 1, 3).Style.Font.Bold = true;
            ws.Range(1, 1, 1, 3).Style.Fill.BackgroundColor = ClosedXML.Excel.XLColor.FromHtml("#E8EEF3");
            ws.Column(1).Width = 18; ws.Column(2).Width = 48; ws.Column(3).Width = 18;
            using var ms = new MemoryStream(); wb.SaveAs(ms);
            return File(ms.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                proforma ? "proforma-sablonu.xlsx" : "stok-sablonu.xlsx");
        }

        private static string? DosyaKontrol(IFormFile? dosya)
        {
            if (dosya == null || dosya.Length == 0) return "Excel dosyası seçin.";
            if (dosya.Length > MaksDosya) return "Dosya 20 MB'tan büyük olamaz.";
            var uz = Path.GetExtension(dosya.FileName).ToLowerInvariant();
            if (uz != ".xlsx" && uz != ".xlsm") return "Yalnızca .xlsx dosyası yüklenebilir (.xls ise Excel'de \"Farklı Kaydet → .xlsx\").";
            return null;
        }

        private sealed class HamFiyat
        {
            public int id { get; set; }
            public string? f { get; set; }
        }
    }
}
