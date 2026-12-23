using ClosedXML.Excel;
using CRMOzem.Business.Interfaces;
using CRMOzem.Business.Services;
using CRMOzem.Core.Models;
using CRMOzem.Core.ViewModels;
using CRMOzem.DataAccess.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Globalization;

namespace CRMOzem.Web.Areas.Istatistik.Controllers
{
    [Area("Istatistik")]
    [Authorize(Roles = "Yönetici,İstatistik,Aplikasyon,Lojistik,İstatistikGiris")]
    public class ReportController : Controller
    {
        private readonly IStatisticsService _statisticsService;
        private readonly ApplicationDbContext _context;
        private readonly ISutComparisonService _sutService;
        private readonly IKacAyYeterService _kayService;

        public ReportController(
            IStatisticsService statisticsService,
            ApplicationDbContext context,
            ISutComparisonService sutService,
            IKacAyYeterService kayService)
        {
            _statisticsService = statisticsService;
            _context = context;
            _sutService = sutService;
            _kayService = kayService;
        }

        /// <summary>Kullanım raporu: girilen istatistikten test ya da hastane bazında aylık kullanım.</summary>
        [HttpGet]
        public async Task<IActionResult> Index(int? hastaneId, int? testId, DateTime? bas, DateTime? bit, string? gorunum, CancellationToken ct)
        {
            var vm = await new KullanimRaporService(_context).HesaplaAsync(hastaneId, testId, bas, bit, gorunum, ct);
            return View(vm);
        }

        [HttpGet]
        public async Task<IActionResult> ExportExcel(int? hastaneId, int? testId, DateTime? bas, DateTime? bit, string? gorunum, CancellationToken ct)
        {
            var vm = await new KullanimRaporService(_context).HesaplaAsync(hastaneId, testId, bas, bit, gorunum, ct);
            var tr = CultureInfo.GetCultureInfo("tr-TR");

            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Kullanım");
            var sutun = vm.Aylar.Count + 4;

            var baslik = "Kullanım raporu"
                + (vm.HastaneAdi != null ? " — " + vm.HastaneAdi : " — tüm hastaneler")
                + (vm.TestAdi != null ? " — " + vm.TestAdi : "");
            ws.Cell(1, 1).Value = baslik;
            ws.Cell(1, 1).Style.Font.Bold = true;
            ws.Cell(1, 1).Style.Font.FontSize = 14;
            ws.Cell(2, 1).Value = $"{vm.Baslangic.ToString("MMMM yyyy", tr)} – {vm.Bitis.ToString("MMMM yyyy", tr)} · oluşturma {DateTime.Now:dd.MM.yyyy HH:mm}";
            ws.Cell(2, 1).Style.Font.FontColor = XLColor.Gray;

            ws.Cell(4, 1).Value = vm.Gorunum == "hastane" ? "Hastane" : "Test";
            for (var i = 0; i < vm.Aylar.Count; i++)
                ws.Cell(4, i + 2).Value = tr.TextInfo.ToTitleCase(vm.Aylar[i].ToString("MMM yy", tr));
            ws.Cell(4, vm.Aylar.Count + 2).Value = "Toplam";
            ws.Cell(4, vm.Aylar.Count + 3).Value = "Ort./ay";
            ws.Cell(4, vm.Aylar.Count + 4).Value = "Son ay %";
            var ustSatir = ws.Range(4, 1, 4, sutun);
            ustSatir.Style.Font.Bold = true;
            ustSatir.Style.Fill.BackgroundColor = XLColor.FromArgb(241, 245, 249);

            var r = 5;
            foreach (var s in vm.Satirlar)
            {
                ws.Cell(r, 1).Value = s.Ad;
                for (var i = 0; i < s.Aylik.Length; i++)
                    if (s.Aylik[i] > 0) ws.Cell(r, i + 2).Value = s.Aylik[i];
                ws.Cell(r, vm.Aylar.Count + 2).Value = s.Toplam;
                ws.Cell(r, vm.Aylar.Count + 3).Value = Math.Round(s.Ortalama);
                if (s.SonDegisim.HasValue) ws.Cell(r, vm.Aylar.Count + 4).Value = s.SonDegisim.Value / 100.0;
                r++;
            }
            ws.Cell(r, 1).Value = "Toplam";
            for (var i = 0; i < vm.AyToplamlari.Length; i++) ws.Cell(r, i + 2).Value = vm.AyToplamlari[i];
            ws.Cell(r, vm.Aylar.Count + 2).Value = vm.Toplam;
            ws.Cell(r, vm.Aylar.Count + 3).Value = Math.Round(vm.AylikOrtalama);
            ws.Range(r, 1, r, sutun).Style.Font.Bold = true;
            ws.Range(r, 1, r, sutun).Style.Border.TopBorder = XLBorderStyleValues.Thin;

            ws.Range(5, 2, r, vm.Aylar.Count + 3).Style.NumberFormat.Format = "#,##0";
            ws.Range(5, vm.Aylar.Count + 4, r, vm.Aylar.Count + 4).Style.NumberFormat.Format = "+0%;-0%;0%";
            ws.SheetView.FreezeRows(4);
            ws.SheetView.FreezeColumns(1);
            ws.Columns().AdjustToContents();
            ws.Column(1).Width = Math.Min(45, ws.Column(1).Width);

            using var stream = new MemoryStream();
            wb.SaveAs(stream);
            var ad = $"Kullanim_{(vm.HastaneAdi ?? "Tum")}_{vm.Baslangic:yyyyMM}-{vm.Bitis:yyyyMM}.xlsx";
            foreach (var c in Path.GetInvalidFileNameChars()) ad = ad.Replace(c, '_');
            return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", ad);
        }

