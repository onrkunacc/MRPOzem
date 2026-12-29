using CRMOzem.Business.Interfaces;
using CRMOzem.Core.Enums;
using CRMOzem.Core.ViewModels;
using CRMOzem.Web.Areas.CihazTakip.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.Globalization;

namespace CRMOzem.Web.Areas.CihazTakip.Controllers
{
    /// <summary>Gelen faturalar: XML yükleme, aylık kontrol, kararlar, ay kapanışı.</summary>
    public class FaturaController : CtTemelController
    {
        private const long MaksYukleme = 250L * 1024 * 1024;
        private readonly IFaturaKontrolService _svc;
        public FaturaController(IFaturaKontrolService svc) => _svc = svc;

        private static DateTime? AyOku(string? ay) =>
            DateTime.TryParseExact((ay ?? "") + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;

        private IActionResult AyaDon(int tedarikciId, DateTime ay, string? sekme = null) =>
            RedirectToAction(nameof(Index), null, new { tedarikciId, ay = CtBicim.AyAnahtar(ay) }, sekme);

        public async Task<IActionResult> Index(string? ay, int? tedarikciId, CancellationToken ct)
            => View(await _svc.AyKontrolAsync(AyOku(ay), tedarikciId, ct));

        [HttpGet]
        public async Task<IActionResult> Yukle(int? tedarikciId, CancellationToken ct)
            => View(await _svc.YuklemeFormAsync(tedarikciId, ct));

        [HttpPost, ValidateAntiForgeryToken]
        [RequestSizeLimit(MaksYukleme), RequestFormLimits(MultipartBodyLengthLimit = MaksYukleme)]
        public async Task<IActionResult> Yukle(List<IFormFile>? dosyalar, int tedarikciId, CancellationToken ct)
        {
            var secilen = (dosyalar ?? new()).Where(d => d.Length > 0).ToList();
            if (secilen.Count == 0)
            {
                var bos = await _svc.YuklemeFormAsync(tedarikciId, ct);
                bos.Hatalar.Add("XML ya da zip dosyası seçin.");
                return View(bos);
            }
            var akislar = new List<(string, Stream)>();
            try
            {
                foreach (var d in secilen) akislar.Add((Path.GetFileName(d.FileName), d.OpenReadStream()));
                return View(await _svc.YukleAsync(tedarikciId, akislar, await KullaniciAsync(), ct));
            }
            finally { foreach (var (_, a) in akislar) await a.DisposeAsync(); }
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> TopluOnay(int tedarikciId, string ay, List<int>? idler, CancellationToken ct)
        {
            if (AyOku(ay) is not DateTime a) return BadRequest();
            var s = await _svc.TopluOnayAsync(tedarikciId, a, idler ?? new(), await KullaniciAsync(), ct);
            Bildir(s, $"{s.Id} fatura onaylandı.");
            return AyaDon(tedarikciId, a);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Karar(int id, int tedarikciId, string ay, FaturaKarar karar, string? not, CancellationToken ct)
        {
            if (AyOku(ay) is not DateTime a) return BadRequest();
            var s = await _svc.KararAsync(id, karar, not, await KullaniciAsync(), ct);
            Bildir(s, karar switch { FaturaKarar.Onaylandi => "Fatura kabul edildi.", FaturaKarar.Itiraz => "Fatura itiraz olarak işaretlendi.", _ => "Karar geri alındı." });
            return AyaDon(tedarikciId, a, karar == FaturaKarar.Yok ? "biten" : "farkli");
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> GelmeyenKarar(int tedarikciId, string ay, List<int>? kalemIdler, GelmeyenKarar? karar, string? not, CancellationToken ct)
        {
            if (AyOku(ay) is not DateTime a) return BadRequest();
            var s = await _svc.GelmeyenKararAsync(tedarikciId, a, kalemIdler ?? new(), karar, not, await KullaniciAsync(), ct);
            Bildir(s, karar.HasValue ? "Karar kaydedildi." : "Karar geri alındı.");
            return AyaDon(tedarikciId, a, "gelmedi");
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Donem(int id, int tedarikciId, string ay, string? yeniAy, CancellationToken ct)
        {
            if (AyOku(ay) is not DateTime a) return BadRequest();
            var s = AyOku(yeniAy) is DateTime y ? await _svc.DonemDegistirAsync(id, y, ct) : CtSonuc.Hata("Ay seçin.");
            Bildir(s, "Faturanın kontrol ayı değiştirildi.");
            return AyaDon(tedarikciId, a);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Kapsam(int id, int tedarikciId, string ay, bool kapsamDisi, CancellationToken ct)
        {
            if (AyOku(ay) is not DateTime a) return BadRequest();
            Bildir(await _svc.KapsamAsync(id, kapsamDisi, ct), kapsamDisi ? "Fatura kapsam dışına alındı." : "Fatura kontrole alındı.");
            return AyaDon(tedarikciId, a);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Sil(int id, int tedarikciId, string ay, CancellationToken ct)
        {
            if (AyOku(ay) is not DateTime a) return BadRequest();
            Bildir(await _svc.FaturaSilAsync(id, ct), "Fatura silindi; XML'i yeniden yüklenebilir.");
            return AyaDon(tedarikciId, a);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> AyKapat(int tedarikciId, string ay, CancellationToken ct)
        {
            if (AyOku(ay) is not DateTime a) return BadRequest();
            Bildir(await _svc.AyKapatAsync(tedarikciId, a, await KullaniciAsync(), ct), $"{CtBicim.Ay(a)} kapatıldı.");
            return AyaDon(tedarikciId, a);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> AyAc(int tedarikciId, string ay, CancellationToken ct)
        {
            if (AyOku(ay) is not DateTime a) return BadRequest();
            Bildir(await _svc.AyAcAsync(tedarikciId, a, ct), $"{CtBicim.Ay(a)} yeniden açıldı.");
            return AyaDon(tedarikciId, a);
        }

        // ── Malzeme kodları ──

        public async Task<IActionResult> Malzemeler(int? tedarikciId, CancellationToken ct)
            => View(await _svc.MalzemelerAsync(tedarikciId, ct));

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> MalzemeKaydet(FkMalzemeVm vm, int tedarikciId, CancellationToken ct)
        {
            Bildir(await _svc.MalzemeKaydetAsync(vm, await KullaniciAsync(), ct), $"{vm.MalzemeKodu} güncellendi.");
            return RedirectToAction(nameof(Malzemeler), new { tedarikciId });
        }
    }
}
