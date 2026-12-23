using CRMOzem.Business.Interfaces;
using CRMOzem.Core.Models;
using CRMOzem.Core.ViewModels;
using CRMOzem.Core.ViewModels.Admin;
using CRMOzem.DataAccess.Context;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using X.PagedList.Extensions;

namespace CRMOzem.Business.Services
{
    public class ReportService : IReportService
    {
        private readonly ApplicationDbContext _context;

        public ReportService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<List<ExpenseReportViewModel>> GetAllReportsAsync()
        {
            var reports = await _context.ExpenseReports
                .Include(r => r.ExpenseDetails)
                .Include(r => r.User)
                .ToListAsync();

            return reports.Select(report => new ExpenseReportViewModel
            {
                Id = report.Id,
                UserId = report.UserId,
                UserName = report.User?.FullName ?? "Bilinmiyor",
                MonthYear = report.MonthYear,
                TotalAmount = report.ExpenseDetails?.Sum(d => d.Amount) ?? 0,
                ExpenseDetails = report.ExpenseDetails?.Select(d => new ExpenseDetailViewModel
                {
                    Id = d.Id,
                    ReportId = d.ReportId,
                    Category = d.Category,
                    Description = d.Description,
                    Amount = d.Amount,
                    Date = d.Date,
                    PaymentMethod = d.PaymentMethod
                }).ToList() ?? new List<ExpenseDetailViewModel>()
            }).ToList();
        }

        public async Task<List<ExpenseReportViewModel>> GetReportsByUserIdAsync(string userId)
        {
            var reports = await _context.ExpenseReports
                .Where(r => r.UserId == userId)
                .Include(r => r.ExpenseDetails)
                .Include(r => r.User)
                .ToListAsync();

            return reports.Select(report => new ExpenseReportViewModel
            {
                Id = report.Id,
                UserId = report.UserId,
                UserName = report.User?.FullName ?? "Bilinmiyor",
                MonthYear = report.MonthYear,
                TotalAmount = report.ExpenseDetails?.Sum(d => d.Amount) ?? 0,
                ExpenseDetails = report.ExpenseDetails?.Select(d => new ExpenseDetailViewModel
                {
                    Id = d.Id,
                    ReportId = d.ReportId,
                    Category = d.Category,
                    Description = d.Description,
                    Amount = d.Amount,
                    Date = d.Date,
                    PaymentMethod = d.PaymentMethod
                }).ToList() ?? new List<ExpenseDetailViewModel>()
            }).ToList();
        }

        public async Task<List<ExpenseReportViewModel>> GetReportsByDateRangeAsync(DateTime startDate, DateTime endDate)
        {
            var reports = await _context.ExpenseReports
                .Where(r => r.MonthYear >= startDate && r.MonthYear <= endDate)
                .Include(r => r.ExpenseDetails)
                .Include(r => r.User)
                .ToListAsync();

            return reports.Select(report => new ExpenseReportViewModel
            {
                Id = report.Id,
                UserId = report.UserId,
                UserName = report.User?.FullName ?? "Bilinmiyor",
                MonthYear = report.MonthYear,
                TotalAmount = report.ExpenseDetails?.Sum(d => d.Amount) ?? 0,
                ExpenseDetails = report.ExpenseDetails?.Select(d => new ExpenseDetailViewModel
                {
                    Id = d.Id,
                    ReportId = d.ReportId,
                    Category = d.Category,
                    Description = d.Description,
                    Amount = d.Amount,
                    Date = d.Date,
                    PaymentMethod = d.PaymentMethod
                }).ToList() ?? new List<ExpenseDetailViewModel>()
            }).ToList();
        }

        public async Task<List<MonthlyExpenseSummaryViewModel>> GetMonthlyExpenseSummaryAsync(int year)
        {
            // Artık rapor bazlı toplam yerine detaylar üzerinden hesaplıyoruz
            var reports = await _context.ExpenseReports
                .Include(r => r.ExpenseDetails)
                .Where(r => r.MonthYear.Year == year)
                .ToListAsync();

            return reports
                .GroupBy(r => r.MonthYear.Month)
                .Select(g => new MonthlyExpenseSummaryViewModel
                {
                    Month = g.Key,
                    TotalAmount = g.Sum(r => r.ExpenseDetails.Sum(d => d.Amount))
                })
                .OrderBy(x => x.Month)
                .ToList();
        }
        //son eklenen methodlar 