        [HttpGet]
        public async Task<IActionResult> SutKarsilastirma(int? hospitalId, int? year, int? month, int? ihaleYear, int? currentYear)
        {
            if (!hospitalId.HasValue || hospitalId.Value <= 0)
            {
                await LoadHospitalsAsync(null);
                ViewBag.DefaultYear = DateTime.Now.Year;
                ViewBag.DefaultMonth = DateTime.Now.Month;
                ViewBag.DefaultIhaleYear = DateTime.Now.Year - 1;
                ViewBag.DefaultCurrentYear = DateTime.Now.Year;
                return View("SutKarsilastirmaSelect");
            }

            int y = year ?? DateTime.Now.Year;
            int m = month ?? DateTime.Now.Month;
            int ihY = ihaleYear ?? (DateTime.Now.Year - 1);
            int curY = currentYear ?? DateTime.Now.Year;

            var exists = await _context.Hospitals.AsNoTracking().AnyAsync(x => x.HospitalID == hospitalId.Value);
            if (!exists)
            {
                await LoadHospitalsAsync(null);
                ViewBag.Error = "Seçilen hastane bulunamadı. Lütfen tekrar seçiniz.";
                ViewBag.DefaultYear = y;
                ViewBag.DefaultMonth = m;
                ViewBag.DefaultIhaleYear = ihY;
                ViewBag.DefaultCurrentYear = curY;
                return View("SutKarsilastirmaSelect");
            }

            var vm = await _sutService.BuildMonthlyAsync(hospitalId.Value, y, m, ihY, curY);
            return View("SutKarsilastirma", vm);
        }

        private async Task LoadHospitalsAsync(int? selectedHospitalId)
        {
            ViewBag.Hospitals = await _context.Hospitals.AsNoTracking()
                .OrderBy(x => x.HospitalName)
                .Select(x => new SelectListItem
                {
                    Value = x.HospitalID.ToString(),
                    Text = x.HospitalName,
                    Selected = selectedHospitalId.HasValue && x.HospitalID == selectedHospitalId.Value
                })
                .ToListAsync();
        }
    }
}