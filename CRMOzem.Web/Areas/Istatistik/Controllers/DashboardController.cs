using CRMOzem.Business.Interfaces;
using CRMOzem.DataAccess.Context;
using CRMOzem.Web.Areas.Istatistik.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.IO;

namespace CRMOzem.Web.Areas.Istatistik.Controllers
{
    [Area("Istatistik")]
    [Authorize(Roles = "İstatistik,Yönetici")]
    public class DashboardController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IDashboardService _service;
        private readonly IWebHostEnvironment _env; // webroot için

        public DashboardController(
            ApplicationDbContext context,
            IDashboardService service,
            IWebHostEnvironment env)
        {
            _context = context;
            _service = service;
            _env = env;
        }

        /// <summary>
        /// Sade özet: seçilen ay (varsayılan geçen ay) için toplam kullanım, veri girişi,
        /// son 12 ay, hastaneler ve en çok kullanılan testler. Sunucuda hesaplanır.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> Index(int? hastaneId, string? ay, CancellationToken ct)
        {
            var bugun = DateTime.Today;
            var secili = new DateTime(bugun.Year, bugun.Month, 1).AddMonths(-1);
            if (!string.IsNullOrEmpty(ay) && DateTime.TryParseExact(ay + "-01", "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var a))
                secili = a;

            var vm = new IstatistikOzet { Ay = secili, HastaneID = hastaneId };
            var bas12 = secili.AddMonths(-12);       // seçili aydan önceki 12 ay
            var son = secili.AddMonths(1);
            var once = secili.AddMonths(-1);

            var hastaneler = await _context.Hospitals.AsNoTracking()
                .Where(h => h.Aktif)
                .OrderBy(h => h.HospitalName)
                .Select(h => new { h.HospitalID, h.HospitalName })
                .ToListAsync(ct);
            vm.Hastaneler = hastaneler.Select(h => (h.HospitalID, h.HospitalName)).ToList();
            vm.HastaneAdi = hastaneler.FirstOrDefault(h => h.HospitalID == hastaneId)?.HospitalName;

            var q = _context.MonthlyStatistics.AsNoTracking().Where(m => m.Month >= bas12 && m.Month < son);
            if (hastaneId.HasValue) q = q.Where(m => m.HospitalID == hastaneId.Value);
            var satirlar = await q.Select(m => new { m.HospitalID, m.TestID, TestAdi = m.Test.TestName, m.Month, m.TestCount })
                                  .ToListAsync(ct);
            var ilkAy = await _context.MonthlyStatistics.AsNoTracking().Select(m => (DateTime?)m.Month).MinAsync(ct);
            vm.IlkAy = ilkAy.HasValue ? new DateTime(ilkAy.Value.Year, ilkAy.Value.Month, 1) : secili.AddMonths(-12);

            static DateTime AyBasi(DateTime d) => new(d.Year, d.Month, 1);
            var buAy = satirlar.Where(m => AyBasi(m.Month) == secili).ToList();
            var oncekiAy = satirlar.Where(m => AyBasi(m.Month) == once).ToList();
            var gecmis = satirlar.Where(m => m.Month < secili).ToList();

            int Ort<T>(IEnumerable<T> l, Func<T, DateTime> ayi, Func<T, int> deger)
            {
                var aylik = l.GroupBy(x => AyBasi(ayi(x))).Select(g => g.Sum(deger)).ToList();
                return aylik.Count == 0 ? 0 : (int)Math.Round(aylik.Average());
            }

            vm.BuAy = buAy.Sum(m => m.TestCount);
            vm.OncekiAy = oncekiAy.Sum(m => m.TestCount);
            vm.Ortalama = Ort(gecmis, m => m.Month, m => m.TestCount);
            vm.TestSayisi = buAy.Select(m => m.TestID).Distinct().Count();

            // Son 12 ay (seçili ay dahil)
            for (var d = secili.AddMonths(-11); d <= secili; d = d.AddMonths(1))
            {
                var l = satirlar.Where(m => AyBasi(m.Month) == d).ToList();
                vm.Aylar.Add(new OzetAy { Ay = d, Toplam = l.Sum(m => m.TestCount), HastaneSayisi = l.Select(m => m.HospitalID).Distinct().Count() });
            }

            // Veri girişi: test seti olan aktif hastanelerden o ay istatistik bekleniyor
            var setliHastaneler = await _context.TestTemplates.AsNoTracking()
                .Where(t => t.IsActive)
                .Select(t => t.HospitalID).Distinct().ToListAsync(ct);
            var beklenen = hastaneler.Where(h => setliHastaneler.Contains(h.HospitalID)
                                                 && (!hastaneId.HasValue || h.HospitalID == hastaneId)).ToList();
            var girilenler = buAy.Select(m => m.HospitalID).ToHashSet();
            var sonGiris = await _context.MonthlyStatistics.AsNoTracking()
                .GroupBy(m => m.HospitalID).Select(g => new { g.Key, Son = g.Max(x => x.Month) })
                .ToDictionaryAsync(x => x.Key, x => x.Son, ct);
            vm.Beklenen = beklenen.Count;
            vm.Girilen = beklenen.Count(h => girilenler.Contains(h.HospitalID));
            vm.Eksikler = beklenen.Where(h => !girilenler.Contains(h.HospitalID))
                .Select(h => new OzetHastane
                {
                    Id = h.HospitalID,
                    Ad = h.HospitalName,
                    SonGirilenAy = sonGiris.TryGetValue(h.HospitalID, out var sg) ? AyBasi(sg) : null
                }).ToList();

            // Hastaneler (tüm hastaneler görünümünde)
            if (!hastaneId.HasValue)
            {
                var adlar = hastaneler.ToDictionary(h => h.HospitalID, h => h.HospitalName);
                vm.HastaneSatirlari = satirlar.Select(m => m.HospitalID).Distinct()
                    .Where(adlar.ContainsKey)
                    .Select(id => new OzetHastane
                    {
                        Id = id,
                        Ad = adlar[id],
                        BuAy = buAy.Where(m => m.HospitalID == id).Sum(m => m.TestCount),
                        OncekiAy = oncekiAy.Where(m => m.HospitalID == id).Sum(m => m.TestCount),
                        Ortalama = Ort(gecmis.Where(m => m.HospitalID == id), m => m.Month, m => m.TestCount),
                        Girildi = girilenler.Contains(id)
                    })
                    .OrderByDescending(h => h.BuAy).ThenByDescending(h => h.Ortalama).ThenBy(h => h.Ad)
                    .ToList();
            }

            // Testler (aynı adlı testler tek satır)
            vm.Testler = satirlar.GroupBy(m => m.TestAdi.Trim())
                .Select(g => new OzetTest
                {
                    Ad = g.Key,
                    BuAy = g.Where(m => AyBasi(m.Month) == secili).Sum(m => m.TestCount),
                    OncekiAy = g.Where(m => AyBasi(m.Month) == once).Sum(m => m.TestCount),
                    Ortalama = Ort(g.Where(m => m.Month < secili), m => m.Month, m => m.TestCount)
                })
                .Where(t => t.BuAy > 0 || t.Ortalama > 0)
                .OrderByDescending(t => t.BuAy).ThenByDescending(t => t.Ortalama)
                .Take(hastaneId.HasValue ? 30 : 15)
                .ToList();

            return View(vm);
        }

        // ====================================================================
        // VERİ GİRİŞİ DURUMU
        // Seçilen ay için gönderim (MonthlyShipment) ve kullanım (MonthlyStatistics)
        // kaydı girilmiş hastaneleri raporlar.
        // ====================================================================
        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> GetMissingData(int? year, int? month, CancellationToken ct = default)
        {
            // Varsayılan: içinde bulunduğumuz ayın ÖNCEKİ ayı
            // (Örn: Ekim'deysek Eylül kontrol edilir)
            var now = DateTime.Now;
            var targetYear = year ?? now.AddMonths(-1).Year;
            var targetMonth = month ?? now.AddMonths(-1).Month;

            // Ay aralığı [monthStart, monthEnd) — SQL Server için index-friendly
            // MonthlyShipment.Month ve MonthlyStatistics.Month DateTime olduğu için
            // DATEPART yerine range query kullanmak hem index'i korur hem sadeleştirir.
            var monthStart = new DateTime(targetYear, targetMonth, 1);
            var monthEnd = monthStart.AddMonths(1);

            // Tüm hastaneler (alfabetik)
            var hospitals = await _context.Hospitals
                .AsNoTracking()
                .OrderBy(h => h.HospitalName)
                .Select(h => new { h.HospitalID, h.HospitalName })
                .ToListAsync(ct);

            // O ay için gönderim kaydı girilmiş hastane ID'leri
            var shipmentHospitalIds = await _context.MonthlyShipments
                .AsNoTracking()
                .Where(s => s.Month >= monthStart && s.Month < monthEnd)
                .Select(s => s.HospitalID)
                .Distinct()
                .ToListAsync(ct);

            // O ay için kullanım (MonthlyStatistics) kaydı girilmiş hastane ID'leri
            var usageHospitalIds = await _context.MonthlyStatistics
                .AsNoTracking()
                .Where(u => u.Month >= monthStart && u.Month < monthEnd)
                .Select(u => u.HospitalID)
                .Distinct()
                .ToListAsync(ct);

            var shipmentSet = shipmentHospitalIds.ToHashSet();
            var usageSet = usageHospitalIds.ToHashSet();

            var items = hospitals.Select(h =>
            {
                var hasShip = shipmentSet.Contains(h.HospitalID);
                var hasUse = usageSet.Contains(h.HospitalID);
                // Gönderim girişi yok: tamamlık yalnızca kullanım (istatistik) girişine bakar
                var status = hasUse ? "complete" : "empty";
                return new
                {
                    hospitalId = h.HospitalID,
                    hospitalName = h.HospitalName,
                    hasShipment = hasShip,
                    hasUsage = hasUse,
                    status
                };
            })
            // Önce boş, sonra yarı, en sonra tam; her grup içinde alfabetik
            .OrderBy(x => x.status == "empty" ? 0 : x.status == "partial" ? 1 : 2)
            .ThenBy(x => x.hospitalName)
            .ToList();

            var trCulture = new CultureInfo("tr-TR");

            return Json(new
            {
                year = targetYear,
                month = targetMonth,
                monthLabel = monthStart.ToString("MMMM yyyy", trCulture),
                monthShortLabel = monthStart.ToString("MMM yyyy", trCulture),
                totalHospitals = items.Count,
                completeCount = items.Count(x => x.status == "complete"),
                partialCount = items.Count(x => x.status == "partial"),
                emptyCount = items.Count(x => x.status == "empty"),
                hospitals = items
            });
        }


        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> GetKpis(int? hospitalId, DateTime? startDate, DateTime? endDate, CancellationToken ct)
            => Json(await _service.GetKpisAsync(hospitalId, startDate, endDate, ct));

        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> GetTrends(int? hospitalId, DateTime? startDate, DateTime? endDate, CancellationToken ct)
            => Json(await _service.GetTrendsAsync(hospitalId, startDate, endDate, ct));

        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> GetTopTests(int? hospitalId, DateTime? startDate, DateTime? endDate, int take = 10, CancellationToken ct = default)
        {
            var (ship, use) = await _service.GetTopTestsAsync(hospitalId, startDate, endDate, take, ct);
            return Json(new { shipments = ship, usage = use });
        }

        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> GetByHospital(DateTime? startDate, DateTime? endDate, int take = 12, CancellationToken ct = default)
            => Json(await _service.GetByHospitalAsync(startDate, endDate, take, ct));




        [HttpGet]
        public async Task<IActionResult> DownloadUsageTemplate(int? hospitalId, DateTime? month, CancellationToken ct)
        {
            if (hospitalId == null || hospitalId <= 0)
                return BadRequest("Lütfen bir hastane seçiniz.");

            var m = month ?? new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
            return await BuildTemplateAsync(hospitalId.Value, m, isShipment: false, ct);
        }

        [HttpGet]
        public async Task<IActionResult> DownloadShipmentTemplate(int? hospitalId, DateTime? month, CancellationToken ct)
        {
            if (hospitalId == null || hospitalId <= 0)
                return BadRequest("Lütfen bir hastane seçiniz.");

            var m = month ?? new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
            return await BuildTemplateAsync(hospitalId.Value, m, isShipment: true, ct);
        }

        private async Task<IActionResult> BuildTemplateAsync(int hospitalId, DateTime month, bool isShipment, CancellationToken ct)
        {
            OfficeOpenXml.ExcelPackage.LicenseContext = OfficeOpenXml.LicenseContext.NonCommercial;

            var hospital = await _context.Hospitals.AsNoTracking()
                .FirstOrDefaultAsync(x => x.HospitalID == hospitalId, ct);

            if (hospital == null) return NotFound("Hastane bulunamadı.");


            var activeTests = await _context.TestTemplates.AsNoTracking()
                .Include(t => t.Test)
                .Where(t => t.HospitalID == hospitalId && t.IsActive)
                .Select(t => new
                {
                    t.Test.TestID,
                    t.Test.TestName,
                    t.Test.SutCode,
                    t.Test.Kategori,
                    t.Test.Platform,
                    t.Test.GirisTipi,
                    t.Test.KutuBasinaAdet
                })
                .OrderBy(t => t.Platform)
                .ThenBy(t => t.Kategori)
                .ThenBy(t => t.TestName)
                .ToListAsync(ct);

            var trTR = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
            var monthLabel = month.ToString("MMMM yyyy", trTR);
            var moduleLabel = isShipment ? "Gönderim" : "Kullanım (İstatistik)";
            var amountLabel = isShipment ? "Gönderim Miktarı" : "Kullanılan Miktar";
            var accentColor = isShipment
                ? System.Drawing.Color.FromArgb(16, 185, 129)   // yeşil
                : System.Drawing.Color.FromArgb(99, 102, 241);  // mor

            using var package = new OfficeOpenXml.ExcelPackage();
            var ws = package.Workbook.Worksheets.Add(isShipment ? "Gonderim" : "Kullanim");

            // ═══ BAŞLIK ═══
            ws.Cells[1, 1].Value = $"{hospital.HospitalName} — {moduleLabel} Şablonu";
            ws.Cells[1, 1, 1, 5].Merge = true;
            ws.Cells[1, 1].Style.Font.Bold = true;
            ws.Cells[1, 1].Style.Font.Size = 14;
            ws.Cells[1, 1].Style.Font.Color.SetColor(System.Drawing.Color.White);
            ws.Cells[1, 1].Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
            ws.Cells[1, 1].Style.Fill.BackgroundColor.SetColor(accentColor);
            ws.Cells[1, 1].Style.HorizontalAlignment = OfficeOpenXml.Style.ExcelHorizontalAlignment.Center;
            ws.Cells[1, 1].Style.VerticalAlignment = OfficeOpenXml.Style.ExcelVerticalAlignment.Center;
            ws.Row(1).Height = 26;

            ws.Cells[2, 1].Value = $"Ay: {monthLabel}  •  Hastane ID: {hospitalId}  •  Oluşturma: {DateTime.Now:dd.MM.yyyy HH:mm}";
            ws.Cells[2, 1, 2, 5].Merge = true;
            ws.Cells[2, 1].Style.Font.Italic = true;
            ws.Cells[2, 1].Style.Font.Color.SetColor(System.Drawing.Color.Gray);

            ws.Cells[3, 1].Value = "⚠ SUT Kodu üzerinden eşleşme yapılır. Kodu değiştirmeyin. Sadece SARI kolonu doldurun.";
            ws.Cells[3, 1, 3, 5].Merge = true;
            ws.Cells[3, 1].Style.Font.Bold = true;
            ws.Cells[3, 1].Style.Font.Color.SetColor(System.Drawing.Color.FromArgb(180, 83, 9));
            ws.Cells[3, 1].Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
            ws.Cells[3, 1].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.FromArgb(254, 243, 199));

            // ═══ TABLO BAŞLIKLARI (SATIR 5) ═══
            string[] headers = { "SUT Kodu", "Test Adı", "Kategori", "Tip", amountLabel };
            for (int i = 0; i < headers.Length; i++)
            {
                var cell = ws.Cells[5, i + 1];
                cell.Value = headers[i];
                cell.Style.Font.Bold = true;
                cell.Style.Font.Color.SetColor(System.Drawing.Color.White);
                cell.Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                cell.Style.Fill.BackgroundColor.SetColor(accentColor);
                cell.Style.HorizontalAlignment = OfficeOpenXml.Style.ExcelHorizontalAlignment.Center;
                cell.Style.Border.BorderAround(OfficeOpenXml.Style.ExcelBorderStyle.Thin);
            }
            ws.Row(5).Height = 22;

            // ═══ VERİ SATIRLARI ═══
            int row = 6;
            if (activeTests.Count == 0)
            {
                ws.Cells[row, 1].Value = $"Bu hastanede aktif test bulunamadı. Önce 'Hastane Test Seti' ekranından test aktif edin.";
                ws.Cells[row, 1, row, 5].Merge = true;
                ws.Cells[row, 1].Style.Font.Italic = true;
                ws.Cells[row, 1].Style.Font.Color.SetColor(System.Drawing.Color.Gray);
            }
            else
            {
                foreach (var t in activeTests)
                {
                    ws.Cells[row, 1].Value = t.SutCode ?? "";
                    ws.Cells[row, 2].Value = t.TestName;
                    ws.Cells[row, 3].Value = t.Kategori ?? "";
                    ws.Cells[row, 4].Value = t.GirisTipi.ToString();

                    // SUT ve Test Adı kolonları KİLİTLİ (kullanıcı değiştirmesin)
                    ws.Cells[row, 1].Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                    ws.Cells[row, 1].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.FromArgb(241, 245, 249));
                    ws.Cells[row, 1].Style.Font.Name = "Consolas";
                    ws.Cells[row, 1].Style.Font.Bold = true;

                    ws.Cells[row, 2].Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                    ws.Cells[row, 2].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.FromArgb(248, 250, 252));

                    // Miktar kolonu (SARI - doldurulacak)
                    ws.Cells[row, 5].Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                    ws.Cells[row, 5].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.FromArgb(254, 249, 195));
                    ws.Cells[row, 5].Style.Border.BorderAround(OfficeOpenXml.Style.ExcelBorderStyle.Medium,
                        System.Drawing.Color.FromArgb(234, 179, 8));

                    // Tüm satır için hafif border
                    for (int c = 1; c <= 5; c++)
                    {
                        ws.Cells[row, c].Style.Border.Bottom.Style = OfficeOpenXml.Style.ExcelBorderStyle.Thin;
                        ws.Cells[row, c].Style.Border.Bottom.Color.SetColor(System.Drawing.Color.LightGray);
                    }

                    row++;
                }
            }

            // ═══ KOLON GENİŞLİKLERİ ═══
            ws.Column(1).Width = 15;   // SUT
            ws.Column(2).Width = 45;   // Test Adı
            ws.Column(3).Width = 22;   // Kategori
            ws.Column(4).Width = 10;   // Tip
            ws.Column(5).Width = 18;   // Miktar

            ws.View.FreezePanes(6, 1);
            ws.View.ShowGridLines = false;

            // ═══ BİLGİ NOTU (ALTA) ═══
            if (activeTests.Count > 0)
            {
                row += 2;
                ws.Cells[row, 1].Value = $"Toplam {activeTests.Count} aktif test listelendi.";
                ws.Cells[row, 1, row, 5].Merge = true;
                ws.Cells[row, 1].Style.Font.Italic = true;
                ws.Cells[row, 1].Style.Font.Color.SetColor(System.Drawing.Color.Gray);

                row++;
                ws.Cells[row, 1].Value = "Miktar kolonunu doldurup dosyayı 'Toplu Yükle' ekranından yükleyin. Boş bırakılan satırlar atlanır.";
                ws.Cells[row, 1, row, 5].Merge = true;
                ws.Cells[row, 1].Style.Font.Italic = true;
                ws.Cells[row, 1].Style.Font.Color.SetColor(System.Drawing.Color.Gray);
            }

            // Dosya adı
            var safeName = string.Join("_", hospital.HospitalName.Split(Path.GetInvalidFileNameChars()));
            var fileName = isShipment
                ? $"Gonderim_{safeName}_{month:yyyyMM}.xlsx"
                : $"Kullanim_{safeName}_{month:yyyyMM}.xlsx";

            var bytes = package.GetAsByteArray();
            const string contentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
            return File(bytes, contentType, fileName);
        }
    }
}