        // ── Ortak yardımcılar ──

        /// <summary>Kartlı kullanıcı tanımlıysa onların Id'leri; hiç tanımlı değilse null (herkes).</summary>
        private async Task<HashSet<string>?> KartliKullanicilarAsync(CancellationToken ct)
        {
            var idler = await _context.Users.AsNoTracking().Where(u => u.MasrafKartiVar).Select(u => u.Id).ToListAsync(ct);
            return idler.Count == 0 ? null : idler.ToHashSet();
        }

        private async Task<List<SelectListItem>> KullaniciSecenekleriAsync(HashSet<string>? kartli, CancellationToken ct)
        {
            var users = await _context.Users.AsNoTracking()
                .Select(u => new { u.Id, u.FullName })
                .ToListAsync(ct);
            var tr = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
            return users.Where(u => kartli == null || kartli.Contains(u.Id))
                .OrderBy(u => u.FullName, StringComparer.Create(tr, true))
                .Select(u => new SelectListItem { Value = u.Id, Text = u.FullName })
                .ToList();
        }

        private async Task<List<SelectListItem>> KategoriSecenekleriAsync(int? secili, CancellationToken ct)
        {
            var secenekler = await CRMOzem.Business.Helpers.MasrafKategoriDeposu.SeceneklerAsync(_context, ct);
            var liste = new List<SelectListItem>();
            foreach (var g in secenekler.GroupBy(s => (s.UstId, s.UstAd)))
            {
                if (g.Key.UstId is int ustId)
                {
                    var grup = new SelectListGroup { Name = g.Key.UstAd };
                    liste.Add(new SelectListItem { Value = ustId.ToString(), Text = g.Key.UstAd + " (tümü)", Group = grup, Selected = secili == ustId });
                    liste.AddRange(g.Select(s => new SelectListItem { Value = s.Id.ToString(), Text = s.Ad, Group = grup, Selected = secili == s.Id }));
                }
                else
                    liste.AddRange(g.Select(s => new SelectListItem { Value = s.Id.ToString(), Text = s.Ad, Selected = secili == s.Id }));
            }
            liste.Add(new SelectListItem { Value = "-1", Text = "Sınıflandırılmamış", Selected = secili == -1 });
            return liste;
        }

        /// <summary>Kalemin ana kategorisi (Id, ad); sınıflandırılmamışsa (null, "Sınıflandırılmamış").</summary>
        private sealed record KalemSatir(int Id, int ReportId, string UserId, string UserName, DateTime Tarih, string Category,
                                         string Aciklama, decimal Tutar, int? KategoriId, int? AnaId, string AnaAd, string? AltAd);

        private async Task<List<KalemSatir>> KalemlerAsync(IQueryable<ExpenseDetail> q, CancellationToken ct)
        {
            var ham = await q.AsNoTracking().Select(d => new
            {
                d.Id,
                d.ReportId,
                d.Report.UserId,
                UserName = d.Report.User != null ? d.Report.User.FullName : "Bilinmeyen",
                d.Date,
                d.Category,
                d.Description,
                d.Amount,
                d.KategoriId,
                Ad = d.Kategori != null ? d.Kategori.Ad : null,
                UstId = d.Kategori != null ? d.Kategori.UstKategoriId : null,
                UstAd = d.Kategori != null && d.Kategori.UstKategori != null ? d.Kategori.UstKategori.Ad : null
            }).ToListAsync(ct);
            return ham.Select(d => new KalemSatir(d.Id, d.ReportId, d.UserId, d.UserName ?? "Bilinmeyen", d.Date, d.Category ?? "", d.Description ?? "", d.Amount,
                d.KategoriId,
                d.KategoriId == null ? null : (d.UstId ?? d.KategoriId),
                d.KategoriId == null ? "Sınıflandırılmamış" : (d.UstAd ?? d.Ad ?? d.Category ?? ""),
                d.UstAd != null ? d.Ad : null)).ToList();
        }

