using CRMOzem.Business.Helpers;
using CRMOzem.Business.Interfaces;
using CRMOzem.Core.Enums;
using CRMOzem.Core.Models;
using CRMOzem.Core.ViewModels;
using CRMOzem.DataAccess.Context;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace CRMOzem.Business.Services
{
    /// <summary>
    /// Test grupları. Bir istatistik testi (ör. "TSH") altında birden çok ürün/referans
    /// toplanır (Alinity/Architect, büyük/küçük kutu). İstatistik yalnızca ana teste girilir;
    /// sayım ve sipariş ürün bazında gelir, stok hesabı ana teste toplar.
    ///
    /// Gruba alma, ürünlere girilmiş istatistiği (ve hastane test seti, aylık hacim, SUT puanı,
    /// SGK SUT kodu kayıtlarını) ana teste TAŞIR. Aynı hastane-ay için birden çok kayıt varsa
    /// sayılar toplanır. Bu işlem geri alınamaz; önce <see cref="OnizleAsync"/> gösterilir.
    /// </summary>
    public class TestGrupService : ITestGrupService
    {
        public const string AnaKategori = "İstatistik testi";

        private static readonly CultureInfo TR = CultureInfo.GetCultureInfo("tr-TR");
        private static readonly Regex Parantez = new(@"\([^)]*\)|\[[^\]]*\]", RegexOptions.Compiled);
        private static readonly Regex Bosluk = new(@"\s+", RegexOptions.Compiled);
        private static readonly HashSet<string> PlatformSozcukleri = new(StringComparer.OrdinalIgnoreCase)
            { "alinity", "architect", "abbott", "arc" };

        private readonly ApplicationDbContext _db;
        public TestGrupService(ApplicationDbContext db) => _db = db;

        // ─────────────────────────────────────────────────────────────
        private sealed class TB
        {
            public int TestID { get; init; }
            public string TestName { get; init; } = "";
            public string? SutCode { get; init; }
            public string? SgkSutKodu { get; init; }
            public string? Kategori { get; init; }
            public string? Platform { get; init; }
            public TestGirisTipi GirisTipi { get; init; }
            public int? KutuBasinaAdet { get; init; }
            public int? AnaTestID { get; init; }
        }

        private async Task<List<TB>> TestlerAsync(CancellationToken ct) =>
            await _db.Tests.AsNoTracking().Select(t => new TB
            {
                TestID = t.TestID,
                TestName = t.TestName,
                SutCode = t.SutCode,
                SgkSutKodu = t.SgkSutKodu,
                Kategori = t.Kategori,
                Platform = t.Platform,
                GirisTipi = t.GirisTipi,
                KutuBasinaAdet = t.KutuBasinaAdet,
                AnaTestID = t.AnaTestID
            }).ToListAsync(ct);

        /// <summary>
        /// Gruba alınabilecek ürün: kalibratör, kontrol ya da sarf değil ve ana test değil.
        /// (Kategorisi "Architect IA" gibi tip bilgisi taşımayan istatistik testleri de dahil.)
        /// </summary>
        private static bool Reaktif(TB t) => ReaktifMi(t.TestName, t.Kategori);

        /// <summary>Kalibratör, kontrol ya da sarf olmayan ürün (istatistik alabilir / gruba girebilir).</summary>
        public static bool ReaktifMi(string? testAdi, string? kategori) =>
            kategori != AnaKategori
            && !(kategori ?? "").Contains("sarf", StringComparison.OrdinalIgnoreCase)
            && UrunTipiTespitHelper.Tespit(testAdi ?? "", kategori) is UrunTipi.Reaktif or UrunTipi.Diger;

        private static readonly Regex Ayrac = new(@"[^\p{L}\p{N}]+", RegexOptions.Compiled);

        /// <summary>Adın sözcükleri (sadeleştirilmiş): "TSH Reagent (Alinity)" → {tsh, reagent, alinity}.</summary>
        private static HashSet<string> Sozcukler(string? ad) =>
            Ayrac.Split(ad ?? "").Select(ReferansKodu.AdNormalize).Where(x => x.Length > 0).ToHashSet();

        /// <summary>"TSH (2 x 600T)" → "TSH", "TSH - 500(1x500)" → "TSH", "Alinity i TSH" → "TSH".</summary>
        public static string GorunenAd(string? ad)
        {
            if (string.IsNullOrWhiteSpace(ad)) return "";
            var s = Parantez.Replace(ad, " ");
            var tire = s.IndexOfAny(new[] { '–' });
            var i = s.IndexOf(" - ", StringComparison.Ordinal);
            if (i > 0) s = s[..i];
            else if (tire > 0) s = s[..tire];
            var sozcukler = Bosluk.Split(s.Trim()).Where(x => x.Length > 0).ToList();
            if (sozcukler.Count > 1 && PlatformSozcukleri.Contains(sozcukler[0]))
            {
                sozcukler.RemoveAt(0);
                if (sozcukler.Count > 1 && sozcukler[0].Length == 1) sozcukler.RemoveAt(0);   // "Alinity i TSH"
            }
            return string.Join(" ", sozcukler).Trim(' ', '-', '–', ',');
        }

        private static TgUrunVm Urun(TB t, Dictionary<int, int>? istatistik = null) => new()
        {
            TestID = t.TestID,
            TestName = t.TestName,
            Referans = t.SutCode,
            Platform = t.Platform,
            Kategori = t.Kategori,
            KutuBasinaAdet = t.GirisTipi == TestGirisTipi.Kutu ? t.KutuBasinaAdet : null,
            IstatistikSatir = istatistik != null && istatistik.TryGetValue(t.TestID, out var n) ? n : 0
        };

        private static IOrderedEnumerable<TB> Sirala(IEnumerable<TB> l) =>
            l.OrderBy(t => t.Platform ?? "", StringComparer.Create(TR, true))
             .ThenByDescending(t => t.KutuBasinaAdet ?? 0)
             .ThenBy(t => t.TestName, StringComparer.Create(TR, true));

        // ═════════════════════════════════════════════════════════════
        //  Sayfa
        // ═════════════════════════════════════════════════════════════

        public async Task<TgSayfaVm> SayfaAsync(string? ara, CancellationToken ct = default)
        {
            var vm = new TgSayfaVm { Ara = string.IsNullOrWhiteSpace(ara) ? null : ara.Trim() };
            var testler = await TestlerAsync(ct);
            var byId = testler.ToDictionary(t => t.TestID);

            var istatistik = await _db.MonthlyStatistics.AsNoTracking()
                .GroupBy(m => m.TestID).Select(g => new { g.Key, N = g.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.N, ct);

            // Mevcut gruplar: altında ürün olan testler + "İstatistik testi" kategorisindekiler
            var altlar = testler.Where(t => t.AnaTestID.HasValue && byId.ContainsKey(t.AnaTestID.Value))
                                .GroupBy(t => t.AnaTestID!.Value).ToDictionary(g => g.Key, g => g.ToList());
            var anaIdler = altlar.Keys.Concat(testler.Where(t => t.Kategori == AnaKategori).Select(t => t.TestID)).ToHashSet();

            var anaIst = await _db.MonthlyStatistics.AsNoTracking()
                .Where(m => anaIdler.Contains(m.TestID))
                .GroupBy(m => m.TestID)
                .Select(g => new { g.Key, H = g.Select(x => x.HospitalID).Distinct().Count(), Son = g.Max(x => x.Month) })
                .ToDictionaryAsync(x => x.Key, ct);

            foreach (var id in anaIdler)
            {
                var a = byId[id];
                anaIst.TryGetValue(id, out var ist);
                vm.Gruplar.Add(new TgGrupVm
                {
                    AnaTestID = id,
                    Ad = a.TestName,
                    SgkSutKodu = a.SgkSutKodu,
                    Urunler = altlar.TryGetValue(id, out var l) ? Sirala(l).Select(t => Urun(t, istatistik)).ToList() : new(),
                    HastaneSayisi = ist?.H ?? 0,
                    SonIstatistikAyi = ist?.Son,
                    IstatistikSatir = istatistik.TryGetValue(id, out var n) ? n : 0
                });
            }

            // Öneriler: gruplanmamış reaktifler ad çekirdeğine göre
            var serbest = testler.Where(t => !t.AnaTestID.HasValue && !anaIdler.Contains(t.TestID) && Reaktif(t)).ToList();
            var anaByCekirdek = vm.Gruplar
                .GroupBy(g => KatalogEslestirici.AdCekirdek(g.Ad))
                .Where(g => g.Key.Length >= 2)
                .ToDictionary(g => g.Key, g => g.First());

            var oneriliIdler = new HashSet<int>();
            foreach (var g in serbest.GroupBy(t => KatalogEslestirici.AdCekirdek(t.TestName)).Where(g => g.Key.Length >= 2))
            {
                anaByCekirdek.TryGetValue(g.Key, out var mevcut);
                if (mevcut == null && g.Count() < 2) continue;

                var ad = mevcut?.Ad ?? g.Select(t => GorunenAd(t.TestName)).Where(x => x.Length > 0)
                                        .OrderBy(x => x.Length).ThenBy(x => x).FirstOrDefault() ?? g.First().TestName;
                vm.Oneriler.Add(new TgOneriVm
                {
                    Ad = ad,
                    AnaTestID = mevcut?.AnaTestID,
                    MevcutGrupAdi = mevcut?.Ad,
                    Urunler = Sirala(g).Select(t => Urun(t, istatistik)).ToList()
                });
                foreach (var t in g) oneriliIdler.Add(t.TestID);
            }

            vm.Tekil = Sirala(serbest.Where(t => !oneriliIdler.Contains(t.TestID))).Select(t => Urun(t, istatistik)).ToList();

            // Olası eşleşmeler: adı bir grubun adını içeren gruplanmamış reaktifler
            var grupSozcukleri = vm.Gruplar
                .Select(g => (Grup: g, S: Sozcukler(g.Ad), C: KatalogEslestirici.AdCekirdek(g.Ad)))
                .Where(x => x.S.Count > 0)
                .ToList();
            var benzer = new Dictionary<int, TgOneriVm>();
            foreach (var t in serbest.Where(t => !oneriliIdler.Contains(t.TestID)))
            {
                var ts = Sozcukler(t.TestName);
                var tc = KatalogEslestirici.AdCekirdek(t.TestName);
                var aday = grupSozcukleri
                    .Where(x => x.S.IsSubsetOf(ts) || (x.C.Length >= 3 && tc.StartsWith(x.C, StringComparison.Ordinal)))
                    .OrderByDescending(x => x.C.Length)
                    .Select(x => x.Grup)
                    .FirstOrDefault();
                if (aday == null) continue;
                if (!benzer.TryGetValue(aday.AnaTestID, out var o))
                    benzer[aday.AnaTestID] = o = new TgOneriVm { Ad = aday.Ad, AnaTestID = aday.AnaTestID, MevcutGrupAdi = aday.Ad };
                o.Urunler.Add(Urun(t, istatistik));
            }
            vm.Benzerler = benzer.Values.ToList();

            if (vm.Ara != null)
            {
                var q = ReferansKodu.AdNormalize(vm.Ara);
                var qr = ReferansKodu.Normalize(vm.Ara);
                bool Uyar(TgUrunVm u) => ReferansKodu.AdNormalize(u.TestName).Contains(q)
                                         || (qr.Length > 0 && ReferansKodu.Normalize(u.Referans).Contains(qr));
                vm.Gruplar = vm.Gruplar.Where(g => ReferansKodu.AdNormalize(g.Ad).Contains(q) || g.Urunler.Any(Uyar)).ToList();
                vm.Oneriler = vm.Oneriler.Where(o => ReferansKodu.AdNormalize(o.Ad).Contains(q) || o.Urunler.Any(Uyar)).ToList();
                vm.Tekil = vm.Tekil.Where(Uyar).ToList();
                vm.Benzerler = vm.Benzerler.Where(o => ReferansKodu.AdNormalize(o.Ad).Contains(q) || o.Urunler.Any(Uyar)).ToList();
            }

            vm.Gruplar = vm.Gruplar.OrderBy(g => g.Ad, StringComparer.Create(TR, true)).ToList();
            vm.Oneriler = vm.Oneriler.OrderBy(o => o.Ad, StringComparer.Create(TR, true)).ToList();
            vm.Benzerler = vm.Benzerler.OrderBy(o => o.Ad, StringComparer.Create(TR, true)).ToList();

            // Grup satırında gösterilen güncel SUT puanı (bu yıl, yoksa en yakın önceki yıl)
            var yil = DateTime.Today.Year;
            var grupIdleri = vm.Gruplar.Select(g => g.AnaTestID).ToList();
            var puanlar = await _db.TestSutPoints.AsNoTracking()
                .Where(p => grupIdleri.Contains(p.TestID) && p.Year <= yil)
                .Select(p => new { p.TestID, p.Year, p.Point })
                .ToListAsync(ct);
            var puanMap = puanlar.GroupBy(p => p.TestID).ToDictionary(g => g.Key, g => g.OrderByDescending(p => p.Year).First().Point);
            foreach (var g in vm.Gruplar)
                if (puanMap.TryGetValue(g.AnaTestID, out var pt)) g.SutPuani = pt;
            return vm;
        }

        // ═════════════════════════════════════════════════════════════
        //  Önizleme
        // ═════════════════════════════════════════════════════════════

        public async Task<TgOnizlemeVm> OnizleAsync(TgIstekVm istek, CancellationToken ct = default)
            => await OnizleIcAsync(istek, await TestlerAsync(ct), ct);

        private async Task<TgOnizlemeVm> OnizleIcAsync(TgIstekVm istek, List<TB> testler, CancellationToken ct)
        {
            var vm = new TgOnizlemeVm { Istek = istek };
            var byId = testler.ToDictionary(t => t.TestID);

            TB? ana = null;
            if (istek.AnaTestID.HasValue)
            {
                if (!byId.TryGetValue(istek.AnaTestID.Value, out ana)) { vm.Hatalar.Add("Grup bulunamadı."); return vm; }
            }
            vm.YeniGrup = ana == null;
            vm.Ad = (istek.Ad ?? "").Trim();
            if (vm.Ad.Length == 0) vm.Ad = ana?.TestName ?? "";
            if (vm.Ad.Length == 0) vm.Hatalar.Add("Grup (istatistik testi) adı boş olamaz.");
            if (vm.Ad.Length > 100) vm.Hatalar.Add("Grup adı 100 karakteri geçemez.");

            var anaIdler = testler.Where(t => t.AnaTestID.HasValue).Select(t => t.AnaTestID!.Value)
                                  .Concat(testler.Where(t => t.Kategori == AnaKategori).Select(t => t.TestID)).ToHashSet();

            var idler = (istek.UrunIdler ?? new()).Distinct().ToList();
            if (idler.Count == 0) vm.Hatalar.Add("Gruba alınacak ürün seçin.");
            foreach (var id in idler)
            {
                if (!byId.TryGetValue(id, out var t)) { vm.Hatalar.Add($"#{id} numaralı ürün bulunamadı."); continue; }
                if (anaIdler.Contains(id) || id == istek.AnaTestID) { vm.Hatalar.Add($"{t.TestName} bir grubun kendisi; ürün olarak eklenemez."); continue; }
                if (t.AnaTestID.HasValue && t.AnaTestID != istek.AnaTestID)
                {
                    vm.Hatalar.Add($"{t.TestName} zaten \"{(byId.TryGetValue(t.AnaTestID.Value, out var b) ? b.TestName : "?")}\" grubunda.");
                    continue;
                }
                if (!Reaktif(t)) vm.Uyarilar.Add($"{t.TestName} reaktif görünmüyor (kalibratör, kontrol ya da sarf olabilir).");
                vm.Urunler.Add(Urun(t));
            }
            if (vm.YeniGrup && vm.Ad.Length > 0
                && testler.Any(t => anaIdler.Contains(t.TestID) && string.Equals(t.TestName.Trim(), vm.Ad, StringComparison.CurrentCultureIgnoreCase)))
                vm.Hatalar.Add($"\"{vm.Ad}\" adında bir grup zaten var; ürünleri o gruba ekleyin.");

            var kaynak = vm.Urunler.Select(u => u.TestID).ToList();
            var tumKaynak = kaynak.Concat(ana != null ? new[] { ana.TestID } : Array.Empty<int>()).ToList();

            var ist = await _db.MonthlyStatistics.AsNoTracking()
                .Where(m => tumKaynak.Contains(m.TestID))
                .Select(m => new { m.TestID, m.HospitalID, HastaneAdi = m.Hospital.HospitalName, m.Month, m.TestCount })
                .ToListAsync(ct);

            var urunIst = ist.Where(m => kaynak.Contains(m.TestID)).ToList();
            vm.TasinacakIstatistik = urunIst.Count;
            vm.HastaneSayisi = urunIst.Select(m => m.HospitalID).Distinct().Count();
            foreach (var u in vm.Urunler) u.IstatistikSatir = urunIst.Count(m => m.TestID == u.TestID);

            foreach (var g in ist.GroupBy(m => new { m.HospitalID, m.HastaneAdi, Ay = new DateTime(m.Month.Year, m.Month.Month, 1) })
                                 .Where(g => g.Count() > 1)
                                 .OrderBy(g => g.Key.HastaneAdi, StringComparer.Create(TR, true)).ThenBy(g => g.Key.Ay))
            {
                vm.Cakismalar.Add(new TgCakismaVm
                {
                    HastaneAdi = g.Key.HastaneAdi,
                    Ay = g.Key.Ay,
                    Parcalar = g.Select(m => $"{byId[m.TestID].TestName}: {m.TestCount.ToString("N0", TR)}").ToList(),
                    Toplam = g.Sum(m => m.TestCount)
                });
            }

            vm.TasinacakSablon = await _db.TestTemplates.CountAsync(t => kaynak.Contains(t.TestID), ct);
            vm.TasinacakHacim = await _db.HospitalTestMonthlyVolumes.CountAsync(v => kaynak.Contains(v.TestID), ct);
            vm.SgkSutKodlari = tumKaynak.Select(id => byId[id].SgkSutKodu).Where(s => !string.IsNullOrWhiteSpace(s))
                                        .Select(s => s!.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (vm.SgkSutKodlari.Count > 1)
                vm.Uyarilar.Add($"Ürünlerde farklı SUT kodları var ({string.Join(", ", vm.SgkSutKodlari)}); grupta ilki kullanılacak, sonra SUT Puanları ekranından değiştirilebilir.");
            if (vm.Cakismalar.Count > 0)
                vm.Uyarilar.Add($"{vm.Cakismalar.Count} hastane-ayda birden çok üründe istatistik var; gruba alınınca toplanacak.");
            return vm;
        }

        // ═════════════════════════════════════════════════════════════
        //  Gruba al (oluştur ya da mevcut gruba ekle)
        // ═════════════════════════════════════════════════════════════

        public async Task<TgSonucVm> GrubaAlAsync(TgIstekVm istek, CancellationToken ct = default)
        {
            var sonuc = new TgSonucVm();
            var on = await OnizleAsync(istek, ct);
            if (on.Hatalar.Count > 0) { sonuc.Hatalar.AddRange(on.Hatalar); return sonuc; }

            var kaynak = on.Urunler.Select(u => u.TestID).ToList();

            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            Test ana;
            if (istek.AnaTestID.HasValue)
            {
                ana = await _db.Tests.FirstAsync(t => t.TestID == istek.AnaTestID.Value, ct);
                ana.TestName = on.Ad;
            }
            else
            {
                ana = new Test
                {
                    TestName = on.Ad,
                    Kategori = AnaKategori,
                    GirisTipi = TestGirisTipi.Adet
                };
                _db.Tests.Add(ana);
                await _db.SaveChangesAsync(ct);
            }
            var anaId = ana.TestID;
            var tumKaynak = kaynak.Append(anaId).ToList();

            var urunler = await _db.Tests.Where(t => kaynak.Contains(t.TestID)).ToListAsync(ct);
            if (string.IsNullOrWhiteSpace(ana.SgkSutKodu))
                ana.SgkSutKodu = urunler.Select(u => u.SgkSutKodu).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s))?.Trim();
            foreach (var u in urunler)
            {
                u.AnaTestID = anaId;
                u.SgkSutKodu = null;   // ihale eşleşmesi ana test üzerinden
            }

            // 1) İstatistik: hastane-ay başına tek satır, sayılar toplanır
            var ist = await _db.MonthlyStatistics.Where(m => tumKaynak.Contains(m.TestID)).ToListAsync(ct);
            foreach (var g in ist.GroupBy(m => new { m.HospitalID, Y = m.Month.Year, A = m.Month.Month }))
            {
                var hedef = g.FirstOrDefault(m => m.TestID == anaId) ?? g.First();
                hedef.TestCount = g.Sum(m => m.TestCount);
                hedef.TestID = anaId;
                foreach (var fazla in g.Where(m => m != hedef)) _db.MonthlyStatistics.Remove(fazla);
            }

            // 2) Hastane test setleri: hastane başına tek satır
            var sablon = await _db.TestTemplates.Where(t => tumKaynak.Contains(t.TestID)).ToListAsync(ct);
            foreach (var g in sablon.GroupBy(t => t.HospitalID))
            {
                var hedef = g.FirstOrDefault(t => t.TestID == anaId) ?? g.OrderByDescending(t => t.IsActive).First();
                hedef.IsActive = g.Any(t => t.IsActive);
                hedef.TestID = anaId;
                foreach (var fazla in g.Where(t => t != hedef)) _db.TestTemplates.Remove(fazla);
            }

            // 3) Aylık hacim: hastane-yıl-ay başına tek satır
            var hacim = await _db.HospitalTestMonthlyVolumes.Where(v => tumKaynak.Contains(v.TestID)).ToListAsync(ct);
            foreach (var g in hacim.GroupBy(v => new { v.HospitalID, v.Year, v.Month }))
            {
                var hedef = g.FirstOrDefault(v => v.TestID == anaId) ?? g.First();
                hedef.Count = g.Sum(v => v.Count);
                hedef.TestID = anaId;
                foreach (var fazla in g.Where(v => v != hedef)) _db.HospitalTestMonthlyVolumes.Remove(fazla);
            }

            // 4) SUT puanı: ana testte olmayan yıllar üründen kopyalanır (ürünün puanı silinmez)
            var puanlar = await _db.TestSutPoints.AsNoTracking().Where(p => tumKaynak.Contains(p.TestID)).ToListAsync(ct);
            var anaYillar = puanlar.Where(p => p.TestID == anaId).Select(p => p.Year).ToHashSet();
            foreach (var p in puanlar.Where(p => p.TestID != anaId).GroupBy(p => p.Year))
            {
                if (anaYillar.Contains(p.Key)) continue;
                _db.TestSutPoints.Add(new TestSutPoint { TestID = anaId, Year = p.Key, Point = p.First().Point });
            }

            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            sonuc.AnaTestID = anaId;
            sonuc.UrunSayisi = urunler.Count;
            sonuc.TasinanIstatistik = on.TasinacakIstatistik;
            sonuc.Mesaj = $"{urunler.Count} ürün \"{ana.TestName}\" grubuna alındı"
                        + (on.TasinacakIstatistik > 0 ? $"; {on.TasinacakIstatistik} istatistik satırı taşındı" : "")
                        + (on.Cakismalar.Count > 0 ? $" ({on.Cakismalar.Count} hastane-ay toplandı)" : "") + ".";
            return sonuc;
        }

        // ═════════════════════════════════════════════════════════════
        //  Toplu
        // ═════════════════════════════════════════════════════════════

        public async Task<TgTopluOnizlemeVm> TopluOnizleAsync(List<TgIstekVm> istekler, CancellationToken ct = default)
        {
            var vm = new TgTopluOnizlemeVm();
            var testler = await TestlerAsync(ct);
            var secilen = new Dictionary<int, string>();                       // ürün → ilk seçildiği grup
            var yeniAdlar = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
            var mevcutGruplar = new HashSet<int>();

            foreach (var istek in istekler ?? new())
            {
                var on = await OnizleIcAsync(istek, testler, ct);
                foreach (var u in on.Urunler)
                    if (secilen.TryGetValue(u.TestID, out var g))
                        on.Hatalar.Add($"{u.TestName} \"{g}\" grubunda da seçili.");
                if (on.YeniGrup && on.Ad.Length > 0 && !yeniAdlar.Add(on.Ad.Trim()))
                    on.Hatalar.Add($"\"{on.Ad}\" adı listede iki kez var; ürünleri tek öneride toplayın.");
                if (!on.YeniGrup && istek.AnaTestID.HasValue && !mevcutGruplar.Add(istek.AnaTestID.Value))
                    on.Hatalar.Add($"\"{on.Ad}\" grubu listede iki kez var.");

                if (on.Hatalar.Count == 0)
                    foreach (var u in on.Urunler) secilen[u.TestID] = on.Ad;
                vm.Gruplar.Add(on);
            }
            return vm;
        }

        public async Task<TgTopluSonucVm> TopluGrubaAlAsync(List<TgIstekVm> istekler, CancellationToken ct = default)
        {
            var vm = new TgTopluSonucVm();
            foreach (var istek in istekler ?? new())
            {
                try
                {
                    vm.Sonuclar.Add(await GrubaAlAsync(istek, ct));
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _db.ChangeTracker.Clear();   // yarım kalan grubun izlenen kayıtları sonrakileri bozmasın
                    var s = new TgSonucVm();
                    s.Hatalar.Add($"{(string.IsNullOrWhiteSpace(istek.Ad) ? "Grup" : istek.Ad)}: kaydedilemedi ({ex.GetBaseException().Message}).");
                    vm.Sonuclar.Add(s);
                }
            }
            return vm;
        }

        public async Task<TgSonucVm> GruptanCikarAsync(int urunId, CancellationToken ct = default)
        {
            var s = new TgSonucVm();
            var u = await _db.Tests.FirstOrDefaultAsync(t => t.TestID == urunId, ct);
            if (u == null || !u.AnaTestID.HasValue) { s.Hatalar.Add("Ürün bir grupta değil."); return s; }
            s.AnaTestID = u.AnaTestID;
            u.AnaTestID = null;
            await _db.SaveChangesAsync(ct);
            s.Mesaj = $"{u.TestName} gruptan çıkarıldı. Daha önce taşınan istatistik grupta kalır; bu ürünün sayım ve siparişi artık kendi başına hesaplanır.";
            return s;
        }

        // ═════════════════════════════════════════════════════════════
        //  Sürükle-bırak: ürünü başka gruba taşı (veri değişmez)
        // ═════════════════════════════════════════════════════════════

        public async Task<TgSonucVm> TasiAsync(int urunId, int? hedefAnaTestId, CancellationToken ct = default)
        {
            var s = new TgSonucVm();
            if (hedefAnaTestId is <= 0) hedefAnaTestId = null;

            var u = await _db.Tests.FirstOrDefaultAsync(t => t.TestID == urunId, ct);
            if (u == null) { s.Hatalar.Add("Ürün bulunamadı."); return s; }
            if (u.Kategori == AnaKategori || await _db.Tests.AnyAsync(t => t.AnaTestID == urunId, ct))
            {
                s.Hatalar.Add($"{u.TestName} bir grup; grup başka bir gruba taşınamaz.");
                return s;
            }

            var eskiId = u.AnaTestID;
            s.AnaTestID = hedefAnaTestId ?? eskiId;
            if (eskiId == hedefAnaTestId) { s.Mesaj = $"{u.TestName} zaten bu grupta."; return s; }

            Test? hedef = null;
            if (hedefAnaTestId.HasValue)
            {
                hedef = await _db.Tests.FirstOrDefaultAsync(t => t.TestID == hedefAnaTestId.Value, ct);
                if (hedef == null || hedef.AnaTestID.HasValue || hedef.TestID == urunId)
                {
                    s.Hatalar.Add("Hedef grup bulunamadı.");
                    return s;
                }
                if (hedef.Kategori != AnaKategori && !await _db.Tests.AnyAsync(t => t.AnaTestID == hedef.TestID, ct))
                {
                    s.Hatalar.Add($"{hedef.TestName} bir test grubu değil.");
                    return s;
                }
            }
            var eskiAd = eskiId.HasValue
                ? await _db.Tests.Where(t => t.TestID == eskiId.Value).Select(t => t.TestName).FirstOrDefaultAsync(ct)
                : null;

            u.AnaTestID = hedefAnaTestId;
            await _db.SaveChangesAsync(ct);

            s.UrunSayisi = 1;
            s.Mesaj = hedef == null
                ? $"{u.TestName}, \"{eskiAd}\" grubundan çıkarıldı; artık kendi başına hesaplanır."
                : eskiAd != null
                    ? $"{u.TestName}, \"{eskiAd}\" grubundan \"{hedef.TestName}\" grubuna taşındı. Kayıtlar değişmedi."
                    : $"{u.TestName}, \"{hedef.TestName}\" grubuna eklendi. Kayıtlar değişmedi.";
            return s;
        }

        // ═════════════════════════════════════════════════════════════
        //  Grubu sil
        // ═════════════════════════════════════════════════════════════

        public async Task<TgSonucVm> GrupSilAsync(int anaTestId, int? hedefUrunId, CancellationToken ct = default)
        {
            var s = new TgSonucVm();
            var ana = await _db.Tests.FirstOrDefaultAsync(t => t.TestID == anaTestId, ct);
            if (ana == null) { s.Hatalar.Add("Grup bulunamadı."); return s; }
            if (ana.AnaTestID.HasValue) { s.Hatalar.Add($"{ana.TestName} bir grubun ürünü; grup değil."); return s; }

            var urunler = await _db.Tests.Where(t => t.AnaTestID == anaTestId).ToListAsync(ct);
            if (urunler.Count == 0 && ana.Kategori != AnaKategori)
            {
                s.Hatalar.Add($"{ana.TestName} bir test grubu değil; normal testler Test Listesi'nden yönetilir.");
                return s;
            }
            if (hedefUrunId is <= 0) hedefUrunId = null;
            var hedef = hedefUrunId.HasValue ? urunler.FirstOrDefault(u => u.TestID == hedefUrunId.Value) : null;
            if (hedefUrunId.HasValue && hedef == null) { s.Hatalar.Add("Verilerin taşınacağı ürün bu grupta değil."); return s; }

            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            foreach (var u in urunler) u.AnaTestID = null;
            var hId = hedef?.TestID ?? -1;   // hedef yoksa hiçbir satırla eşleşmez

            var ist = await _db.MonthlyStatistics.Where(m => m.TestID == anaTestId || m.TestID == hId).ToListAsync(ct);
            var gon = await _db.MonthlyShipments.Where(m => m.TestID == anaTestId || m.TestID == hId).ToListAsync(ct);
            var sablon = await _db.TestTemplates.Where(t => t.TestID == anaTestId || t.TestID == hId).ToListAsync(ct);
            var hacim = await _db.HospitalTestMonthlyVolumes.Where(v => v.TestID == anaTestId || v.TestID == hId).ToListAsync(ct);
            var puan = await _db.TestSutPoints.Where(p => p.TestID == anaTestId || p.TestID == hId).ToListAsync(ct);
            var sayim = await _db.FizikiSayimSnapshotlari.Where(x => x.MappedTestID == anaTestId).ToListAsync(ct);
            var siparis = await _db.SiparisTalepKalemleri.Where(x => x.TestID == anaTestId).ToListAsync(ct);
            var istSatir = ist.Count(m => m.TestID == anaTestId);

            if (hedef != null)
            {
                var h = hedef.TestID;
                // İstatistik ve gönderim: hastane-ay başına tek satır, sayılar toplanır
                foreach (var g in ist.GroupBy(m => new { m.HospitalID, Y = m.Month.Year, A = m.Month.Month }))
                {
                    var tut = g.FirstOrDefault(m => m.TestID == h) ?? g.First();
                    tut.TestCount = g.Sum(m => m.TestCount);
                    tut.TestID = h;
                    foreach (var fazla in g.Where(m => m != tut)) _db.MonthlyStatistics.Remove(fazla);
                }
                foreach (var g in gon.GroupBy(m => new { m.HospitalID, Y = m.Month.Year, A = m.Month.Month }))
                {
                    var tut = g.FirstOrDefault(m => m.TestID == h) ?? g.First();
                    tut.SentCount = g.Sum(m => m.SentCount);
                    tut.TestID = h;
                    foreach (var fazla in g.Where(m => m != tut)) _db.MonthlyShipments.Remove(fazla);
                }
                foreach (var g in sablon.GroupBy(t => t.HospitalID))
                {
                    var tut = g.FirstOrDefault(t => t.TestID == h) ?? g.First();
                    tut.IsActive = g.Any(t => t.IsActive);
                    tut.TestID = h;
                    foreach (var fazla in g.Where(t => t != tut)) _db.TestTemplates.Remove(fazla);
                }
                foreach (var g in hacim.GroupBy(v => new { v.HospitalID, v.Year, v.Month }))
                {
                    var tut = g.FirstOrDefault(v => v.TestID == h) ?? g.First();
                    tut.Count = g.Sum(v => v.Count);
                    tut.TestID = h;
                    foreach (var fazla in g.Where(v => v != tut)) _db.HospitalTestMonthlyVolumes.Remove(fazla);
                }
                // SUT puanı: ürünün kendi puanı varsa o yıl korunur
                var urunYillar = puan.Where(p => p.TestID == h).Select(p => p.Year).ToHashSet();
                foreach (var p in puan.Where(p => p.TestID == anaTestId))
                {
                    if (urunYillar.Contains(p.Year)) _db.TestSutPoints.Remove(p);
                    else p.TestID = h;
                }
                if (string.IsNullOrWhiteSpace(hedef.SgkSutKodu)) hedef.SgkSutKodu = ana.SgkSutKodu;
                foreach (var x in sayim) x.MappedTestID = h;
                foreach (var x in siparis) x.TestID = h;
            }
            else
            {
                _db.MonthlyStatistics.RemoveRange(ist);
                _db.MonthlyShipments.RemoveRange(gon);
                _db.TestTemplates.RemoveRange(sablon);
                _db.HospitalTestMonthlyVolumes.RemoveRange(hacim);
                _db.TestSutPoints.RemoveRange(puan);
                foreach (var x in sayim) x.MappedTestID = null;
                foreach (var x in siparis) x.TestID = null;
            }

            await _db.SaveChangesAsync(ct);
            _db.Tests.Remove(ana);
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            s.UrunSayisi = urunler.Count;
            s.TasinanIstatistik = hedef != null ? istSatir : 0;
            s.Mesaj = $"\"{ana.TestName}\" grubu silindi"
                    + (urunler.Count > 0 ? $"; {urunler.Count} ürün serbest kaldı" : "")
                    + (istSatir == 0 ? "." : hedef != null
                        ? $"; {istSatir} istatistik satırı {hedef.TestName} ürününe taşındı."
                        : $"; {istSatir} istatistik satırı silindi.");
            return s;
        }

        public async Task<TgSonucVm> AdDegistirAsync(int anaTestId, string? ad, CancellationToken ct = default)
        {
            var s = new TgSonucVm { AnaTestID = anaTestId };
            ad = (ad ?? "").Trim();
            if (ad.Length == 0 || ad.Length > 100) { s.Hatalar.Add("Ad 1–100 karakter olmalı."); return s; }
            var t = await _db.Tests.FirstOrDefaultAsync(x => x.TestID == anaTestId, ct);
            if (t == null) { s.Hatalar.Add("Grup bulunamadı."); return s; }
            t.TestName = ad;
            await _db.SaveChangesAsync(ct);
            s.Mesaj = "Grup adı güncellendi.";
            return s;
        }
    }
}
