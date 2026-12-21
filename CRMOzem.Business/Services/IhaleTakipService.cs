using ClosedXML.Excel;
using CRMOzem.Business.Helpers;
using CRMOzem.Business.Interfaces;
using CRMOzem.Core.Models;
using CRMOzem.Core.ViewModels;
using CRMOzem.DataAccess.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace CRMOzem.Business.Services
{
    /// <summary>
    /// Hastane ihale takibi.
    ///
    ///   Kalan test   = İhale test sayısı − ihale başından itibaren çalışılan (birikimli)
    ///   Kalan puan   = Kalan test × İhale SUT puanı
    ///   Çalışılan    = O ay SGK SUT kodu (Test.SgkSutKodu) kalemle aynı olan testlerin istatistik toplamı
    ///                  (MonthlyStatistics — lojistiğin de kullandığı aynı giriş; burada yalnızca okunur)
    ///   Not: Test.SutCode referans/stok numarasıdır (lojistik eşleşmesi) — eşleşmede kullanılmaz, değiştirilmez.
    ///   Güncel SUT   = Seçili ayın yılının SUT puanı (TestSutPoints); yoksa en yakın önceki yıl
    /// </summary>
    public class IhaleTakipService : IIhaleTakipService
    {
        private static readonly CultureInfo TR = CultureInfo.GetCultureInfo("tr-TR");
        private const int MaksExcelAy = 60;
        private const int OrtalamaAy = 3;

        private readonly ApplicationDbContext _db;
        private readonly ILogger<IhaleTakipService> _log;

        public IhaleTakipService(ApplicationDbContext db, ILogger<IhaleTakipService> log)
        {
            _db = db;
            _log = log;
        }

        private static DateTime AyBasi(DateTime d) => new(d.Year, d.Month, 1);
        private static DateTime BuAy => AyBasi(DateTime.Today);
        private static int AyFarki(DateTime a, DateTime b) => (b.Year - a.Year) * 12 + b.Month - a.Month;

        private static DateTime? AyCoz(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            return DateTime.TryParseExact(s.Trim() + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var d) ? d : null;
        }

        private static string AyMetin(DateTime d) => d.ToString("yyyy-MM", CultureInfo.InvariantCulture);

        // ═══════════════════════════════════════════════════════════
        //  Hesap verisi — bir ihalenin bütün ayları tek seferde okunur
        // ═══════════════════════════════════════════════════════════

        private sealed class Hesap
        {
            public HastaneIhale Ihale = null!;
            public List<HastaneIhaleKalem> Kalemler = new();
            /// <summary>SUT anahtarı → ay → çalışılan</summary>
            public Dictionary<string, Dictionary<DateTime, int>> Aylik = new();
            /// <summary>Hastaneye herhangi bir test için istatistik girilmiş aylar.</summary>
            public SortedSet<DateTime> VeriAylari = new();
            public Dictionary<string, int> EslesenTest = new();
            public Dictionary<string, List<string>> BagliTestler = new();
            /// <summary>TestID → kalem anahtarı (hastanedeki eşleşen testler).</summary>
            public Dictionary<int, string> TestAnahtar = new();
            /// <summary>SUT anahtarı → (yıl, puan), yeniden eskiye.</summary>
            public Dictionary<string, List<(int Yil, decimal Puan)>> SutPuanlari = new();

            public int Calisilan(string anahtar, DateTime ay)
                => Aylik.TryGetValue(anahtar, out var m) && m.TryGetValue(ay, out var v) ? v : 0;

            public int Toplam(string anahtar, DateTime ilk, DateTime son)
                => Aylik.TryGetValue(anahtar, out var m) ? m.Where(x => x.Key >= ilk && x.Key <= son).Sum(x => x.Value) : 0;

            public (decimal Puan, bool Tanimli, int? Yil) Guncel(string anahtar, int yil, decimal yedek)
            {
                if (SutPuanlari.TryGetValue(anahtar, out var l))
                {
                    var p = l.FirstOrDefault(x => x.Yil <= yil);
                    if (p.Yil > 0) return (p.Puan, true, p.Yil);
                }
                return (yedek, false, null);
            }
        }

        private async Task<Hesap> HesapYukleAsync(HastaneIhale ihale, DateTime sonAy, CancellationToken ct)
        {
            var h = new Hesap
            {
                Ihale = ihale,
                Kalemler = ihale.Kalemler.OrderBy(k => k.Sira).ThenBy(k => k.TestAdi).ToList()
            };

            var anahtarlar = h.Kalemler.Select(k => k.SutAnahtar).ToHashSet();
            var ilk = AyBasi(ihale.BaslangicAyi);
            var kayitlar = await _db.MonthlyStatistics.AsNoTracking()
                .Where(s => s.HospitalID == ihale.HospitalID && s.Month >= ilk && s.Month <= sonAy)
                .Select(s => new { s.TestID, s.Month, s.TestCount })
                .ToListAsync(ct);

            // Hastanenin testleri: test seti + istatistiği olanlar
            var hastaneTestleri = (await _db.TestTemplates.AsNoTracking()
                    .Where(x => x.HospitalID == ihale.HospitalID)
                    .Select(x => x.TestID)
                    .ToListAsync(ct))
                .Concat(kayitlar.Select(k => k.TestID))
                .ToHashSet();

            // Test → kalem anahtarı (SGK SUT kodu eşleşen testler)
            var testler = await _db.Tests.AsNoTracking()
                .Where(t => t.SgkSutKodu != null && t.SgkSutKodu != "")
                .Select(t => new { t.TestID, t.TestName, t.SgkSutKodu })
                .ToListAsync(ct);
            var testAnahtar = h.TestAnahtar;
            foreach (var t in testler.OrderBy(t => t.TestName))
            {
                var a = SutKodu.Anahtar(t.SgkSutKodu);
                if (!anahtarlar.Contains(a) || !hastaneTestleri.Contains(t.TestID)) continue;
                testAnahtar[t.TestID] = a;
                h.EslesenTest[a] = h.EslesenTest.GetValueOrDefault(a) + 1;
                if (!h.BagliTestler.TryGetValue(a, out var l)) h.BagliTestler[a] = l = new List<string>();
                l.Add(t.TestName);
            }

            foreach (var k in kayitlar)
            {
                var ay = AyBasi(k.Month);
                h.VeriAylari.Add(ay);
                if (!testAnahtar.TryGetValue(k.TestID, out var a)) continue;
                if (!h.Aylik.TryGetValue(a, out var m)) h.Aylik[a] = m = new Dictionary<DateTime, int>();
                m[ay] = m.GetValueOrDefault(ay) + k.TestCount;
            }

            if (testAnahtar.Count > 0)
            {
                var ids = testAnahtar.Keys.ToList();
                var puanlar = await _db.TestSutPoints.AsNoTracking()
                    .Where(p => ids.Contains(p.TestID))
                    .Select(p => new { p.TestID, p.Year, p.Point })
                    .ToListAsync(ct);

                foreach (var g in puanlar.GroupBy(p => testAnahtar[p.TestID]))
                {
                    h.SutPuanlari[g.Key] = g.GroupBy(p => p.Year)
                        .Select(y => (y.Key, y.OrderBy(p => p.TestID).First().Point))
                        .OrderByDescending(x => x.Key)
                        .ToList();
                }
            }

            return h;
        }

        private static List<IhaleTakipKalemSatirVm> Satirlar(Hesap h, DateTime ay)
        {
            var ilk = AyBasi(h.Ihale.BaslangicAyi);
            var bitis = h.Ihale.BitisAyi.HasValue ? AyBasi(h.Ihale.BitisAyi.Value) : (DateTime?)null;

            // Ortalama için son (en çok) 3 veri ayı
            var ortAylari = h.VeriAylari.Where(a => a >= ilk && a <= ay).Reverse().Take(OrtalamaAy).ToList();
            int? kalanSure = bitis.HasValue ? Math.Max(0, AyFarki(ay, bitis.Value)) : null;

            var liste = new List<IhaleTakipKalemSatirVm>(h.Kalemler.Count);
            int sira = 1;
            foreach (var k in h.Kalemler)
            {
                var g = h.Guncel(k.SutAnahtar, ay.Year, k.IhaleSutPuani);
                var s = new IhaleTakipKalemSatirVm
                {
                    Sira = sira++,
                    SutKodu = k.SutKodu,
                    TestAdi = k.TestAdi,
                    IhaleSutPuani = k.IhaleSutPuani,
                    IhaleTestSayisi = k.IhaleTestSayisi,
                    Calisilan = h.Calisilan(k.SutAnahtar, ay),
                    OncekiKumulatif = ay > ilk ? h.Toplam(k.SutAnahtar, ilk, ay.AddMonths(-1)) : 0,
                    GuncelSutPuani = g.Puan,
                    GuncelSutTanimli = g.Tanimli,
                    GuncelSutKaynakYil = g.Yil,
                    EslesenTestSayisi = h.EslesenTest.GetValueOrDefault(k.SutAnahtar),
                    BagliTestler = h.BagliTestler.GetValueOrDefault(k.SutAnahtar) ?? new List<string>()
                };

                if (ortAylari.Count > 0)
                {
                    var ort = (decimal)ortAylari.Sum(a => h.Calisilan(k.SutAnahtar, a)) / ortAylari.Count;
                    s.AylikOrtalama = Math.Round(ort, 1);
                    if (ort > 0 && s.Kalan > 0) s.TukenmeAy = Math.Round(s.Kalan / ort, 2);
                }

                s.Durum = s.EslesenTestSayisi == 0 ? IhaleKalemDurum.Eslesmedi
                    : s.Kalan < 0 ? IhaleKalemDurum.Asildi
                    : kalanSure.HasValue && s.TukenmeAy.HasValue && s.TukenmeAy.Value < kalanSure.Value ? IhaleKalemDurum.BitistenOnceTukenir
                    : s.IhaleTestSayisi > 0 && s.KullanimOrani >= 0.9m ? IhaleKalemDurum.Yaklasiyor
                    : IhaleKalemDurum.Normal;

                liste.Add(s);
            }
            return liste;
        }

        private static List<IhaleTakipAySatirVm> AyOzeti(Hesap h, DateTime sonAy)
        {
            var ilk = AyBasi(h.Ihale.BaslangicAyi);
            var ihalePuan = h.Kalemler.Sum(k => k.IhaleSutPuani * k.IhaleTestSayisi);
            var ihaleTest = h.Kalemler.Sum(k => k.IhaleTestSayisi);

            var liste = new List<IhaleTakipAySatirVm>();
            int kumTest = 0;
            decimal kumPuan = 0;
            for (var ay = ilk; ay <= sonAy; ay = ay.AddMonths(1))
            {
                var r = new IhaleTakipAySatirVm { Ay = ay, VeriVar = h.VeriAylari.Contains(ay) };
                foreach (var k in h.Kalemler)
                {
                    var c = h.Calisilan(k.SutAnahtar, ay);
                    if (c == 0) continue;
                    r.Calisilan += c;
                    r.CalisilanSut += c * k.IhaleSutPuani;
                    r.CalisilanGuncelSut += c * h.Guncel(k.SutAnahtar, ay.Year, k.IhaleSutPuani).Puan;
                }
                kumTest += r.Calisilan;
                kumPuan += r.CalisilanSut;
                r.KalanTest = ihaleTest - kumTest;
                r.KalanPuan = ihalePuan - kumPuan;
                r.GerceklesmeOrani = ihalePuan > 0 ? kumPuan / ihalePuan : 0m;
                liste.Add(r);
            }
            return liste;
        }

        /// <summary>Takipte gösterilecek son ay: bu ay, ihale bittiyse bitiş ayı.</summary>
        private static DateTime TakipSonAyi(HastaneIhale i)
        {
            var son = BuAy;
            if (i.BitisAyi.HasValue && AyBasi(i.BitisAyi.Value) < son) son = AyBasi(i.BitisAyi.Value);
            var ilk = AyBasi(i.BaslangicAyi);
            return son < ilk ? ilk : son;
        }

        private static (decimal? Oran, int? Toplam, int Gecen) Sure(HastaneIhale i, DateTime ay)
        {
            var ilk = AyBasi(i.BaslangicAyi);
            var gecen = Math.Max(0, AyFarki(ilk, ay) + 1);
            if (!i.BitisAyi.HasValue) return (null, null, gecen);
            var toplam = Math.Max(1, AyFarki(ilk, AyBasi(i.BitisAyi.Value)) + 1);
            gecen = Math.Min(gecen, toplam);
            return ((decimal)gecen / toplam, toplam, gecen);
        }

        // ═══════════════════════════════════════════════════════════
        //  Liste
        // ═══════════════════════════════════════════════════════════

        public async Task<IhaleTakipIndexVm> IndexAsync(CancellationToken ct = default)
        {
            var vm = new IhaleTakipIndexVm();

            var ihaleler = await _db.HastaneIhaleleri.AsNoTracking()
                .Include(i => i.Hospital)
                .Include(i => i.Kalemler)
                .AsSplitQuery()
                .OrderBy(i => i.Hospital!.HospitalName)
                .ToListAsync(ct);

            foreach (var i in ihaleler.Where(x => x.Aktif))
            {
                var son = TakipSonAyi(i);
                var h = await HesapYukleAsync(i, son, ct);
                var satirlar = Satirlar(h, son);
                var sure = Sure(i, son);

                vm.Ihaleler.Add(new IhaleTakipHastaneSatirVm
                {
                    HastaneIhaleID = i.HastaneIhaleID,
                    HospitalID = i.HospitalID,
                    HastaneAdi = i.Hospital?.HospitalName ?? "—",
                    IhaleNo = i.IhaleNo,
                    BaslangicAyi = i.BaslangicAyi,
                    BitisAyi = i.BitisAyi,
                    SonVeriAyi = h.VeriAylari.Count > 0 ? h.VeriAylari.Max : null,
                    KalemSayisi = satirlar.Count,
                    IhaleToplamTest = satirlar.Sum(s => s.IhaleTestSayisi),
                    CalisilanToplamTest = satirlar.Sum(s => s.Kumulatif),
                    IhaleToplamPuan = satirlar.Sum(s => s.IhaleToplamPuan),
                    CalisilanPuan = satirlar.Sum(s => s.KumulatifPuan),
                    SureOrani = sure.Oran,
                    AsilanKalem = satirlar.Count(s => s.Durum == IhaleKalemDurum.Asildi),
                    TukenecekKalem = satirlar.Count(s => s.Durum == IhaleKalemDurum.BitistenOnceTukenir),
                    EslesmeyenKalem = satirlar.Count(s => s.Durum == IhaleKalemDurum.Eslesmedi)
                });
            }

            vm.GecmisIhaleler = ihaleler.Where(x => !x.Aktif)
                .OrderByDescending(x => x.BaslangicAyi)
                .Select(x => new IhaleTakipGecmisVm
                {
                    HastaneIhaleID = x.HastaneIhaleID,
                    HastaneAdi = x.Hospital?.HospitalName ?? "—",
                    IhaleNo = x.IhaleNo,
                    BaslangicAyi = x.BaslangicAyi,
                    BitisAyi = x.BitisAyi,
                    KalemSayisi = x.Kalemler.Count
                }).ToList();

            var aktifHastaneler = vm.Ihaleler.Select(x => x.HospitalID).ToHashSet();
            vm.IhalesizHastaneler = await _db.Hospitals.AsNoTracking()
                .Where(x => x.Aktif)
                .OrderBy(x => x.HospitalName)
                .Select(x => new IhaleTakipHastaneSecimVm { HospitalID = x.HospitalID, HastaneAdi = x.HospitalName })
                .ToListAsync(ct);
            vm.IhalesizHastaneler.RemoveAll(x => aktifHastaneler.Contains(x.HospitalID));

            return vm;
        }

        // ═══════════════════════════════════════════════════════════
        //  Tanım formu
        // ═══════════════════════════════════════════════════════════

        public async Task<IhaleTanimFormVm> YeniFormAsync(int? hospitalId, CancellationToken ct = default)
        {
            var vm = new IhaleTanimFormVm
            {
                BaslangicAyi = AyMetin(BuAy),
                IhaleSutYili = DateTime.Today.Year,
                GuncelSutYili = DateTime.Today.Year
            };

            if (hospitalId is > 0)
            {
                var hst = await _db.Hospitals.AsNoTracking().FirstOrDefaultAsync(x => x.HospitalID == hospitalId, ct);
                if (hst != null)
                {
                    vm.HospitalID = hst.HospitalID;
                    vm.IhaleNo = hst.IhaleNumarasi;
                    if (hst.IhaleTarihi.HasValue)
                    {
                        var bas = AyBasi(hst.IhaleTarihi.Value);
                        vm.BaslangicAyi = AyMetin(bas);
                        vm.IhaleSutYili = bas.Year;
                    }

                    // Hastanenin önceki ihalesi varsa kalemler ve test bağlantıları ondan gelir (miktarlar boş)
                    var onceki = await _db.HastaneIhaleleri.AsNoTracking()
                        .Include(x => x.Kalemler)
                        .Where(x => x.HospitalID == hst.HospitalID)
                        .OrderByDescending(x => x.Aktif).ThenByDescending(x => x.BaslangicAyi)
                        .FirstOrDefaultAsync(ct);

                    if (onceki != null && onceki.Kalemler.Count > 0)
                    {
                        vm.IhaleNo = null;
                        vm.Kalemler = onceki.Kalemler.OrderBy(k => k.Sira).Select(k => new IhaleTanimKalemVm
                        {
                            SutKodu = k.SutKodu,
                            TestAdi = k.TestAdi,
                            IhaleSutPuani = k.IhaleSutPuani
                        }).ToList();
                        vm.Uyarilar.Add("Kalemler hastanenin önceki ihalesinden getirildi. İhale test sayılarını ve SUT puanlarını yeni ihaleye göre girin ya da ihale Excel'ini yükleyin.");
                        await KodluTestleriBaglaAsync(vm, ct);
                        await GuncelPuanlariDoldurAsync(vm, ct);
                    }
                    else
                    {
                        await TestSetindenDoldurAsync(vm, ct);
                    }
                }
            }

            await FormuZenginlestirAsync(vm, ct);
            return vm;
        }

        public async Task<IhaleTanimFormVm?> DuzenleFormAsync(int hastaneIhaleId, CancellationToken ct = default)
        {
            var i = await _db.HastaneIhaleleri.AsNoTracking()
                .Include(x => x.Kalemler)
                .FirstOrDefaultAsync(x => x.HastaneIhaleID == hastaneIhaleId, ct);
            if (i == null) return null;

            var vm = new IhaleTanimFormVm
            {
                HastaneIhaleID = i.HastaneIhaleID,
                HospitalID = i.HospitalID,
                IhaleNo = i.IhaleNo,
                BaslangicAyi = AyMetin(i.BaslangicAyi),
                BitisAyi = i.BitisAyi.HasValue ? AyMetin(i.BitisAyi.Value) : null,
                IhaleSutYili = i.IhaleSutYili,
                GuncelSutYili = DateTime.Today.Year,
                Aciklama = i.Aciklama,
                Kalemler = i.Kalemler.OrderBy(k => k.Sira).Select(k => new IhaleTanimKalemVm
                {
                    SutKodu = k.SutKodu,
                    TestAdi = k.TestAdi,
                    IhaleSutPuani = k.IhaleSutPuani,
                    IhaleTestSayisi = k.IhaleTestSayisi
                }).ToList()
            };

            await KodluTestleriBaglaAsync(vm, ct);
            await GuncelPuanlariDoldurAsync(vm, ct);
            await FormuZenginlestirAsync(vm, ct);
            return vm;
        }

        /// <summary>Güncel SUT sütunu boş kalemlere SUT tablosundaki GuncelSutYili puanını (bağlı ilk testten) yazar.</summary>
        private async Task GuncelPuanlariDoldurAsync(IhaleTanimFormVm vm, CancellationToken ct)
        {
            var puan = await PuanlarAsync(vm.Kalemler.SelectMany(k => k.TestIdleri), vm.GuncelSutYili, ct);
            foreach (var k in vm.Kalemler.Where(k => !k.GuncelSutPuani.HasValue))
                foreach (var id in k.TestIdleri)
                    if (puan.TryGetValue(id, out var p)) { k.GuncelSutPuani = p; break; }
        }

        /// <summary>
        /// Testi bağlı olmayan kalemlere, hastanenin test setinde SGK SUT kodu kalemle aynı olan testleri bağlar.
        /// Bağlanan kalem sayısını döner.
        /// </summary>
        private async Task<int> KodluTestleriBaglaAsync(IhaleTanimFormVm vm, CancellationToken ct)
        {
            if (vm.HospitalID <= 0) return 0;
            foreach (var k in vm.Kalemler) k.TestIdleri ??= new();
            var bos = vm.Kalemler.Where(k => k.TestIdleri.Count == 0 && SutKodu.Anahtar(k.SutKodu) != "").ToList();
            if (bos.Count == 0) return 0;

            var setTestleri = await _db.TestTemplates.AsNoTracking()
                .Where(x => x.HospitalID == vm.HospitalID && x.IsActive && x.Test.SgkSutKodu != null && x.Test.SgkSutKodu != "")
                .Select(x => new { x.TestID, x.Test.SgkSutKodu })
                .ToListAsync(ct);
            var kullanilan = vm.Kalemler.SelectMany(k => k.TestIdleri).ToHashSet();
            var harita = setTestleri.GroupBy(t => SutKodu.Anahtar(t.SgkSutKodu))
                .ToDictionary(g => g.Key, g => g.Select(t => t.TestID).ToList());

            int n = 0;
            foreach (var k in bos)
            {
                if (!harita.TryGetValue(SutKodu.Anahtar(k.SutKodu), out var ids)) continue;
                var serbest = ids.Where(id => !kullanilan.Contains(id)).ToList();
                if (serbest.Count == 0) continue;
                k.TestIdleri = serbest;
                foreach (var id in serbest) kullanilan.Add(id);
                n++;
            }
            return n;
        }

        /// <summary>TestID → o yılın SUT puanı.</summary>
        private async Task<Dictionary<int, decimal>> PuanlarAsync(IEnumerable<int> testIdleri, int yil, CancellationToken ct)
        {
            var ids = testIdleri.Distinct().ToList();
            if (ids.Count == 0) return new Dictionary<int, decimal>();
            return await _db.TestSutPoints.AsNoTracking()
                .Where(p => p.Year == yil && ids.Contains(p.TestID))
                .ToDictionaryAsync(p => p.TestID, p => p.Point, ct);
        }

        public async Task FormuZenginlestirAsync(IhaleTanimFormVm vm, CancellationToken ct = default)
        {
            foreach (var k in vm.Kalemler) k.TestIdleri = (k.TestIdleri ?? new()).Where(x => x > 0).Distinct().ToList();

            var setIdleri = new HashSet<int>();
            if (vm.HospitalID > 0)
            {
                vm.HastaneAdi ??= await _db.Hospitals.AsNoTracking()
                    .Where(x => x.HospitalID == vm.HospitalID)
                    .Select(x => x.HospitalName)
                    .FirstOrDefaultAsync(ct);

                if (vm.Yeni)
                {
                    var aktif = await _db.HastaneIhaleleri.AsNoTracking()
                        .Where(x => x.HospitalID == vm.HospitalID && x.Aktif)
                        .Select(x => new { x.IhaleNo, x.BaslangicAyi })
                        .FirstOrDefaultAsync(ct);
                    if (aktif != null)
                        vm.PasifeDusecekIhale = (string.IsNullOrWhiteSpace(aktif.IhaleNo) ? "" : aktif.IhaleNo + " · ")
                            + aktif.BaslangicAyi.ToString("MMMM yyyy", TR) + " başlangıçlı ihale";
                }

                setIdleri = (await _db.TestTemplates.AsNoTracking()
                    .Where(x => x.HospitalID == vm.HospitalID && x.IsActive)
                    .Select(x => x.TestID)
                    .ToListAsync(ct)).ToHashSet();
            }

            var secili = vm.Kalemler.SelectMany(k => k.TestIdleri).ToHashSet();
            var ids = setIdleri.Concat(secili).Distinct().ToList();
            var testler = ids.Count == 0 ? new() : await _db.Tests.AsNoTracking()
                .Where(t => ids.Contains(t.TestID))
                .Select(t => new { t.TestID, t.TestName, t.SutCode, t.SgkSutKodu, t.Platform, t.GirisTipi })
                .ToListAsync(ct);

            var cmp = StringComparer.Create(TR, true);
            vm.TestSecenekleri = testler
                .Select(t => new IhaleTestSecenekVm
                {
                    TestID = t.TestID,
                    Ad = t.TestName,
                    Ref = string.IsNullOrWhiteSpace(t.SutCode) ? null : t.SutCode.Trim(),
                    Platform = t.Platform,
                    SgkSutKodu = string.IsNullOrWhiteSpace(t.SgkSutKodu) ? null : t.SgkSutKodu,
                    KutuGirisli = t.GirisTipi == TestGirisTipi.Kutu,
                    SetDisi = !setIdleri.Contains(t.TestID)
                })
                .OrderBy(t => t.SetDisi).ThenBy(t => t.Ad, cmp)
                .ToList();

            var kutu = vm.TestSecenekleri.Where(t => t.KutuGirisli).Select(t => t.TestID).ToHashSet();
            foreach (var k in vm.Kalemler) k.KutuGirisli = k.TestIdleri.Any(kutu.Contains);

            vm.BaglanmamisTestler = vm.TestSecenekleri
                .Where(t => !t.SetDisi && !secili.Contains(t.TestID))
                .Select(t => t.Ad).ToList();
        }

        public async Task TestSetindenDoldurAsync(IhaleTanimFormVm vm, CancellationToken ct = default)
        {
            if (vm.HospitalID <= 0) return;

            var bagli = vm.Kalemler.SelectMany(k => k.TestIdleri ?? new()).ToHashSet();
            var setTestleri = await _db.TestTemplates.AsNoTracking()
                .Where(x => x.HospitalID == vm.HospitalID && x.IsActive)
                .Select(x => new { x.TestID, x.Test.TestName, x.Test.SgkSutKodu })
                .ToListAsync(ct);

            // SGK SUT kodu olan testler koduna göre tek kalemde toplanır (ör. iki platformun TSH'ı)
            var listedeki = vm.Kalemler.Select(k => SutKodu.Anahtar(k.SutKodu)).Where(a => a != "").ToHashSet();
            var yeni = setTestleri
                .Where(t => !bagli.Contains(t.TestID) && !listedeki.Contains(SutKodu.Anahtar(t.SgkSutKodu)))
                .GroupBy(t => SutKodu.Anahtar(t.SgkSutKodu) is var a && a != "" ? a : "#" + t.TestID)
                .Select(g => new IhaleTanimKalemVm
                {
                    SutKodu = g.Key.StartsWith("#") ? null : g.Key,
                    TestAdi = g.OrderBy(t => t.TestName).First().TestName,
                    TestIdleri = g.Select(t => t.TestID).ToList()
                })
                .OrderBy(k => k.TestAdi, StringComparer.Create(TR, true))
                .ToList();
            if (yeni.Count == 0) return;

            var ihaleP = await PuanlarAsync(yeni.SelectMany(k => k.TestIdleri), vm.IhaleSutYili, ct);
            var guncelP = await PuanlarAsync(yeni.SelectMany(k => k.TestIdleri), vm.GuncelSutYili, ct);
            foreach (var k in yeni)
            {
                var id = k.TestIdleri[0];
                if (ihaleP.TryGetValue(id, out var p)) k.IhaleSutPuani = p;
                if (guncelP.TryGetValue(id, out var g)) k.GuncelSutPuani = g;
            }

            vm.Kalemler = vm.Kalemler.Where(k => !BosKalem(k)).Concat(yeni).ToList();
        }

        private static bool BosKalem(IhaleTanimKalemVm k)
            => string.IsNullOrWhiteSpace(k.SutKodu) && string.IsNullOrWhiteSpace(k.TestAdi)
               && !k.IhaleSutPuani.HasValue && !k.IhaleTestSayisi.HasValue && !k.GuncelSutPuani.HasValue
               && (k.TestIdleri == null || k.TestIdleri.Count == 0);

        // ═══════════════════════════════════════════════════════════
        //  Test önerisi (kalem ↔ sistem testi)
        // ═══════════════════════════════════════════════════════════

        private static readonly HashSet<string> DolguKelimeler = new()
        {
            "veya", "ve", "ile", "serum", "plazma", "serumplazma", "benzeri", "kemiluminesans", "kemoluminesans",
            "elisa", "eia", "meia", "assay", "mikropartikul", "immun", "yontem", "yontemi", "kit", "test", "testi",
            "tayini", "kantitatif", "kalitatif", "otomatik", "cihaz", "kan", "idrar"
        };

        private static string AdNormal(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            var t = s.ToLower(TR)
                .Replace('ı', 'i').Replace('ğ', 'g').Replace('ü', 'u').Replace('ş', 's').Replace('ö', 'o').Replace('ç', 'c')
                .Replace('â', 'a').Replace('î', 'i').Replace('û', 'u').Replace("ß", "b");
            var sb = new System.Text.StringBuilder(t.Length);
            foreach (var c in t) sb.Append(char.IsLetterOrDigit(c) ? c : ' ');
            return string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }

        /// <summary>Adın karşılaştırılacak biçimleri: tamamı, parantez öncesi, parantez içi ("Anti TPO", "AFP").</summary>
        private static List<HashSet<string>> AdBicimleri(string? ad)
        {
            var sonuc = new List<HashSet<string>>();
            if (string.IsNullOrWhiteSpace(ad)) return sonuc;
            void Ekle(string x)
            {
                var k = AdNormal(x).Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Where(w => !DolguKelimeler.Contains(w)).ToHashSet();
                if (k.Count > 0 && !sonuc.Any(v => v.SetEquals(k))) sonuc.Add(k);
            }
            Ekle(ad);
            var p = ad.IndexOf('(');
            if (p > 0)
            {
                Ekle(ad[..p]);
                var q = ad.IndexOf(')', p);
                Ekle(q > p ? ad[(p + 1)..q] : ad[(p + 1)..]);
            }
            return sonuc;
        }

        /// <summary>0–1 arası benzerlik; birebir aynı biçim 1.</summary>
        private static double Benzerlik(List<HashSet<string>> a, List<HashSet<string>> b)
        {
            double en = 0;
            foreach (var x in a)
                foreach (var y in b)
                {
                    if (x.SetEquals(y)) return 1;
                    var ortak = x.Count(y.Contains);
                    if (ortak == 0) continue;
                    var dice = 2.0 * ortak / (x.Count + y.Count);
                    // Kısa biçim uzun biçimin tamamen içindeyse ("Vitamin D" ⊂ "25 hidroksi vitamin d")
                    var kapsama = (double)ortak / Math.Min(x.Count, y.Count);
                    var skor = Math.Max(dice, kapsama * 0.85);
                    if (skor > en) en = skor;
                }
            return en;
        }

        public async Task<int> TestleriOnerAsync(IhaleTanimFormVm vm, CancellationToken ct = default)
        {
            if (vm.HospitalID <= 0) return 0;
            foreach (var k in vm.Kalemler) k.TestIdleri ??= new();

            var setTestleri = await _db.TestTemplates.AsNoTracking()
                .Where(x => x.HospitalID == vm.HospitalID && x.IsActive)
                .Select(x => new { x.TestID, x.Test.TestName })
                .ToListAsync(ct);
            if (setTestleri.Count == 0) return 0;
            // Başka bir SUT kodu taşıyan testler ad önerisine girmez (başka kalemin testi)
            var kodlu = (await _db.Tests.AsNoTracking()
                .Where(t => t.SgkSutKodu != null && t.SgkSutKodu != "")
                .Select(t => t.TestID).ToListAsync(ct)).ToHashSet();

            // 1) SGK SUT kodu kalemle aynı olan testler (kesin eşleşme, öneri sayılmaz)
            await KodluTestleriBaglaAsync(vm, ct);

            var kullanilan = vm.Kalemler.SelectMany(k => k.TestIdleri).ToHashSet();
            var bos = vm.Kalemler.Where(k => k.TestIdleri.Count == 0 && !BosKalem(k)).ToList();
            if (bos.Count == 0) return 0;

            var setIdleri = setTestleri.Select(t => t.TestID).ToHashSet();
            var bicimler = setTestleri.ToDictionary(t => t.TestID, t => AdBicimleri(t.TestName));
            int sayi = 0;

            foreach (var k in bos)
            {
                List<int> secim = new();

                // 2) Ad benzerliği
                {
                    var kb = AdBicimleri(k.TestAdi);
                    if (kb.Count == 0) continue;
                    var skorlar = setTestleri
                        .Where(t => !kullanilan.Contains(t.TestID) && !kodlu.Contains(t.TestID))
                        .Select(t => (t.TestID, Skor: Benzerlik(kb, bicimler[t.TestID])))
                        .Where(x => x.Skor > 0)
                        .OrderByDescending(x => x.Skor)
                        .ToList();

                    var tam = skorlar.Where(x => x.Skor >= 0.999).Select(x => x.TestID).ToList();
                    // Birden çok tam eşleşme yalnızca adları farklıysa (aynı testin platformları: "TSH (Architect)",
                    // "TSH (Alinity)") birlikte bağlanır; adı birebir aynı testler belirsizdir, kullanıcıya bırakılır.
                    var adlar = setTestleri.Where(t => tam.Contains(t.TestID)).Select(t => AdNormal(t.TestName)).ToList();
                    if (tam.Count > 1 && adlar.Distinct().Count() < adlar.Count) tam.Clear();
                    if (tam.Count > 0) secim = tam;   // aynı testin farklı platformları (TSH Architect + Alinity)
                    else if (skorlar.Count > 0 && skorlar[0].Skor >= 0.75
                             && (skorlar.Count == 1 || skorlar[0].Skor - skorlar[1].Skor >= 0.15))
                        secim = new List<int> { skorlar[0].TestID };
                }

                if (secim.Count == 0) continue;
                k.TestIdleri = secim;
                k.Onerildi = true;
                foreach (var id in secim) kullanilan.Add(id);
                sayi++;
            }
            return sayi;
        }

        // ═══════════════════════════════════════════════════════════
        //  Excel'den ihale kalemleri
        // ═══════════════════════════════════════════════════════════

        private static string BaslikAnahtar(string? s)
            => (s ?? "").Replace("\r", " ").Replace("\n", " ").Trim().ToUpper(TR);

        private sealed class Sutunlar
        {
            public int Kod, Ad, IhalePuan, IhaleTest, Guncel;
        }

        private static Sutunlar? BaslikCoz(IXLRow satir)
        {
            var s = new Sutunlar();
            foreach (var c in satir.CellsUsed())
            {
                var b = BaslikAnahtar(c.GetString());
                int col = c.Address.ColumnNumber;
                if (b.Contains("SUT KODU")) s.Kod = col;
                else if (b.StartsWith("İHALE SUT")) s.IhalePuan = col;
                else if (b.StartsWith("İHALE TEST")) s.IhaleTest = col;
                else if (b.StartsWith("GÜNCEL SUT")) s.Guncel = col;
                else if (s.Ad == 0 && (b == "TEST" || b.StartsWith("TEST ") || b.StartsWith("TEST(") || b.StartsWith("TEST ADI")))
                    s.Ad = col;
            }
            return s.Kod > 0 && s.Ad > 0 && s.IhaleTest > 0 ? s : null;
        }

        private static string Metin(IXLCell c)
        {
            if (c.IsEmpty()) return "";
            if (c.DataType == XLDataType.Number)
            {
                var d = c.GetDouble();
                return d == Math.Floor(d) ? ((long)d).ToString(CultureInfo.InvariantCulture) : d.ToString(CultureInfo.InvariantCulture);
            }
            return c.GetFormattedString().Trim();
        }

        private static decimal? Sayi(IXLCell c)
        {
            if (c.IsEmpty()) return null;
            try
            {
                if (c.DataType == XLDataType.Number) return (decimal)c.GetDouble();
                if (c.HasFormula && c.CachedValue.IsNumber) return (decimal)c.CachedValue.GetNumber();
            }
            catch { /* metin olarak dene */ }

            var s = c.GetFormattedString().Trim().Replace(" ", "");
            if (s == "" || s == "-") return null;
            if (decimal.TryParse(s, NumberStyles.Number, TR, out var tr)) return tr;
            if (decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out var inv)) return inv;
            return null;
        }

        public IhaleExcelOkuma ExcelOku(Stream dosya, string dosyaAdi)
        {
            var sonuc = new IhaleExcelOkuma();
            try
            {
                using var wb = new XLWorkbook(dosya);

                IXLWorksheet? ws = null;
                Sutunlar? col = null;
                int baslikSatir = 0;
                foreach (var w in wb.Worksheets)
                {
                    var son = Math.Min(15, w.LastRowUsed()?.RowNumber() ?? 0);
                    for (int r = 1; r <= son && col == null; r++)
                    {
                        col = BaslikCoz(w.Row(r));
                        if (col != null) { ws = w; baslikSatir = r; }
                    }
                    if (col != null) break;
                }

                if (ws == null || col == null)
                {
                    sonuc.Hata = "Dosyada \"SUT KODU\", \"TEST\" ve \"İHALE TEST SAYISI\" başlıklı bir tablo bulunamadı.";
                    return sonuc;
                }

                sonuc.SayfaAdi = ws.Name;
                var gorulen = new HashSet<string>();
                int bosArka = 0;
                var sonSatir = ws.LastRowUsed()?.RowNumber() ?? baslikSatir;

                for (int r = baslikSatir + 1; r <= sonSatir; r++)
                {
                    var row = ws.Row(r);
                    var kod = Metin(row.Cell(col.Kod));
                    var ad = Metin(row.Cell(col.Ad));

                    if (BaslikAnahtar(ad) == "TOPLAM" || BaslikAnahtar(kod) == "TOPLAM") break;
                    if (kod == "" && ad == "")
                    {
                        if (++bosArka >= 3) break;
                        continue;
                    }
                    bosArka = 0;

                    var anahtar = SutKodu.Anahtar(kod);
                    if (anahtar == "")
                    {
                        sonuc.Uyarilar.Add($"{r}. satır ({ad}): SUT kodu yok — kodu elle yazın.");
                    }
                    else if (!gorulen.Add(anahtar))
                    {
                        sonuc.Uyarilar.Add($"{r}. satır: {kod} kodu ikinci kez geçiyor, ilk satır alındı.");
                        continue;
                    }

                    var test = col.IhaleTest > 0 ? Sayi(row.Cell(col.IhaleTest)) : null;
                    sonuc.Kalemler.Add(new IhaleTanimKalemVm
                    {
                        SutKodu = anahtar == "" ? null : anahtar,
                        TestAdi = ad,
                        IhaleSutPuani = col.IhalePuan > 0 ? Yuvarla(Sayi(row.Cell(col.IhalePuan))) : null,
                        IhaleTestSayisi = test.HasValue ? (int)Math.Round(test.Value) : 0,
                        GuncelSutPuani = col.Guncel > 0 ? Yuvarla(Sayi(row.Cell(col.Guncel))) : null
                    });
                }

                if (sonuc.Kalemler.Count == 0)
                {
                    sonuc.Hata = $"\"{ws.Name}\" sayfasında başlığın altında kalem bulunamadı.";
                    return sonuc;
                }

                sonuc.Basarili = true;
                return sonuc;
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "İhale Excel'i okunamadı: {Dosya}", dosyaAdi);
                sonuc.Hata = "Dosya okunamadı. Excel (.xlsx) dosyası olduğundan emin olun.";
                return sonuc;
            }
        }

        private static decimal? Yuvarla(decimal? d) => d.HasValue ? Math.Round(d.Value, 2) : null;

        // ═══════════════════════════════════════════════════════════
        //  Kaydet / sil
        // ═══════════════════════════════════════════════════════════

        public async Task<IhaleKayitSonuc> KaydetAsync(IhaleTanimFormVm vm, string? kullaniciAd, CancellationToken ct = default)
        {
            var sonuc = new IhaleKayitSonuc();
            var hatalar = sonuc.Hatalar;

            if (vm.HospitalID <= 0 || !await _db.Hospitals.AnyAsync(x => x.HospitalID == vm.HospitalID, ct))
                hatalar.Add("Hastane seçin.");

            var bas = AyCoz(vm.BaslangicAyi);
            var bit = AyCoz(vm.BitisAyi);
            if (!bas.HasValue) hatalar.Add("İhale başlangıç ayını seçin.");
            if (!string.IsNullOrWhiteSpace(vm.BitisAyi) && !bit.HasValue) hatalar.Add("Bitiş ayı geçersiz.");
            if (bas.HasValue && bit.HasValue && bit.Value < bas.Value) hatalar.Add("Bitiş ayı başlangıç ayından önce olamaz.");
            if (vm.IhaleSutYili < 2000 || vm.IhaleSutYili > 2100) hatalar.Add("İhale SUT yılı geçersiz.");
            if (vm.GuncelSutYili < 2000 || vm.GuncelSutYili > 2100) hatalar.Add("Güncel SUT yılı geçersiz.");

            var kalemler = vm.Kalemler.Where(k => !BosKalem(k)).ToList();
            if (kalemler.Count == 0) hatalar.Add("En az bir kalem girin.");

            var anahtarlar = new HashSet<string>();
            int no = 0;
            foreach (var k in kalemler)
            {
                no++;
                var etiket = string.IsNullOrWhiteSpace(k.TestAdi) ? $"{no}. kalem" : $"{no}. kalem ({k.TestAdi!.Trim()})";
                var a = SutKodu.Anahtar(k.SutKodu);
                if (a == "") hatalar.Add($"{etiket}: SUT kodu boş.");
                else if (a.Length > 30) hatalar.Add($"{etiket}: SUT kodu çok uzun.");
                else if (!anahtarlar.Add(a)) hatalar.Add($"{etiket}: {a} kodu listede iki kez var.");
                if (string.IsNullOrWhiteSpace(k.TestAdi)) hatalar.Add($"{no}. kalem: test adı boş.");
                if (!k.IhaleSutPuani.HasValue) hatalar.Add($"{etiket}: ihale SUT puanı boş.");
                else if (k.IhaleSutPuani < 0) hatalar.Add($"{etiket}: ihale SUT puanı eksi olamaz.");
                if (k.IhaleTestSayisi < 0) hatalar.Add($"{etiket}: ihale test sayısı eksi olamaz.");
                if (k.GuncelSutPuani < 0) hatalar.Add($"{etiket}: güncel SUT puanı eksi olamaz.");
                k.TestIdleri = (k.TestIdleri ?? new()).Where(x => x > 0).Distinct().ToList();
            }

            // Bir test tek kaleme bağlanabilir (yoksa çalışılan iki kez düşülür)
            var tumTestler = kalemler.SelectMany(k => k.TestIdleri).ToList();
            var testAdlari = tumTestler.Count == 0 ? new Dictionary<int, string>() : await _db.Tests.AsNoTracking()
                .Where(t => tumTestler.Contains(t.TestID))
                .ToDictionaryAsync(t => t.TestID, t => t.TestName, ct);
            foreach (var id in tumTestler.Distinct())
            {
                if (!testAdlari.ContainsKey(id)) { hatalar.Add($"Seçilen bir test (#{id}) bulunamadı."); continue; }
                var bagliKalemler = kalemler.Where(k => k.TestIdleri.Contains(id)).Select(k => k.TestAdi?.Trim()).ToList();
                if (bagliKalemler.Count > 1)
                    hatalar.Add($"\"{testAdlari[id]}\" testi birden çok kaleme bağlı ({string.Join(", ", bagliKalemler)}). Bir test yalnızca bir kaleme bağlanabilir.");
            }

            if (hatalar.Count > 0) return sonuc;

            HastaneIhale ihale;
            if (vm.Yeni)
            {
                ihale = new HastaneIhale
                {
                    HospitalID = vm.HospitalID,
                    OlusturanAd = Kisalt(kullaniciAd, 150),
                    OlusturmaTarihi = DateTime.Now
                };
                _db.HastaneIhaleleri.Add(ihale);

                var eskiler = await _db.HastaneIhaleleri
                    .Where(x => x.HospitalID == vm.HospitalID && x.Aktif)
                    .ToListAsync(ct);
                foreach (var e in eskiler)
                {
                    e.Aktif = false;
                    e.GuncellemeTarihi = DateTime.Now;
                    e.GuncelleyenAd = Kisalt(kullaniciAd, 150);
                    sonuc.OncekiPasifeAlindi = true;
                }
            }
            else
            {
                var bulunan = await _db.HastaneIhaleleri
                    .Include(x => x.Kalemler)
                    .FirstOrDefaultAsync(x => x.HastaneIhaleID == vm.HastaneIhaleID, ct);
                if (bulunan == null)
                {
                    hatalar.Add("İhale bulunamadı.");
                    return sonuc;
                }
                ihale = bulunan;
                if (ihale.HospitalID != vm.HospitalID)
                {
                    hatalar.Add("Kayıtlı ihalenin hastanesi değiştirilemez.");
                    return sonuc;
                }
                ihale.GuncellemeTarihi = DateTime.Now;
                ihale.GuncelleyenAd = Kisalt(kullaniciAd, 150);
                _db.HastaneIhaleKalemleri.RemoveRange(ihale.Kalemler);   // bağlantılar cascade
                ihale.Kalemler.Clear();
            }

            ihale.IhaleNo = Kisalt(vm.IhaleNo?.Trim(), 100);
            ihale.BaslangicAyi = bas!.Value;
            ihale.BitisAyi = bit;
            ihale.IhaleSutYili = vm.IhaleSutYili;
            ihale.Aciklama = Kisalt(vm.Aciklama?.Trim(), 500);

            int sira = 1;
            foreach (var k in kalemler)
            {
                var a = SutKodu.Anahtar(k.SutKodu);
                ihale.Kalemler.Add(new HastaneIhaleKalem
                {
                    Sira = sira++,
                    SutKodu = a,
                    SutAnahtar = a,
                    TestAdi = Kisalt(k.TestAdi!.Trim(), 300)!,
                    IhaleSutPuani = Math.Round(k.IhaleSutPuani!.Value, 2),
                    IhaleTestSayisi = k.IhaleTestSayisi ?? 0
                });
            }

            // Test bağlantıları → testlerin SGK SUT kodu (Test.SutCode'a dokunulmaz)
            var secilen = new Dictionary<int, string>();
            foreach (var k in kalemler)
                foreach (var id in k.TestIdleri)
                    secilen[id] = SutKodu.Anahtar(k.SutKodu);
            var kalemKodlari = kalemler.Select(k => SutKodu.Anahtar(k.SutKodu)).ToHashSet();
            var setIdleri = await _db.TestTemplates.AsNoTracking()
                .Where(x => x.HospitalID == vm.HospitalID && x.IsActive)
                .Select(x => x.TestID)
                .ToListAsync(ct);
            var secilenIdler = secilen.Keys.ToList();
            var ilgiliTestler = await _db.Tests
                .Where(t => secilenIdler.Contains(t.TestID)
                            || (setIdleri.Contains(t.TestID) && t.SgkSutKodu != null && t.SgkSutKodu != ""))
                .ToListAsync(ct);
            foreach (var t in ilgiliTestler)
            {
                var mevcutKod = SutKodu.Anahtar(t.SgkSutKodu);
                if (secilen.TryGetValue(t.TestID, out var yeniKod))
                {
                    if (mevcutKod == yeniKod) continue;
                    t.SgkSutKodu = yeniKod;
                    sonuc.GuncellenenTestKodu++;
                }
                else if (kalemKodlari.Contains(mevcutKod))
                {
                    // Kullanıcı bu testi kalemden çıkardı
                    t.SgkSutKodu = null;
                    sonuc.KaldirilanTestKodu++;
                }
            }

            // Güncel SUT puanları → SUT puan tablosu (kaleme bağlı her test için, GuncelSutYili)
            var guncel = new Dictionary<int, decimal>();
            foreach (var k in kalemler.Where(k => k.GuncelSutPuani.HasValue))
                foreach (var id in k.TestIdleri)
                    guncel[id] = Math.Round(k.GuncelSutPuani!.Value, 2);
            if (guncel.Count > 0)
            {
                var ids = guncel.Keys.ToList();
                var mevcut = await _db.TestSutPoints
                    .Where(p => p.Year == vm.GuncelSutYili && ids.Contains(p.TestID))
                    .ToDictionaryAsync(p => p.TestID, ct);
                foreach (var (testId, puan) in guncel)
                {
                    if (mevcut.TryGetValue(testId, out var p))
                    {
                        if (p.Point == puan) continue;
                        p.Point = puan;
                    }
                    else
                    {
                        _db.TestSutPoints.Add(new TestSutPoint { TestID = testId, Year = vm.GuncelSutYili, Point = puan });
                    }
                    sonuc.YazilanSutPuani++;
                }
            }

            await _db.SaveChangesAsync(ct);
            sonuc.Basarili = true;
            sonuc.HastaneIhaleID = ihale.HastaneIhaleID;
            return sonuc;
        }

        private static string? Kisalt(string? s, int n) => s == null ? null : s.Length <= n ? s : s[..n];

        public async Task<bool> SilAsync(int hastaneIhaleId, CancellationToken ct = default)
        {
            var i = await _db.HastaneIhaleleri.FirstOrDefaultAsync(x => x.HastaneIhaleID == hastaneIhaleId, ct);
            if (i == null) return false;

            // Aktif ihale silinirse hastanenin en yeni geçmiş ihalesi yeniden aktif olur
            if (i.Aktif)
            {
                var onceki = await _db.HastaneIhaleleri
                    .Where(x => x.HospitalID == i.HospitalID && !x.Aktif && x.HastaneIhaleID != i.HastaneIhaleID)
                    .OrderByDescending(x => x.BaslangicAyi).ThenByDescending(x => x.HastaneIhaleID)
                    .FirstOrDefaultAsync(ct);
                if (onceki != null) onceki.Aktif = true;
            }

            _db.HastaneIhaleleri.Remove(i);   // kalemler cascade
            await _db.SaveChangesAsync(ct);
            return true;
        }

        // ═══════════════════════════════════════════════════════════
        //  Aylık takip
        // ═══════════════════════════════════════════════════════════

        public async Task<IhaleTakipDetayVm?> DetayAsync(int hastaneIhaleId, DateTime? ay, CancellationToken ct = default)
        {
            var i = await _db.HastaneIhaleleri.AsNoTracking()
                .Include(x => x.Hospital)
                .Include(x => x.Kalemler)
                .FirstOrDefaultAsync(x => x.HastaneIhaleID == hastaneIhaleId, ct);
            if (i == null) return null;

            var ilk = AyBasi(i.BaslangicAyi);
            var son = TakipSonAyi(i);
            var h = await HesapYukleAsync(i, son, ct);

            DateTime secili;
            if (ay.HasValue) secili = AyBasi(ay.Value);
            else secili = h.VeriAylari.Count > 0 ? h.VeriAylari.Max : son;
            if (secili < ilk) secili = ilk;
            if (secili > son) secili = son;

            var sure = Sure(i, secili);
            return new IhaleTakipDetayVm
            {
                HastaneIhaleID = i.HastaneIhaleID,
                HospitalID = i.HospitalID,
                HastaneAdi = i.Hospital?.HospitalName ?? "—",
                IhaleNo = i.IhaleNo,
                BaslangicAyi = i.BaslangicAyi,
                BitisAyi = i.BitisAyi,
                IhaleSutYili = i.IhaleSutYili,
                Aktif = i.Aktif,
                Aciklama = i.Aciklama,
                SeciliAy = secili,
                IlkAy = ilk,
                SonAy = son,
                SeciliAyVeriVar = h.VeriAylari.Contains(secili),
                Satirlar = Satirlar(h, secili),
                Aylar = AyOzeti(h, secili),
                SureOrani = sure.Oran,
                ToplamAy = sure.Toplam,
                GecenAy = sure.Gecen
            };
        }

        public async Task<(byte[] Icerik, string DosyaAdi)?> ExcelOlusturAsync(int hastaneIhaleId, DateTime? sonAy, CancellationToken ct = default)
        {
            var i = await _db.HastaneIhaleleri.AsNoTracking()
                .Include(x => x.Hospital)
                .Include(x => x.Kalemler)
                .FirstOrDefaultAsync(x => x.HastaneIhaleID == hastaneIhaleId, ct);
            if (i == null) return null;

            var ilk = AyBasi(i.BaslangicAyi);
            var son = TakipSonAyi(i);
            if (sonAy.HasValue)
            {
                var s = AyBasi(sonAy.Value);
                if (s >= ilk && s <= son) son = s;
            }
            if (AyFarki(ilk, son) + 1 > MaksExcelAy) ilk = son.AddMonths(-(MaksExcelAy - 1));

            var h = await HesapYukleAsync(i, son, ct);
            var aylar = new List<(DateTime Ay, List<IhaleTakipKalemSatirVm> Satirlar)>();
            for (var a = ilk; a <= son; a = a.AddMonths(1))
                aylar.Add((a, Satirlar(h, a)));

            var hastane = i.Hospital?.HospitalName ?? "Hastane";
            var icerik = IhaleTakipExcel.Olustur(hastane, i.IhaleNo, aylar, AyBasi(i.BaslangicAyi));
            var dosyaAdi = $"Ihale_Takip_{DosyaAdiTemizle(hastane)}_{son:yyyy-MM}.xlsx";
            return (icerik, dosyaAdi);
        }

        private static string DosyaAdiTemizle(string s)
        {
            var harita = new Dictionary<char, char>
            {
                ['ç'] = 'c', ['Ç'] = 'C', ['ğ'] = 'g', ['Ğ'] = 'G', ['ı'] = 'i', ['İ'] = 'I',
                ['ö'] = 'o', ['Ö'] = 'O', ['ş'] = 's', ['Ş'] = 'S', ['ü'] = 'u', ['Ü'] = 'U'
            };
            var chars = s.Select(c => harita.TryGetValue(c, out var r) ? r : c)
                .Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray();
            var t = new string(chars);
            while (t.Contains("__")) t = t.Replace("__", "_");
            t = t.Trim('_');
            return t.Length > 60 ? t[..60] : (t == "" ? "Hastane" : t);
        }

        // ═══════════════════════════════════════════════════════════
        //  İstatistik giriş ekranı
        // ═══════════════════════════════════════════════════════════

        public async Task<Dictionary<int, IhaleGirisBilgi>> GirisBilgileriAsync(int hospitalId, DateTime ay, CancellationToken ct = default)
        {
            var sonuc = new Dictionary<int, IhaleGirisBilgi>();
            var m = AyBasi(ay);

            var i = await _db.HastaneIhaleleri.AsNoTracking()
                .Include(x => x.Kalemler)
                .Where(x => x.HospitalID == hospitalId && x.Aktif && x.BaslangicAyi <= m && (x.BitisAyi == null || x.BitisAyi >= m))
                .FirstOrDefaultAsync(ct);
            if (i == null || i.Kalemler.Count == 0) return sonuc;

            var h = await HesapYukleAsync(i, m, ct);
            var ilk = AyBasi(i.BaslangicAyi);
            foreach (var k in h.Kalemler)
            {
                var bilgi = new IhaleGirisBilgi
                {
                    KalemAnahtar = k.SutAnahtar,
                    KalemAdi = k.TestAdi,
                    IhaleTestSayisi = k.IhaleTestSayisi,
                    Kalan = k.IhaleTestSayisi - h.Toplam(k.SutAnahtar, ilk, m),
                    OrtakTestSayisi = h.EslesenTest.GetValueOrDefault(k.SutAnahtar)
                };
                foreach (var (testId, a) in h.TestAnahtar)
                    if (a == k.SutAnahtar) sonuc.TryAdd(testId, bilgi);
            }
            return sonuc;
        }
    }
}