        private static bool KategoriUyar(KalemSatir k, int? kategoriId) =>
            kategoriId is null || (kategoriId == -1 ? k.KategoriId == null : k.KategoriId == kategoriId || k.AnaId == kategoriId);

        public async Task<AdminExpenseIndexVm> GetAdminIndexAsync(AdminExpenseFilterVm filter, int pageSize = 20, CancellationToken ct = default)
        {
            filter ??= new AdminExpenseFilterVm();
            var kartli = await KartliKullanicilarAsync(ct);

            // 1) Raporlar (kişi / yıl / ay süzgeci veritabanında)
            var rq = _context.ExpenseReports.AsNoTracking().AsQueryable();
            if (kartli != null) rq = rq.Where(r => kartli.Contains(r.UserId));
            if (!string.IsNullOrEmpty(filter.UserId)) rq = rq.Where(r => r.UserId == filter.UserId);
            if (filter.Year.HasValue) rq = rq.Where(r => r.MonthYear.Year == filter.Year.Value);
            if (filter.Month.HasValue) rq = rq.Where(r => r.MonthYear.Month == filter.Month.Value);
            var raporlar = await rq.Select(r => new { r.Id, r.UserId, UserName = r.User != null ? r.User.FullName : "Bilinmeyen", r.MonthYear }).ToListAsync(ct);
            var raporIdleri = raporlar.Select(r => r.Id).ToList();

            // 2) Kalemler (kategori süzgeci kalem bazında: toplam yalnızca o kategoriyi gösterir)
            var kalemler = (await KalemlerAsync(_context.ExpenseDetails.Where(d => raporIdleri.Contains(d.ReportId)), ct))
                .Where(k => KategoriUyar(k, filter.KategoriId))
                .ToList();
            var kalemByRapor = kalemler.ToLookup(k => k.ReportId);

            var rows = raporlar
                .Select(r =>
                {
                    var l = kalemByRapor[r.Id].ToList();
                    return new ExpenseReportRowVm
                    {
                        Id = r.Id,
                        UserId = r.UserId,
                        UserName = r.UserName ?? "Bilinmeyen",
                        MonthYear = r.MonthYear,
                        TotalAmount = l.Sum(x => x.Tutar),
                        IslemSayisi = l.Count,
                        BaskinKategori = l.GroupBy(x => x.AnaAd).OrderByDescending(g => g.Sum(x => x.Tutar)).Select(g => g.Key).FirstOrDefault()
                    };
                })
                .Where(r => filter.KategoriId == null || r.IslemSayisi > 0)
                .Where(r => !filter.MinAmount.HasValue || r.TotalAmount >= filter.MinAmount.Value)
                .Where(r => !filter.MaxAmount.HasValue || r.TotalAmount <= filter.MaxAmount.Value)
                .ToList();

            // 3) Son 6 ay kıvılcımı (kişi bazında)
            var userIds = rows.Select(r => r.UserId).Distinct().ToList();
            var altiAyOnce = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1).AddMonths(-5);
            var spark = (await _context.ExpenseDetails.AsNoTracking()
                    .Where(d => userIds.Contains(d.Report.UserId) && d.Report.MonthYear >= altiAyOnce)
                    .Select(d => new { d.Report.UserId, d.Report.MonthYear, d.Amount })
                    .ToListAsync(ct))
                .GroupBy(x => (x.UserId, x.MonthYear.Year, x.MonthYear.Month))
                .ToDictionary(g => g.Key, g => g.Sum(x => x.Amount));
            foreach (var row in rows)
                row.Sparkline = Enumerable.Range(0, 6).Select(i => altiAyOnce.AddMonths(i))
                    .Select(m => spark.TryGetValue((row.UserId, m.Year, m.Month), out var v) ? v : 0m).ToList();

            // 4) Sıralama
            rows = (filter.SortColumn, filter.SortDirection) switch
            {
                ("TotalAmount", "asc") => rows.OrderBy(r => r.TotalAmount).ToList(),
                ("TotalAmount", _) => rows.OrderByDescending(r => r.TotalAmount).ToList(),
                ("UserName", "asc") => rows.OrderBy(r => r.UserName).ToList(),
                ("UserName", "desc") => rows.OrderByDescending(r => r.UserName).ToList(),
                ("MonthYear", "asc") => rows.OrderBy(r => r.MonthYear).ToList(),
                _ => rows.OrderByDescending(r => r.MonthYear).ToList()
            };

            // 5) Özet
            var gorunenRapor = rows.Select(r => r.Id).ToHashSet();
            var gorunenKalem = kalemler.Where(k => gorunenRapor.Contains(k.ReportId)).ToList();
            var summary = new ExpenseSummaryVm
            {
                SeciliDonemToplam = rows.Sum(r => r.TotalAmount),
                SeciliDonemIslemSayisi = rows.Sum(r => r.IslemSayisi),
                OrtalamaIslemTutari = rows.Sum(r => r.IslemSayisi) > 0 ? Math.Round(rows.Sum(r => r.TotalAmount) / rows.Sum(r => r.IslemSayisi), 2) : 0
            };

            var yil = filter.Year ?? DateTime.Now.Year;
            // Yıl toplamı masraf tarihine göre (Grafikler sayfasıyla aynı)
            var yilBas = new DateTime(yil, 1, 1); var yilSon = yilBas.AddYears(1);
            var yq = _context.ExpenseDetails.AsNoTracking().Where(d => d.Date >= yilBas && d.Date < yilSon);
            if (kartli != null) yq = yq.Where(d => kartli.Contains(d.Report.UserId));
            if (!string.IsNullOrEmpty(filter.UserId)) yq = yq.Where(d => d.Report.UserId == filter.UserId);
            summary.YilToplam = (await KalemlerAsync(yq, ct)).Where(k => KategoriUyar(k, filter.KategoriId)).Sum(k => k.Tutar);

            summary.EnYuksekHarcayan = rows.GroupBy(r => new { r.UserId, r.UserName })
                .Select(g => new TopUserMiniVm { UserId = g.Key.UserId, FullName = g.Key.UserName, Toplam = g.Sum(x => x.TotalAmount) })
                .OrderByDescending(x => x.Toplam).FirstOrDefault();
            var tek = gorunenKalem.OrderByDescending(k => k.Tutar).FirstOrDefault();
            if (tek != null)
                summary.EnYuksekTekHarcama = new ExpenseHighlightVm
                {
                    ReportId = tek.ReportId,
                    Aciklama = tek.Aciklama,
                    Kategori = tek.Category,
                    FullName = tek.UserName,
                    Tarih = tek.Tarih,
                    Tutar = tek.Tutar
                };

            // 6) Seçenekler
            var years = await _context.ExpenseReports.AsNoTracking()
                .Select(r => r.MonthYear.Year).Distinct().OrderByDescending(y => y).ToListAsync(ct);

            return new AdminExpenseIndexVm
            {
                Filter = filter,
                Summary = summary,
                PagedReports = rows.ToPagedList(filter.Page, pageSize),
                Users = await KullaniciSecenekleriAsync(kartli, ct),
                AvailableYears = years,
                KategoriSecenekleri = await KategoriSecenekleriAsync(filter.KategoriId, ct),
                KartFiltresi = kartli != null,
                SiniflandirilmamisKalem = await _context.ExpenseDetails.CountAsync(d => d.KategoriId == null, ct)
            };
        }

        public async Task<AdminExpenseDetailsVm?> GetAdminDetailsAsync(int reportId, CancellationToken ct = default)
        {
            var report = await _context.ExpenseReports.AsNoTracking()
                .Include(r => r.User)
                .Include(r => r.ExpenseDetails)
                .FirstOrDefaultAsync(r => r.Id == reportId, ct);

            if (report == null) return null;

            var details = report.ExpenseDetails ?? new List<ExpenseDetail>();
            var toplam = details.Sum(d => d.Amount);
            var top3Ids = details.OrderByDescending(d => d.Amount).Take(3).Select(d => d.Id).ToList();

            var vm = new AdminExpenseDetailsVm
            {
                ReportId = report.Id,
                UserId = report.UserId,
                UserName = report.User?.FullName ?? "Bilinmeyen",
                MonthYear = report.MonthYear,
                Toplam = toplam,
                IslemSayisi = details.Count,
                OrtalamaIslem = details.Count > 0 ? Math.Round(toplam / details.Count, 2) : 0
            };

            var enYuksek = details.OrderByDescending(d => d.Amount).FirstOrDefault();
            if (enYuksek != null)
            {
                vm.EnYuksek = new ExpenseDetailHighlightVm
                {
                    ExpenseId = enYuksek.Id,
                    Aciklama = enYuksek.Description,
                    Kategori = enYuksek.Category,
                    Tarih = enYuksek.Date,
                    Tutar = enYuksek.Amount
                };
            }

            vm.KategoriDagilim = details
                .GroupBy(d => d.Category)
                .Select(g => new CategoryBreakdownVm
                {
                    Kategori = g.Key,
                    Toplam = g.Sum(x => x.Amount),
                    IslemSayisi = g.Count(),
                    Yuzde = toplam > 0 ? Math.Round((g.Sum(x => x.Amount) / toplam) * 100, 1) : 0
                })
                .OrderByDescending(c => c.Toplam)
                .ToList();

            vm.Detaylar = details
                .OrderByDescending(d => d.Date)
                .Select(d => new ExpenseDetailRowVm
                {
                    Id = d.Id,
                    Tarih = d.Date,
                    Kategori = d.Category,
                    Aciklama = d.Description,
                    OdemeYontemi = d.PaymentMethod.ToString(),
                    Tutar = d.Amount,
                    YuksekRank = top3Ids.IndexOf(d.Id) is int idx && idx >= 0 ? idx + 1 : null
                })
                .ToList();

            return vm;
        }

        public async Task<AdminExpenseChartsVm> GetAdminChartsAsync(string? userId, int? year, CancellationToken ct = default)
            => await GetAdminChartsAsync(userId, year, null, ct);

        public async Task<AdminExpenseChartsVm> GetAdminChartsAsync(string? userId, int? year, int? kategoriId, CancellationToken ct = default)
        {
            int yil = year ?? DateTime.Now.Year;
            var kartli = await KartliKullanicilarAsync(ct);
            var tr = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");

            var bas = new DateTime(yil - 1, 1, 1);
            var son = new DateTime(yil + 1, 1, 1);
            var q = _context.ExpenseDetails.Where(d => d.Date >= bas && d.Date < son);
            if (kartli != null) q = q.Where(d => kartli.Contains(d.Report.UserId));
            if (!string.IsNullOrEmpty(userId)) q = q.Where(d => d.Report.UserId == userId);
            var hepsi = (await KalemlerAsync(q, ct)).Where(k => KategoriUyar(k, kategoriId)).ToList();
            var details = hepsi.Where(k => k.Tarih.Year == yil).ToList();
            var onceki = hepsi.Where(k => k.Tarih.Year == yil - 1).ToList();

            var aylik = Enumerable.Range(1, 12).Select(m => new MonthlyTrendPointVm
            {
                Year = yil,
                Month = m,
                Label = tr.TextInfo.ToTitleCase(new DateTime(yil, m, 1).ToString("MMM", tr)),
                Toplam = details.Where(d => d.Tarih.Month == m).Sum(d => d.Tutar)
            }).ToList();
            var oncekiAylik = Enumerable.Range(1, 12).Select(m => onceki.Where(d => d.Tarih.Month == m).Sum(d => d.Tutar)).ToArray();

            // Geçen yılın aynı dönemi: bu yıl veri olan son aya kadar
            var sonAy = details.Count == 0 ? 0 : details.Max(d => d.Tarih.Month);
            var oncekiAyniDonem = oncekiAylik.Take(sonAy).Sum();

            var toplam = details.Sum(d => d.Tutar);

            var kategori = details.GroupBy(d => (d.AnaId, d.AnaAd))
                .Select(g => new CategoryBreakdownVm
                {
                    KategoriId = g.Key.AnaId,
                    Kategori = g.Key.AnaAd,
                    Toplam = g.Sum(x => x.Tutar),
                    IslemSayisi = g.Count(),
                    Yuzde = toplam > 0 ? Math.Round(g.Sum(x => x.Tutar) / toplam * 100, 1) : 0,
                    Altlar = g.Where(x => x.AltAd != null).GroupBy(x => (x.KategoriId, x.AltAd)).Select(a => new CategoryBreakdownVm
                    {
                        KategoriId = a.Key.KategoriId,
                        Kategori = a.Key.AltAd!,
                        Toplam = a.Sum(x => x.Tutar),
                        IslemSayisi = a.Count(),
                        Yuzde = g.Sum(x => x.Tutar) > 0 ? Math.Round(a.Sum(x => x.Tutar) / g.Sum(x => x.Tutar) * 100, 1) : 0
                    }).OrderByDescending(a => a.Toplam).ToList()
                })
                .OrderBy(c => c.KategoriId == null)          // sınıflandırılmamış en sonda
                .ThenByDescending(c => c.Toplam)
                .ToList();

            var kategoriAy = kategori.Select(c => new KategoriAyVm
            {
                KategoriId = c.KategoriId,
                Kategori = c.Kategori,
                Aylik = Enumerable.Range(1, 12).Select(m => details.Where(d => d.AnaId == c.KategoriId && d.AnaAd == c.Kategori && d.Tarih.Month == m).Sum(d => d.Tutar)).ToArray()
            }).ToList();

            var kullanici = details.GroupBy(d => (d.UserId, d.UserName))
                .Select(g =>
                {
                    var baskin = g.GroupBy(x => x.AnaAd).OrderByDescending(x => x.Sum(y => y.Tutar)).First();
                    return new UserComparisonVm
                    {
                        UserId = g.Key.UserId,
                        FullName = g.Key.UserName,
                        Toplam = g.Sum(x => x.Tutar),
                        IslemSayisi = g.Count(),
                        BaskinKategori = baskin.Key,
                        BaskinKategoriTutar = baskin.Sum(x => x.Tutar)
                    };
                })
                .OrderByDescending(x => x.Toplam)
                .ToList();

            var top10 = details.OrderByDescending(d => d.Tutar).Take(10).Select(d => new TopExpenseVm
            {
                ReportId = d.ReportId,
                FullName = d.UserName,
                Kategori = d.Category,
                Aciklama = d.Aciklama,
                Tarih = d.Tarih,
                Tutar = d.Tutar
            }).ToList();

            var years = await _context.ExpenseReports.AsNoTracking()
                .Select(r => r.MonthYear.Year).Distinct().OrderByDescending(y => y).ToListAsync(ct);
            if (!years.Contains(DateTime.Now.Year)) years.Insert(0, DateTime.Now.Year);

            var veriliAy = aylik.Count(x => x.Toplam > 0);
            return new AdminExpenseChartsVm
            {
                SelectedUserId = userId,
                SelectedYear = yil,
                SelectedKategoriId = kategoriId,
                Users = await KullaniciSecenekleriAsync(kartli, ct),
                AvailableYears = years,
                KategoriSecenekleri = await KategoriSecenekleriAsync(kategoriId, ct),
                AylikTrend = aylik,
                OncekiYilAylik = oncekiAylik,
                OncekiYilAyniDonem = oncekiAyniDonem,
                KullaniciKarsilastirma = kullanici,
                KategoriDagilim = kategori,
                KategoriAy = kategoriAy,
                EnYuksek10 = top10,
                YilToplam = toplam,
                AylikOrtalama = veriliAy > 0 ? Math.Round(toplam / veriliAy, 2) : 0,
                KalemSayisi = details.Count,
                SiniflandirilmamisKalem = details.Count(d => d.KategoriId == null),
                KartFiltresi = kartli != null,
                KisiSayisi = kullanici.Count
            };
        }
    }
}
