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
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using static CRMOzem.Business.Helpers.FaturaKontrolMotoru;

namespace CRMOzem.Business.Services
{
    public class FaturaKontrolService : IFaturaKontrolService
    {
        private static readonly CultureInfo TR = CultureInfo.GetCultureInfo("tr-TR");
        /// <summary>Öneri çıkarılırken geriye bakılan ay sayısı.</summary>
        private const int OneriAy = 12;

        private readonly ApplicationDbContext _db;
        public FaturaKontrolService(ApplicationDbContext db) => _db = db;

        private static string? Bosalt(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        private static string Kisalt(string s, int n) => s.Length <= n ? s : s[..n];
        private static string AyAdi(DateTime d) => d.ToString("MMMM yyyy", TR);

        // ═══════════════════════════════════════════════════════════
        //  Ortak
        // ═══════════════════════════════════════════════════════════

        private async Task<List<CtSecenek>> TedarikcilerAsync(CancellationToken ct)
        {
            var l = await _db.Tedarikciler.AsNoTracking().Where(t => t.Aktif)
                .OrderBy(t => t.Grup == TedarikciGrup.Abbott ? 0 : 1).ThenBy(t => t.Sira).ThenBy(t => t.Ad)
                .Select(t => new { t.TedarikciID, t.Ad }).ToListAsync(ct);
            return l.Select(t => new CtSecenek(t.TedarikciID, t.Ad)).ToList();
        }

        private static int TedarikciSec(int? istenen, List<CtSecenek> l) =>
            istenen.HasValue && l.Any(t => t.Id == istenen) ? istenen.Value : l.FirstOrDefault()?.Id ?? 0;

        private Task<bool> KapaliAsync(int tedarikciId, DateTime ay, CancellationToken ct) =>
            _db.FaturaKontrolDonemleri.AnyAsync(d => d.TedarikciID == tedarikciId && d.Donem == ay, ct);

        private async Task<Tanimlar> TanimlarAsync(int tedarikciId, CancellationToken ct)
        {
            var t = new Tanimlar();
            var bugun = DateTime.Today;

            var sozlesmeler = await _db.Sozlesmeler.AsNoTracking()
                .Where(s => s.TakipDosyasi!.TedarikciID == tedarikciId)
                .Select(s => new
                {
                    s.SozlesmeID, s.SapSozlesmeNo, s.ParaBirimi, s.BaslangicTarihi, s.BitisTarihi, s.FaturaMusteriNo, s.VadeGun,
                    s.FaturadanOlustu, s.DogrulamaTarihi,
                    s.TakipDosyasiID, DosyaAdi = s.TakipDosyasi!.Ad, DDurum = s.TakipDosyasi.Durum, DBit = s.TakipDosyasi.BitisTarihi
                }).ToListAsync(ct);
            var sozD = sozlesmeler.ToDictionary(s => s.SozlesmeID);
            foreach (var s in sozlesmeler)
                t.Sozlesmeler[ReferansKodu.Normalize(s.SapSozlesmeNo)] = new SozlesmeBilgi
                {
                    SozlesmeID = s.SozlesmeID, SapNo = s.SapSozlesmeNo, VadeGun = s.VadeGun,
                    FaturaMusteriNo = s.FaturaMusteriNo, FaturaMusteriAnahtar = FaturaPlani.MusteriNoAnahtar(s.FaturaMusteriNo),
                    Dogrulanmadi = s.FaturadanOlustu && s.DogrulamaTarihi == null, DosyaAdi = s.DosyaAdi, DosyaID = s.TakipDosyasiID
                };

            var tekKurum = (await _db.TakipDosyasiKurumlari.AsNoTracking()
                    .Where(k => k.TakipDosyasi!.TedarikciID == tedarikciId)
                    .Select(k => new { k.TakipDosyasiID, k.HospitalID, k.Hospital!.HospitalName }).ToListAsync(ct))
                .GroupBy(k => k.TakipDosyasiID).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.First());

            var kalemler = await _db.SozlesmeKalemleri.AsNoTracking()
                .Where(k => k.Sozlesme!.TakipDosyasi!.TedarikciID == tedarikciId)
                .Select(k => new
                {
                    k.SozlesmeKalemID, k.SozlesmeID, k.BedelTuru, k.MalzemeKodu, k.MalzemeAnahtar, k.Tanim, k.HospitalID,
                    HastaneAdi = k.Hospital != null ? k.Hospital.HospitalName : null,
                    k.CihazID, SeriNo = k.Cihaz != null ? k.Cihaz.SeriNo : null, k.Miktar, k.BirimTutar, k.Siklik, k.BaslangicTarihi, k.BitisTarihi
                }).ToListAsync(ct);
            foreach (var k in kalemler)
            {
                var s = sozD[k.SozlesmeID];
                int? hid = k.HospitalID; var had = k.HastaneAdi;
                if (!hid.HasValue && tekKurum.TryGetValue(s.TakipDosyasiID, out var tk)) { hid = tk.HospitalID; had = tk.HospitalName; }
                t.Kalemler.Add(new Kalem
                {
                    KalemID = k.SozlesmeKalemID, SozlesmeID = k.SozlesmeID, DosyaID = s.TakipDosyasiID, DosyaAdi = s.DosyaAdi,
                    SapNo = s.SapSozlesmeNo, SapAnahtar = ReferansKodu.Normalize(s.SapSozlesmeNo),
                    DosyaTaslak = s.DDurum == TakipDosyasiDurum.Taslak,
                    MalzemeKodu = k.MalzemeKodu, MalzemeAnahtar = k.MalzemeAnahtar ?? "", Tanim = k.Tanim, Bedel = k.BedelTuru,
                    CihazID = k.CihazID, SeriNo = k.SeriNo, HospitalID = hid, HastaneAdi = had,
                    Miktar = k.Miktar, BirimTutar = k.BirimTutar, ParaBirimi = s.ParaBirimi, Siklik = k.Siklik,
                    Bas = k.BaslangicTarihi ?? s.BaslangicTarihi,
                    Bit = FaturaPlani.GecerliBitis(k.BitisTarihi, s.BitisTarihi, s.DBit, s.DDurum == TakipDosyasiDurum.Kapandi, bugun)
                });
            }

            var cihazlar = await _db.Cihazlar.AsNoTracking().Where(c => c.TedarikciID == tedarikciId)
                .Select(c => new { c.CihazID, c.SeriNo, c.SeriAnahtar }).ToListAsync(ct);
            var yerler = (await _db.CihazYerlesimleri.AsNoTracking().Where(y => y.Cihaz!.TedarikciID == tedarikciId)
                .Select(y => new { y.CihazID, y.BaslangicTarihi, y.BitisTarihi, y.HospitalID, y.Hospital!.HospitalName, y.Mulkiyet }).ToListAsync(ct))
                .ToLookup(y => y.CihazID);
            foreach (var c in cihazlar)
                t.Cihazlar[c.SeriAnahtar] = new CihazBilgi
                {
                    CihazID = c.CihazID, SeriNo = c.SeriNo,
                    Yerler = yerler[c.CihazID].Select(y => (y.BaslangicTarihi, y.BitisTarihi, y.HospitalID, y.HospitalName, y.Mulkiyet)).ToList()
                };

            foreach (var m in await _db.TedarikciMusteriNolari.AsNoTracking().Where(m => m.TedarikciID == tedarikciId)
                         .Select(m => new { m.Anahtar, m.HospitalID, Ad = m.Hospital != null ? m.Hospital.HospitalName : null }).ToListAsync(ct))
                t.Musteriler[m.Anahtar] = (m.HospitalID, m.Ad);
            foreach (var m in await _db.TedarikciMalzemeleri.AsNoTracking().Where(m => m.TedarikciID == tedarikciId).ToListAsync(ct))
                t.Malzemeler[m.Anahtar] = m;
            return t;
        }

        private Task<List<GelenFatura>> AyFaturalariAsync(int tedarikciId, DateTime ay, CancellationToken ct) =>
            _db.GelenFaturalar.AsNoTracking().Include(f => f.Satirlar)
               .Where(f => f.TedarikciID == tedarikciId && f.Donem == ay).ToListAsync(ct);

        // ═══════════════════════════════════════════════════════════
        //  Aylık kontrol
        // ═══════════════════════════════════════════════════════════

        public async Task<AyKontrolVm> AyKontrolAsync(DateTime? ay, int? tedarikciId, CancellationToken ct = default)
        {
            var ted = await TedarikcilerAsync(ct);
            var tid = TedarikciSec(tedarikciId, ted);
            var secilen = ay.HasValue
                ? FaturaPlani.AyBasi(ay.Value)
                : await _db.GelenFaturalar.Where(f => f.TedarikciID == tid && !f.KapsamDisi).MaxAsync(f => (DateTime?)f.Donem, ct)
                  ?? FaturaPlani.AyBasi(DateTime.Today);

            var kapanis = await _db.FaturaKontrolDonemleri.AsNoTracking().FirstOrDefaultAsync(d => d.TedarikciID == tid && d.Donem == secilen, ct);
            AyKontrolVm vm;
            if (kapanis != null)
            {
                vm = JsonSerializer.Deserialize<AyKontrolVm>(kapanis.OzetJson) ?? new AyKontrolVm();
                vm.Kapali = true;
                vm.KapanisBilgi = $"{kapanis.KapanisTarihi.ToString("dd.MM.yyyy HH:mm", TR)} · {kapanis.KapatanAd}";
            }
            else vm = await HesaplaAsync(tid, secilen, ct);

            vm.Ay = secilen;
            vm.TedarikciID = tid;
            vm.TedarikciAdi = ted.FirstOrDefault(t => t.Id == tid)?.Ad ?? "";
            vm.Tedarikciler = ted;
            vm.OneriSayisi = vm.Tanimsizlar.Select(f => f.SapSozlesmeNo).Distinct().Count();
            return vm;
        }

        private async Task<AyKontrolVm> HesaplaAsync(int tid, DateTime ay, CancellationToken ct)
        {
            var tum = await AyFaturalariAsync(tid, ay, ct);
            var t = await TanimlarAsync(tid, ct);
            var s = Calistir(ay, tum.Where(f => !f.KapsamDisi).ToList(), t);

            var vm = new AyKontrolVm
            {
                Ay = ay,
                AySuruyor = DateTime.Today < ay.AddMonths(1),
                Faturalar = s.Faturalar.Select(FaturaVm).OrderBy(f => f.HastaneAdi ?? f.MusteriAd, StringComparer.Create(TR, true)).ThenBy(f => f.FaturaNo).ToList(),
                KapsamDisi = tum.Where(f => f.KapsamDisi).OrderBy(f => f.FaturaNo).Select(f => new FkFaturaVm
                {
                    GelenFaturaID = f.GelenFaturaID, FaturaNo = f.FaturaNo, Tarih = f.FaturaTarihi, MusteriNo = f.MusteriNo, MusteriAd = f.MusteriAd,
                    HastaneAdi = t.Musteriler.TryGetValue(f.MusteriAnahtar, out var m) ? m.HastaneAdi : null,
                    SapSozlesmeNo = f.SapSozlesmeNo, KdvHaric = f.KdvHaric, ParaBirimi = f.ParaBirimi,
                    Doviz = DovizeCevir(f.KdvHaric, f, "USD"),
                    Farklar = new() { string.Join(", ", f.Satirlar.OrderBy(l => l.SatirNo).Take(3).Select(l => l.Tanim ?? l.MalzemeKodu)) + (f.Satirlar.Count > 3 ? "…" : "") }
                }).ToList()
            };
            vm.Dogrulanmamis = s.Faturalar.Where(f => f.Sozlesme is { Dogrulanmadi: true }).Select(f => f.Sozlesme!)
                .DistinctBy(z => z.SozlesmeID)
                .Select(z => new FkDogrulanmamisVm { SozlesmeID = z.SozlesmeID, SapSozlesmeNo = z.SapNo, DosyaAdi = z.DosyaAdi, TakipDosyasiID = z.DosyaID })
                .OrderBy(z => z.DosyaAdi).ThenBy(z => z.SapSozlesmeNo).ToList();

            // Bu ay hiç fatura yüklenmemişse "gelmedi" anlamsız: henüz bakılmamış demektir
            if (tum.Count > 0)
            {
                var kararlar = await _db.BeklenenKalemKararlari.AsNoTracking().Where(k => k.Donem == ay).ToDictionaryAsync(k => k.SozlesmeKalemID, ct);
                foreach (var g in s.Gelmeyenler
                             .GroupBy(x => (x.Kalem.SozlesmeID, Karar: kararlar.TryGetValue(x.Kalem.KalemID, out var k) ? (GelmeyenKarar?)k.Karar : null)))
                {
                    var ilk = g.First().Kalem;
                    kararlar.TryGetValue(ilk.KalemID, out var kr);
                    var hastaneler = g.Select(x => x.Kalem.HastaneAdi).Where(h => h != null).Distinct().ToList();
                    vm.Gelmeyenler.Add(new FkGelmeyenGrupVm
                    {
                        SozlesmeID = ilk.SozlesmeID, SapSozlesmeNo = ilk.SapNo, TakipDosyasiID = ilk.DosyaID, DosyaAdi = ilk.DosyaAdi, ParaBirimi = ilk.ParaBirimi,
                        HastaneAdi = hastaneler.Count == 1 ? hastaneler[0] : hastaneler.Count > 1 ? $"{hastaneler.Count} hastane" : null,
                        Tutar = g.Sum(x => x.Tutar),
                        Karar = kr?.Karar, KararNotu = kr?.Notu, KararVerenAd = kr?.KararVerenAd, KararTarihi = kr?.KararTarihi,
                        Kalemler = g.Select(x => new FkGelmeyenKalemVm
                        {
                            SozlesmeKalemID = x.Kalem.KalemID, MalzemeKodu = x.Kalem.MalzemeKodu, Tanim = x.Kalem.Tanim, SeriNo = x.Kalem.SeriNo,
                            HastaneAdi = x.Kalem.HastaneAdi, Tutar = x.Tutar
                        }).ToList()
                    });
                }
                vm.Gelmeyenler = vm.Gelmeyenler.OrderBy(g => g.Karar.HasValue ? 1 : 0).ThenBy(g => g.HastaneAdi, StringComparer.Create(TR, true)).ThenBy(g => g.SapSozlesmeNo).ToList();
            }
            return vm;
        }

        private static FkFaturaVm FaturaVm(FaturaSonucu s)
        {
            var f = s.Fatura;
            var pb = s.Satirlar.Select(l => l.DovizPb).FirstOrDefault() ?? "USD";
            return new FkFaturaVm
            {
                GelenFaturaID = f.GelenFaturaID, FaturaNo = f.FaturaNo, Tarih = f.FaturaTarihi,
                HastaneAdi = s.HastaneAdi, MusteriNo = f.MusteriNo, MusteriAd = f.MusteriAd,
                SapSozlesmeNo = f.SapSozlesmeNo, SozlesmeID = s.Sozlesme?.SozlesmeID, TakipDosyasiID = s.Sozlesme?.DosyaID, DosyaAdi = s.Sozlesme?.DosyaAdi,
                Dogrulanmadi = s.Sozlesme?.Dogrulanmadi ?? false,
                KdvHaric = f.KdvHaric, ParaBirimi = f.ParaBirimi, DovizPb = pb,
                Doviz = s.Satirlar.All(l => l.Doviz.HasValue && l.DovizPb == pb) ? s.Satirlar.Sum(l => l.Doviz!.Value) : null,
                Kur = pb == "EUR" ? f.EurKuru : f.UsdKuru, VadeGun = f.VadeGun,
                Sonuc = s.Sonuc, Karar = f.Karar, KararNotu = f.KararNotu, KararVerenAd = f.KararVerenAd, KararTarihi = f.KararTarihi,
                KararDustu = f.Karar != FaturaKarar.Yok && f.KararIzi != s.Iz,
                Farklar = s.TumFarklar.ToList(),
                Satirlar = s.Satirlar.Select(l => new FkSatirVm
                {
                    No = l.Satir.SatirNo, MalzemeKodu = l.Satir.MalzemeKodu, Tanim = l.Satir.Tanim, SeriNo = l.Satir.SeriNo,
                    CihazID = l.Kalem?.CihazID, HastaneAdi = l.HastaneAdi, Mulkiyet = l.Mulkiyet.HasValue ? CihazTakipAdlar.KisaAd(l.Mulkiyet.Value) : null,
                    Miktar = l.Satir.Miktar, Tutar = l.Satir.Tutar, Doviz = l.Doviz, DovizPb = l.DovizPb,
                    Beklenen = l.Kalem == null ? null : Math.Round(l.Kalem.BirimTutar * l.Satir.Miktar, 2),
                    KdvOrani = l.Satir.KdvOrani, Farkli = l.Farklar.Count > 0
                }).ToList()
            };
        }

        // ═══════════════════════════════════════════════════════════
        //  Yükleme
        // ═══════════════════════════════════════════════════════════

        public async Task<FkYuklemeVm> YuklemeFormAsync(int? tedarikciId, CancellationToken ct = default)
        {
            var ted = await TedarikcilerAsync(ct);
            return new FkYuklemeVm { Tedarikciler = ted, TedarikciID = TedarikciSec(tedarikciId, ted) };
        }

        public async Task<FkYuklemeVm> YukleAsync(int tedarikciId, IReadOnlyList<(string Ad, Stream Icerik)> dosyalar, string? kullanici, CancellationToken ct = default)
        {
            var vm = await YuklemeFormAsync(tedarikciId, ct);
            if (vm.TedarikciID != tedarikciId || tedarikciId <= 0) { vm.Hatalar.Add("Tedarikçi seçin."); return vm; }

            var okunan = new List<UblFaturaOkuyucu.Fatura>();
            foreach (var (ad, icerik) in dosyalar) UblFaturaOkuyucu.Oku(ad, icerik, okunan, vm.Hatalar);
            vm.Okunan = okunan.Count;
            vm.Yuklendi = true;
            if (okunan.Count == 0)
            {
                if (vm.Hatalar.Count == 0) vm.Hatalar.Add("Dosyalarda e-fatura XML'i bulunamadı.");
                return vm;
            }

            var varOlan = (await _db.GelenFaturalar.Where(f => f.TedarikciID == tedarikciId).Select(f => f.FaturaNo).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var bilinenVkn = (await _db.GelenFaturalar.Where(f => f.TedarikciID == tedarikciId && f.SaticiVkn != null).Select(f => f.SaticiVkn!).Distinct().ToListAsync(ct)).ToHashSet();
            var kapaliAylar = (await _db.FaturaKontrolDonemleri.Where(d => d.TedarikciID == tedarikciId).Select(d => d.Donem).ToListAsync(ct)).ToHashSet();
            var sozlesmeler = (await _db.Sozlesmeler.Where(s => s.TakipDosyasi!.TedarikciID == tedarikciId).Select(s => s.SapSozlesmeNo).ToListAsync(ct)).Select(ReferansKodu.Normalize).ToHashSet();
            var malzemeler = (await _db.TedarikciMalzemeleri.Where(m => m.TedarikciID == tedarikciId).Select(m => m.Anahtar).ToListAsync(ct)).ToHashSet();
            var tedAdi = ReferansKodu.AdNormalize(vm.Tedarikciler.First(t => t.Id == tedarikciId).Ad.Split(' ')[0]);

            var eklenen = new List<GelenFatura>();
            var baskaSaticilar = new HashSet<string>();
            foreach (var o in okunan)
            {
                // Zip'te başka firmaların faturası da olabilir
                var bizim = (o.SaticiVkn != null && bilinenVkn.Contains(o.SaticiVkn))
                            || (tedAdi.Length > 0 && ReferansKodu.AdNormalize(o.SaticiAd).Contains(tedAdi, StringComparison.Ordinal));
                if (!bizim) { vm.BaskaSatici++; if (o.SaticiAd != null) baskaSaticilar.Add(o.SaticiAd); continue; }
                if (!varOlan.Add(o.FaturaNo)) { vm.ZatenVar++; continue; }
                var ay = FaturaPlani.AyBasi(o.Tarih);
                if (kapaliAylar.Contains(ay)) { vm.Hatalar.Add($"{o.FaturaNo}: {AyAdi(ay)} kapatılmış, fatura eklenmedi. Eklemek için önce ayı yeniden açın."); continue; }

                var f = new GelenFatura
                {
                    TedarikciID = tedarikciId, FaturaNo = o.FaturaNo, Ettn = o.Ettn, Tip = o.Tip, SaticiVkn = o.SaticiVkn,
                    FaturaTarihi = o.Tarih, Donem = ay, SapFaturaNo = o.SapFaturaNo, SapSozlesmeNo = o.SapSozlesmeNo,
                    SapAnahtar = ReferansKodu.Normalize(o.SapSozlesmeNo), MusteriNo = o.MusteriNo, MusteriAnahtar = FaturaPlani.MusteriNoAnahtar(o.MusteriNo), MusteriAd = o.MusteriAd,
                    SiparisRef = o.SiparisRef, SiparisTarihi = o.SiparisTarihi, VadeTarihi = o.VadeTarihi, VadeGun = o.VadeGun,
                    ParaBirimi = o.ParaBirimi, UsdKuru = o.UsdKuru, EurKuru = o.EurKuru, KdvHaric = o.KdvHaric, Odenecek = o.Odenecek,
                    DosyaAdi = Kisalt(o.DosyaAdi, 260), YukleyenAd = kullanici,
                    Satirlar = o.Satirlar.Select(l => new GelenFaturaSatir
                    {
                        SatirNo = l.No, MalzemeKodu = l.MalzemeKodu, MalzemeAnahtar = ReferansKodu.Normalize(l.MalzemeKodu), Tanim = l.Tanim,
                        ModelMetni = l.ModelMetni, SeriNo = l.SeriNo, SeriAnahtar = FaturaPlani.SeriAnahtar(l.SeriNo), Miktar = l.Miktar, Tutar = l.Tutar, KdvOrani = l.KdvOrani
                    }).ToList()
                };
                // Yazılım kaleminde "Instrument" sonrası cihaz serisi değil paket kodudur (STARTER PAC1)
                foreach (var l in f.Satirlar.Where(l => UblFaturaOkuyucu.BedelTahmin(l.Tanim) == BedelTuru.Yazilim && l.ModelMetni != null
                                                        && l.ModelMetni.Contains("STARTER", StringComparison.OrdinalIgnoreCase)))
                { l.SeriNo = null; l.SeriAnahtar = ""; }

                f.KapsamDisi = !sozlesmeler.Contains(f.SapAnahtar)
                    && f.Satirlar.All(l => l.SeriAnahtar.Length == 0 && l.ModelMetni == null && !malzemeler.Contains(l.MalzemeAnahtar)
                                           && UblFaturaOkuyucu.BedelTahmin(l.Tanim) == BedelTuru.Diger);
                if (f.KapsamDisi) vm.KapsamDisi++;
                eklenen.Add(f);
            }
            if (vm.BaskaSatici > 0)
                vm.Hatalar.Add($"{vm.BaskaSatici} fatura başka satıcıya ait olduğu için alınmadı: {string.Join(", ", baskaSaticilar.Take(5))}{(baskaSaticilar.Count > 5 ? "…" : "")}");

            _db.GelenFaturalar.AddRange(eklenen);
            await _db.SaveChangesAsync(ct);
            vm.Eklenen = eklenen.Count;
            vm.Aylar = eklenen.GroupBy(f => f.Donem).OrderBy(g => g.Key).Select(g => (g.Key, g.Count())).ToList();
            vm.OneriSayisi = eklenen.Where(f => !f.KapsamDisi && !sozlesmeler.Contains(f.SapAnahtar)).Select(f => f.SapAnahtar).Distinct().Count();
            return vm;
        }

        // ═══════════════════════════════════════════════════════════
        //  Kararlar
        // ═══════════════════════════════════════════════════════════

        /// <summary>Faturanın bugünkü sonucu; karar bu sonuca göre kaydedilir.</summary>
        private async Task<Dictionary<int, FaturaSonucu>> SonuclarAsync(int tedarikciId, DateTime ay, CancellationToken ct)
        {
            var f = (await AyFaturalariAsync(tedarikciId, ay, ct)).Where(x => !x.KapsamDisi).ToList();
            return Calistir(ay, f, await TanimlarAsync(tedarikciId, ct)).Faturalar.ToDictionary(x => x.Fatura.GelenFaturaID);
        }

        private static void KararYaz(GelenFatura f, FaturaKarar karar, string? not, string? iz, string? kullanici)
        {
            f.Karar = karar;
            f.KararNotu = karar == FaturaKarar.Yok ? null : not;
            f.KararIzi = karar == FaturaKarar.Yok ? null : iz;
            f.KararVerenAd = karar == FaturaKarar.Yok ? null : kullanici;
            f.KararTarihi = karar == FaturaKarar.Yok ? null : DateTime.Now;
        }

        public async Task<CtSonuc> TopluOnayAsync(int tedarikciId, DateTime ay, IReadOnlyCollection<int> faturaIdler, string? kullanici, CancellationToken ct = default)
        {
            ay = FaturaPlani.AyBasi(ay);
            if (faturaIdler.Count == 0) return CtSonuc.Hata("Fatura seçilmedi.");
            if (await KapaliAsync(tedarikciId, ay, ct)) return CtSonuc.Hata($"{AyAdi(ay)} kapatılmış.");
            var sonuclar = await SonuclarAsync(tedarikciId, ay, ct);
            var kayitlar = await _db.GelenFaturalar.Where(f => f.TedarikciID == tedarikciId && f.Donem == ay && !f.KapsamDisi).ToListAsync(ct);
            var secili = faturaIdler.ToHashSet();
            int n = 0, atlanan = 0;
            foreach (var f in kayitlar.Where(f => secili.Contains(f.GelenFaturaID)))
            {
                // Sayfa açıldıktan sonra tanım değişmiş olabilir: yalnız ŞU AN uyuşan onaylanır
                if (!sonuclar.TryGetValue(f.GelenFaturaID, out var s) || s.Sonuc != FaturaSonuc.Uyuyor) { atlanan++; continue; }
                KararYaz(f, FaturaKarar.Onaylandi, null, s.Iz, kullanici);
                n++;
            }
            await _db.SaveChangesAsync(ct);
            var r = new CtSonuc { Id = n };
            if (atlanan > 0) r.Uyarilar.Add($"{atlanan} fatura artık uymadığı için onaylanmadı.");
            return r;
        }

        public async Task<CtSonuc> KararAsync(int faturaId, FaturaKarar karar, string? not, string? kullanici, CancellationToken ct = default)
        {
            var f = await _db.GelenFaturalar.FirstOrDefaultAsync(x => x.GelenFaturaID == faturaId, ct);
            if (f == null) return CtSonuc.Hata("Fatura bulunamadı.");
            if (!Enum.IsDefined(karar)) return CtSonuc.Hata("Karar geçersiz.");
            if (await KapaliAsync(f.TedarikciID, f.Donem, ct)) return CtSonuc.Hata($"{AyAdi(f.Donem)} kapatılmış.");
            not = Bosalt(not);
            string? iz = null;
            if (karar != FaturaKarar.Yok)
            {
                if (f.KapsamDisi) return CtSonuc.Hata("Kapsam dışı faturaya karar verilmez.");
                if (!(await SonuclarAsync(f.TedarikciID, f.Donem, ct)).TryGetValue(faturaId, out var s)) return CtSonuc.Hata("Fatura sonucu hesaplanamadı.");
                if (not == null && (karar == FaturaKarar.Itiraz || s.Sonuc != FaturaSonuc.Uyuyor)) return CtSonuc.Hata("Farklı faturada gerekçe yazmak zorunlu.");
                iz = s.Iz;
            }
            KararYaz(f, karar, not == null ? null : Kisalt(not, 1000), iz, kullanici);
            await _db.SaveChangesAsync(ct);
            return new CtSonuc { Id = faturaId };
        }

        public async Task<CtSonuc> GelmeyenKararAsync(int tedarikciId, DateTime ay, IReadOnlyCollection<int> kalemIdler, GelmeyenKarar? karar, string? not, string? kullanici, CancellationToken ct = default)
        {
            ay = FaturaPlani.AyBasi(ay);
            if (await KapaliAsync(tedarikciId, ay, ct)) return CtSonuc.Hata($"{AyAdi(ay)} kapatılmış.");
            if (karar.HasValue && !Enum.IsDefined(karar.Value)) return CtSonuc.Hata("Karar geçersiz.");
            var idler = kalemIdler.ToList();
            var gecerli = await _db.SozlesmeKalemleri.Where(k => idler.Contains(k.SozlesmeKalemID) && k.Sozlesme!.TakipDosyasi!.TedarikciID == tedarikciId)
                .Select(k => k.SozlesmeKalemID).ToListAsync(ct);
            if (gecerli.Count == 0) return CtSonuc.Hata("Kalem bulunamadı.");
            var eski = await _db.BeklenenKalemKararlari.Where(k => k.Donem == ay && gecerli.Contains(k.SozlesmeKalemID)).ToListAsync(ct);
            if (!karar.HasValue) _db.BeklenenKalemKararlari.RemoveRange(eski);
            else
                foreach (var id in gecerli)
                {
                    var k = eski.FirstOrDefault(x => x.SozlesmeKalemID == id);
                    if (k == null) { k = new BeklenenKalemKarar { SozlesmeKalemID = id, Donem = ay }; _db.BeklenenKalemKararlari.Add(k); }
                    k.Karar = karar.Value;
                    k.Notu = Bosalt(not) is string n ? Kisalt(n, 500) : null;
                    k.KararVerenAd = kullanici;
                    k.KararTarihi = DateTime.Now;
                }
            await _db.SaveChangesAsync(ct);
            return new CtSonuc { Id = gecerli.Count };
        }

        // ═══════════════════════════════════════════════════════════
        //  Fatura işlemleri
        // ═══════════════════════════════════════════════════════════

        public async Task<CtSonuc> DonemDegistirAsync(int faturaId, DateTime ay, CancellationToken ct = default)
        {
            ay = FaturaPlani.AyBasi(ay);
            var f = await _db.GelenFaturalar.FirstOrDefaultAsync(x => x.GelenFaturaID == faturaId, ct);
            if (f == null) return CtSonuc.Hata("Fatura bulunamadı.");
            if (Math.Abs((ay.Year - f.FaturaTarihi.Year) * 12 + ay.Month - f.FaturaTarihi.Month) > 12) return CtSonuc.Hata("Dönem fatura tarihinden en çok 12 ay uzak olabilir.");
            if (await KapaliAsync(f.TedarikciID, f.Donem, ct)) return CtSonuc.Hata($"{AyAdi(f.Donem)} kapatılmış.");
            if (await KapaliAsync(f.TedarikciID, ay, ct)) return CtSonuc.Hata($"{AyAdi(ay)} kapatılmış.");
            f.Donem = ay;
            KararYaz(f, FaturaKarar.Yok, null, null, null);
            await _db.SaveChangesAsync(ct);
            return new CtSonuc { Id = faturaId };
        }

        public async Task<CtSonuc> KapsamAsync(int faturaId, bool kapsamDisi, CancellationToken ct = default)
        {
            var f = await _db.GelenFaturalar.FirstOrDefaultAsync(x => x.GelenFaturaID == faturaId, ct);
            if (f == null) return CtSonuc.Hata("Fatura bulunamadı.");
            if (await KapaliAsync(f.TedarikciID, f.Donem, ct)) return CtSonuc.Hata($"{AyAdi(f.Donem)} kapatılmış.");
            f.KapsamDisi = kapsamDisi;
            KararYaz(f, FaturaKarar.Yok, null, null, null);
            await _db.SaveChangesAsync(ct);
            return new CtSonuc { Id = faturaId };
        }

        public async Task<CtSonuc> FaturaSilAsync(int faturaId, CancellationToken ct = default)
        {
            var f = await _db.GelenFaturalar.FirstOrDefaultAsync(x => x.GelenFaturaID == faturaId, ct);
            if (f == null) return CtSonuc.Hata("Fatura bulunamadı.");
            if (await KapaliAsync(f.TedarikciID, f.Donem, ct)) return CtSonuc.Hata($"{AyAdi(f.Donem)} kapatılmış.");
            _db.GelenFaturalar.Remove(f);
            await _db.SaveChangesAsync(ct);
            return new CtSonuc();
        }

        public async Task<CtSonuc> AyKapatAsync(int tedarikciId, DateTime ay, string? kullanici, CancellationToken ct = default)
        {
            ay = FaturaPlani.AyBasi(ay);
            if (await KapaliAsync(tedarikciId, ay, ct)) return CtSonuc.Hata($"{AyAdi(ay)} zaten kapatılmış.");
            var vm = await HesaplaAsync(tedarikciId, ay, ct);
            if (vm.Faturalar.Count == 0) return CtSonuc.Hata("Bu ayda fatura yok.");
            if (vm.AySuruyor) return CtSonuc.Hata("Ay bitmeden kapatılamaz.");
            if (vm.AcikIs > 0) return CtSonuc.Hata($"{vm.AcikIs} iş hâlâ açık; önce karar verin.");
            _db.FaturaKontrolDonemleri.Add(new FaturaKontrolDonem { TedarikciID = tedarikciId, Donem = ay, KapatanAd = kullanici, OzetJson = JsonSerializer.Serialize(vm) });
            await _db.SaveChangesAsync(ct);
            return new CtSonuc();
        }

        public async Task<CtSonuc> AyAcAsync(int tedarikciId, DateTime ay, CancellationToken ct = default)
        {
            ay = FaturaPlani.AyBasi(ay);
            var d = await _db.FaturaKontrolDonemleri.FirstOrDefaultAsync(x => x.TedarikciID == tedarikciId && x.Donem == ay, ct);
            if (d == null) return CtSonuc.Hata("Ay kapalı değil.");
            _db.FaturaKontrolDonemleri.Remove(d);
            await _db.SaveChangesAsync(ct);
            return new CtSonuc();
        }

        // ═══════════════════════════════════════════════════════════
        //  Tanım önerileri: faturadan hastane, cihaz, sözleşme, bedel
        // ═══════════════════════════════════════════════════════════

        public async Task<FkOnerilerVm> OnerilerAsync(int? tedarikciId, CancellationToken ct = default)
        {
            var ted = await TedarikcilerAsync(ct);
            var tid = TedarikciSec(tedarikciId, ted);
            var vm = new FkOnerilerVm { TedarikciID = tid, Tedarikciler = ted };

            var son = await _db.GelenFaturalar.Where(f => f.TedarikciID == tid && !f.KapsamDisi).MaxAsync(f => (DateTime?)f.Donem, ct);
            if (!son.HasValue) return vm;
            var ilk = son.Value.AddMonths(-OneriAy + 1);
            var faturalar = await _db.GelenFaturalar.AsNoTracking().Include(f => f.Satirlar)
                .Where(f => f.TedarikciID == tid && !f.KapsamDisi && f.Donem >= ilk).ToListAsync(ct);
            vm.FaturaSayisi = faturalar.Count;
            vm.AySayisi = faturalar.Select(f => f.Donem).Distinct().Count();

            var t = await TanimlarAsync(tid, ct);
            var tanimsiz = new List<(SatirSonuc S, GelenFatura F)>();
            foreach (var g in faturalar.GroupBy(f => f.Donem).OrderBy(g => g.Key))
                foreach (var fs in Calistir(g.Key, g.ToList(), t).Faturalar.Where(x => x.Fatura.SapAnahtar.Length > 0 && !string.Equals(x.Fatura.Tip, "IADE", StringComparison.OrdinalIgnoreCase)))
                    tanimsiz.AddRange(fs.Satirlar.Where(s => s.Kalem == null).Select(s => (s, fs.Fatura)));

            var hastaneler = await _db.Hospitals.AsNoTracking().Where(h => h.Aktif).OrderBy(h => h.HospitalName)
                .Select(h => new { h.HospitalID, h.HospitalName }).ToListAsync(ct);
            vm.Hastaneler = hastaneler.Select(h => new CtSecenek(h.HospitalID, h.HospitalName)).ToList();
            var dosyalar = await _db.TakipDosyalari.AsNoTracking().Where(d => d.TedarikciID == tid && d.Durum != TakipDosyasiDurum.Kapandi).OrderBy(d => d.Ad)
                .Select(d => new { d.TakipDosyasiID, d.Ad, Kurumlar = d.Kurumlar.Select(k => k.HospitalID).ToList() }).ToListAsync(ct);
            vm.Dosyalar = dosyalar.Select(d => new CtSecenek(d.TakipDosyasiID, d.Ad, string.Join(",", d.Kurumlar))).ToList();

            foreach (var mg in tanimsiz.GroupBy(x => x.F.MusteriAnahtar))
            {
                var ornek = mg.OrderByDescending(x => x.F.FaturaTarihi).First().F;
                var kart = new FkOneriKartVm { TedarikciID = tid, MusteriNo = ornek.MusteriNo, MusteriAd = ornek.MusteriAd };
                if (t.Musteriler.TryGetValue(mg.Key, out var mu) && mu.HospitalID.HasValue) kart.HospitalID = mu.HospitalID;
                else if (HastaneTahmin(ornek.MusteriAd, hastaneler.Select(h => (h.HospitalID, h.HospitalName))) is int hid) { kart.HospitalID = hid; kart.HastaneTahmin = true; }
                if (kart.HospitalID.HasValue)
                {
                    var uygun = dosyalar.Where(d => d.Kurumlar.Contains(kart.HospitalID.Value)).ToList();
                    if (uygun.Count == 1) kart.TakipDosyasiID = uygun[0].TakipDosyasiID;
                }

                foreach (var sg in mg.GroupBy(x => x.F.SapAnahtar).OrderBy(g => g.Key))
                {
                    var sonF = sg.OrderByDescending(x => x.F.FaturaTarihi).First().F;
                    t.Sozlesmeler.TryGetValue(sg.Key, out var mevcut);
                    kart.Sozlesmeler.Add(new FkOneriSozlesmeVm
                    {
                        SapSozlesmeNo = sonF.SapSozlesmeNo ?? sg.Key, SozlesmeID = mevcut?.SozlesmeID, MevcutDosyaAdi = mevcut?.DosyaAdi,
                        VadeGun = sonF.VadeGun, SiparisRef = sonF.SiparisRef,
                        FaturaNolar = string.Join(", ", sg.Select(x => x.F.FaturaNo).Distinct().OrderBy(x => x).Take(6)),
                        Kalemler = sg.GroupBy(x => (x.S.Satir.MalzemeAnahtar, x.S.Satir.SeriAnahtar))
                            .Select(kg => KalemOner(kg.ToList(), t, mevcut != null, sg.Key))
                            .OrderBy(k => k.MalzemeKodu).ThenBy(k => k.SeriNo).ToList()
                    });
                }
                vm.Kartlar.Add(kart);
            }
            vm.Kartlar = vm.Kartlar.OrderBy(k => k.MusteriAd, StringComparer.Create(TR, true)).ToList();
            return vm;
        }

        private static FkOneriKalemVm KalemOner(List<(SatirSonuc S, GelenFatura F)> l, Tanimlar t, bool sozlesmeVar, string sapAnahtar)
        {
            var son = l.OrderByDescending(x => x.F.FaturaTarihi).First();
            var sat = son.S.Satir;
            var aylar = l.Select(x => x.F.Donem).Distinct().OrderBy(d => d).ToList();
            decimal? Birim((SatirSonuc S, GelenFatura F) x) => x.S.Doviz.HasValue ? Math.Round(x.S.Doviz.Value / (x.S.Satir.Miktar == 0 ? 1 : x.S.Satir.Miktar), 2) : null;
            var bedel = t.Malzemeler.TryGetValue(sat.MalzemeAnahtar, out var mal) ? mal.BedelTuru : UblFaturaOkuyucu.BedelTahmin(sat.Tanim);
            var k = new FkOneriKalemVm
            {
                // Tanımlı sözleşmede çıkan fazla bedel hata olabilir; kendiliğinden seçili gelmez
                Sec = !sozlesmeVar,
                MalzemeKodu = sat.MalzemeKodu, Tanim = sat.Tanim, SeriNo = sat.SeriNo, BedelTuru = bedel,
                Model = sat.SeriNo == null ? null : UblFaturaOkuyucu.ModelTahmin(sat.ModelMetni, sat.Tanim),
                BirimTutar = Birim(son)?.ToString("0.00", TR),
                KdvOrani = (mal?.KdvOrani ?? sat.KdvOrani)?.ToString("0.##", TR),
                Baslangic = aylar[0], GorulenAy = aylar.Count
            };

            var ayMiktar = l.GroupBy(x => x.F.Donem).Select(g => g.Sum(x => x.S.Satir.Miktar)).Max();
            k.Miktar = (sat.SeriAnahtar.Length > 0 ? sat.Miktar : ayMiktar).ToString("0.##", TR);
            if (sat.SeriAnahtar.Length > 0 && ayMiktar > sat.Miktar) k.Notlar.Add("Aynı ay birden çok kez kesilmiş, mükerrer olabilir.");

            if (aylar.Count >= 2)
            {
                var ara = aylar.Zip(aylar.Skip(1), (a, b) => (b.Year - a.Year) * 12 + b.Month - a.Month).Min();
                k.Siklik = ara >= 12 ? FaturaSikligi.Yillik : ara >= 6 ? FaturaSikligi.AltiAylik : ara >= 3 ? FaturaSikligi.UcAylik : FaturaSikligi.Aylik;
                var fiyatlar = l.OrderBy(x => x.F.FaturaTarihi).Select(Birim).Where(f => f.HasValue).Select(f => f!.Value).ToList();
                if (fiyatlar.Count > 1 && fiyatlar.Max() - fiyatlar.Min() > Tolerans)
                    k.Notlar.Add($"Fiyat aylar arasında değişmiş: {string.Join(" → ", fiyatlar.Distinct().Select(f => f.ToString("0.00", TR)))}.");
            }
            else k.Siklik = (sat.Tanim ?? "").Contains("STARTER", StringComparison.OrdinalIgnoreCase) ? FaturaSikligi.TekSefer : FaturaSikligi.Aylik;

            if (sat.SeriAnahtar.Length > 0 && t.Cihazlar.TryGetValue(sat.SeriAnahtar, out var c))
            {
                k.KayitliYer = c.Yer(son.F.FaturaTarihi.Date)?.HastaneAdi ?? "yerleşimi yok";
                var baska = t.Kalemler.FirstOrDefault(x => x.CihazID == c.CihazID && x.MalzemeAnahtar == sat.MalzemeAnahtar && x.SapAnahtar != sapAnahtar);
                if (baska != null) k.Notlar.Add($"Aynı bedel SAP {baska.SapNo} sözleşmesinde de tanımlı. Sözleşme yenilendiyse eskisine bitiş tarihi girin.");
            }
            return k;
        }

        /// <summary>
        /// "DENİZLİ DEVLET HASTANESİ ÖZEM TIBBİ CİHAZL.GIDA TUR.SAN" → hastane. Yalnız tek ve belirgin aday varsa önerir.
        /// </summary>
        private static int? HastaneTahmin(string? musteriAd, IEnumerable<(int Id, string Ad)> hastaneler)
        {
            static HashSet<string> Kelimeler(string s) => s.ToLower(TR).Split(new[] { ' ', '.', ',', '-', '/', '(', ')' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(ReferansKodu.AdNormalize).Where(k => k.Length > 1 && k is not ("hastanesi" or "hastane" or "hast" or "ozel" or "ve" or "la")).ToHashSet();
            if (string.IsNullOrWhiteSpace(musteriAd)) return null;
            var i = musteriAd.IndexOf("ÖZEM", StringComparison.OrdinalIgnoreCase);
            var a = Kelimeler(i > 0 ? musteriAd[..i] : musteriAd);
            if (a.Count == 0) return null;
            var puan = hastaneler.Select(h => { var b = Kelimeler(h.Ad); return (h.Id, P: b.Count == 0 ? 0.0 : (double)a.Intersect(b).Count() / a.Union(b).Count()); })
                .OrderByDescending(x => x.P).Take(2).ToList();
            return puan.Count > 0 && puan[0].P >= 0.6 && (puan.Count == 1 || puan[0].P > puan[1].P) ? puan[0].Id : null;
        }

        public async Task<CtSonuc> OneriKaydetAsync(FkOneriKartVm kart, string? kullanici, CancellationToken ct = default)
        {
            var r = new CtSonuc();
            var tid = kart.TedarikciID;
            var musteriAnahtar = FaturaPlani.MusteriNoAnahtar(kart.MusteriNo);
            var secili = kart.Sozlesmeler.Select(s => (S: s, K: s.Kalemler.Where(k => k.Sec).ToList())).Where(x => x.K.Count > 0).ToList();

            if (!await _db.Tedarikciler.AnyAsync(x => x.TedarikciID == tid, ct)) return CtSonuc.Hata("Tedarikçi bulunamadı.");
            if (secili.Count == 0) return CtSonuc.Hata("Kaydedilecek satır seçilmedi.");
            if (!kart.HospitalID.HasValue) r.Hatalar.Add("Hastane seçin.");
            var hastaneIdler = secili.SelectMany(x => x.K).Select(k => k.HospitalID ?? kart.HospitalID).Where(h => h.HasValue).Select(h => h!.Value).Append(kart.HospitalID ?? 0).Where(h => h > 0).Distinct().ToList();
            if (await _db.Hospitals.CountAsync(h => hastaneIdler.Contains(h.HospitalID), ct) != hastaneIdler.Count) r.Hatalar.Add("Seçilen hastane bulunamadı.");
            if (!Enum.IsDefined(kart.Mulkiyet)) r.Hatalar.Add("Mülkiyet geçersiz.");

            var sozMevcut = (await _db.Sozlesmeler.Include(s => s.Kalemler).Include(s => s.TakipDosyasi).Where(s => s.TakipDosyasi!.TedarikciID == tid).ToListAsync(ct))
                .GroupBy(s => ReferansKodu.Normalize(s.SapSozlesmeNo)).ToDictionary(g => g.Key, g => g.First());

            var kartDosyasiGerekli = secili.Any(x => x.S.TakipDosyasiID is not > 0 && !sozMevcut.ContainsKey(ReferansKodu.Normalize(x.S.SapSozlesmeNo)));
            if (kartDosyasiGerekli)
            {
                if (!kart.TakipDosyasiID.HasValue) r.Hatalar.Add("Takip dosyası (ihale) seçin.");
                else if (kart.TakipDosyasiID == 0 && Bosalt(kart.YeniDosyaAdi) == null) r.Hatalar.Add("Yeni dosyanın adını yazın.");
                if (kart.TakipDosyasiID == 0 && kart.YeniDosyaBaslangic.HasValue && kart.YeniDosyaBitis < kart.YeniDosyaBaslangic) r.Hatalar.Add("Dosya bitişi başlangıçtan önce olamaz.");
            }

            var okunan = new Dictionary<FkOneriKalemVm, (decimal tutar, decimal miktar, decimal? kdv)>();
            foreach (var k in secili.SelectMany(x => x.K))
            {
                var ad = k.SeriNo ?? k.MalzemeKodu ?? "Satır";
                if (Bosalt(k.MalzemeKodu) == null) r.Hatalar.Add($"{ad}: malzeme kodu boş.");
                if (!FaturaPlani.SayiOku(k.BirimTutar, out var tutar) || tutar is null or < 0) { r.Hatalar.Add($"{ad}: fiyat okunamadı."); continue; }
                if (!FaturaPlani.SayiOku(k.Miktar, out var miktar) || miktar is null or <= 0) { r.Hatalar.Add($"{ad}: miktar okunamadı."); continue; }
                if (!FaturaPlani.SayiOku(k.KdvOrani, out var kdv) || kdv is < 0 or > 100) { r.Hatalar.Add($"{ad}: KDV oranı okunamadı."); continue; }
                if (!k.Baslangic.HasValue) r.Hatalar.Add($"{ad}: başlangıç tarihi boş.");
                if (!Enum.IsDefined(k.BedelTuru) || !Enum.IsDefined(k.Siklik) || (k.Mulkiyet.HasValue && !Enum.IsDefined(k.Mulkiyet.Value))) r.Hatalar.Add($"{ad}: seçim geçersiz.");
                if (Bosalt(k.SeriNo) != null && Bosalt(k.Model) == null) r.Hatalar.Add($"{ad}: cihaz modeli boş.");
                okunan[k] = (tutar.Value, miktar.Value, kdv);
            }
            if (!r.Basarili) return r;

            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            // 1) Ship-to → hastane
            if (musteriAnahtar.Length > 0)
            {
                var m = await _db.TedarikciMusteriNolari.FirstOrDefaultAsync(x => x.TedarikciID == tid && x.Anahtar == musteriAnahtar, ct);
                if (m == null)
                {
                    m = new TedarikciMusteriNo { TedarikciID = tid, MusteriNo = kart.MusteriNo!.Trim(), Anahtar = musteriAnahtar, Ad = Bosalt(kart.MusteriAd) is string a ? Kisalt(a, 250) : null };
                    _db.TedarikciMusteriNolari.Add(m);
                }
                if (m.HospitalID != kart.HospitalID) { m.HospitalID = kart.HospitalID; m.GuncellemeTarihi = DateTime.Now; m.GuncelleyenAd = kullanici; }
            }

            // 2) Takip dosyaları
            var dosyalar = new Dictionary<int, TakipDosyasi>();
            async Task<TakipDosyasi?> DosyaAl(int id)
            {
                if (dosyalar.TryGetValue(id, out var d)) return d;
                if (id == 0)
                {
                    d = new TakipDosyasi
                    {
                        Ad = Kisalt(kart.YeniDosyaAdi!.Trim(), 200), TedarikciID = tid, OlusturanAd = kullanici,
                        BaslangicTarihi = kart.YeniDosyaBaslangic?.Date, BitisTarihi = kart.YeniDosyaBitis?.Date
                    };
                    _db.TakipDosyalari.Add(d);
                }
                else d = await _db.TakipDosyalari.Include(x => x.Kurumlar).FirstOrDefaultAsync(x => x.TakipDosyasiID == id && x.TedarikciID == tid, ct);
                if (d != null) dosyalar[id] = d;
                return d;
            }

            var seriler = secili.SelectMany(x => x.K).Select(k => FaturaPlani.SeriAnahtar(k.SeriNo)).Where(s => s.Length > 0).Distinct().ToList();
            var cihazlar = await _db.Cihazlar.Include(c => c.Yerlesimler).Where(c => c.TedarikciID == tid && seriler.Contains(c.SeriAnahtar)).ToDictionaryAsync(c => c.SeriAnahtar, ct);
            var malzemeler = await _db.TedarikciMalzemeleri.Where(m => m.TedarikciID == tid).ToDictionaryAsync(m => m.Anahtar, ct);
            int yeniCihaz = 0, yeniKalem = 0, yeniSozlesme = 0;

            foreach (var (s, satirlar) in secili)
            {
                var sapA = ReferansKodu.Normalize(s.SapSozlesmeNo);
                if (sapA.Length == 0) return CtSonuc.Hata("SAP sözleşme numarası boş.");
                TakipDosyasi? dosya;
                if (sozMevcut.TryGetValue(sapA, out var soz))
                {
                    dosya = await DosyaAl(soz.TakipDosyasiID);
                }
                else
                {
                    dosya = await DosyaAl(s.TakipDosyasiID is > 0 ? s.TakipDosyasiID.Value : kart.TakipDosyasiID!.Value);
                    if (dosya == null) return CtSonuc.Hata("Takip dosyası bulunamadı.");
                    soz = new Sozlesme
                    {
                        TakipDosyasi = dosya, SapSozlesmeNo = Kisalt(s.SapSozlesmeNo.Trim(), 30), BaslangicTarihi = satirlar.Min(k => k.Baslangic!.Value).Date,
                        FaturaMusteriNo = Bosalt(kart.MusteriNo), VadeGun = s.VadeGun, FaturadanOlustu = true, OlusturanAd = kullanici,
                        Aciklama = "Gelen faturadan oluşturuldu: " + Kisalt(s.FaturaNolar ?? "", 500)
                    };
                    _db.Sozlesmeler.Add(soz);
                    sozMevcut[sapA] = soz;
                    yeniSozlesme++;
                }
                if (dosya == null) return CtSonuc.Hata("Takip dosyası bulunamadı.");

                foreach (var k in satirlar)
                {
                    var (tutar, miktar, kdv) = okunan[k];
                    var hastane = k.HospitalID ?? kart.HospitalID!.Value;
                    var bas = k.Baslangic!.Value.Date;
                    var malA = ReferansKodu.Normalize(k.MalzemeKodu);
                    var tanim = Kisalt(Bosalt(k.Tanim) ?? k.MalzemeKodu!.Trim(), 250);

                    // 3) Cihaz ve yerleşimi
                    Cihaz? c = null;
                    var sa = FaturaPlani.SeriAnahtar(k.SeriNo);
                    if (sa.Length > 0)
                    {
                        if (!cihazlar.TryGetValue(sa, out c))
                        {
                            c = new Cihaz
                            {
                                TedarikciID = tid, SeriNo = k.SeriNo!.Trim(), SeriAnahtar = sa, Model = Kisalt(k.Model!.Trim(), 150), OlusturanAd = kullanici,
                                Tur = k.BedelTuru == BedelTuru.Yazilim ? CihazTuru.Yazilim : CihazTuru.Analizor
                            };
                            _db.Cihazlar.Add(c);
                            cihazlar[sa] = c;
                            yeniCihaz++;
                        }
                        if (c.Yerlesimler.Count == 0)
                            c.Yerlesimler.Add(new CihazYerlesim { HospitalID = hastane, TakipDosyasi = dosya, Mulkiyet = k.Mulkiyet ?? kart.Mulkiyet, BaslangicTarihi = bas, OlusturanAd = kullanici });
                        else hastane = c.Yerlesimler.OrderByDescending(y => y.BaslangicTarihi).First().HospitalID;   // cihaz zaten kayıtlı: yeri değiştirilmez
                    }

                    if (dosya.Kurumlar.All(x => x.HospitalID != hastane)) dosya.Kurumlar.Add(new TakipDosyasiKurum { HospitalID = hastane });

                    // 4) Beklenen bedel
                    if (soz.Kalemler.Any(x => x.MalzemeAnahtar == malA && (c == null ? x.CihazID == null && x.Cihaz == null : x.Cihaz == c || (c.CihazID > 0 && x.CihazID == c.CihazID)))) continue;
                    soz.Kalemler.Add(new SozlesmeKalem
                    {
                        Sira = soz.Kalemler.Count == 0 ? 1 : soz.Kalemler.Max(x => x.Sira) + 1, BedelTuru = k.BedelTuru, MalzemeKodu = Kisalt(k.MalzemeKodu!.Trim(), 40), MalzemeAnahtar = malA,
                        Tanim = tanim, HospitalID = hastane, Cihaz = c, Miktar = miktar, BirimTutar = tutar, Siklik = k.Siklik, BaslangicTarihi = bas
                    });
                    yeniKalem++;

                    // 5) Malzeme kodu
                    if (!malzemeler.ContainsKey(malA))
                    {
                        var m = new TedarikciMalzeme { TedarikciID = tid, MalzemeKodu = Kisalt(k.MalzemeKodu!.Trim(), 40), Anahtar = malA, Tanim = tanim, BedelTuru = k.BedelTuru, KdvOrani = kdv, GuncellemeTarihi = DateTime.Now, GuncelleyenAd = kullanici };
                        _db.TedarikciMalzemeleri.Add(m);
                        malzemeler[malA] = m;
                    }
                }
            }

            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            r.Uyarilar.Add($"{yeniSozlesme} sözleşme, {yeniCihaz} cihaz, {yeniKalem} beklenen bedel eklendi.");
            return r;
        }

        // ═══════════════════════════════════════════════════════════
        //  Malzeme kodları ve proforma doğrulaması
        // ═══════════════════════════════════════════════════════════

        public async Task<FkMalzemelerVm> MalzemelerAsync(int? tedarikciId, CancellationToken ct = default)
        {
            var ted = await TedarikcilerAsync(ct);
            var tid = TedarikciSec(tedarikciId, ted);
            var sayi = await _db.SozlesmeKalemleri.Where(k => k.Sozlesme!.TakipDosyasi!.TedarikciID == tid && k.MalzemeAnahtar != null)
                .GroupBy(k => k.MalzemeAnahtar!).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N, ct);
            var l = await _db.TedarikciMalzemeleri.AsNoTracking().Where(m => m.TedarikciID == tid).OrderBy(m => m.MalzemeKodu).ToListAsync(ct);
            return new FkMalzemelerVm
            {
                TedarikciID = tid, Tedarikciler = ted,
                Malzemeler = l.Select(m => new FkMalzemeVm
                {
                    TedarikciMalzemeID = m.TedarikciMalzemeID, MalzemeKodu = m.MalzemeKodu, Tanim = m.Tanim, BedelTuru = m.BedelTuru,
                    KdvOrani = m.KdvOrani?.ToString("0.##", TR), KalemSayisi = sayi.TryGetValue(m.Anahtar, out var n) ? n : 0
                }).ToList()
            };
        }

        public async Task<CtSonuc> MalzemeKaydetAsync(FkMalzemeVm vm, string? kullanici, CancellationToken ct = default)
        {
            var m = await _db.TedarikciMalzemeleri.FirstOrDefaultAsync(x => x.TedarikciMalzemeID == vm.TedarikciMalzemeID, ct);
            if (m == null) return CtSonuc.Hata("Malzeme bulunamadı.");
            if (Bosalt(vm.Tanim) == null) return CtSonuc.Hata("Tanım boş olamaz.");
            if (!Enum.IsDefined(vm.BedelTuru)) return CtSonuc.Hata("Bedel türü geçersiz.");
            if (!FaturaPlani.SayiOku(vm.KdvOrani, out var kdv) || kdv is < 0 or > 100) return CtSonuc.Hata("KDV oranı 0 ile 100 arasında olmalı.");
            m.Tanim = Kisalt(vm.Tanim.Trim(), 250);
            m.BedelTuru = vm.BedelTuru;
            m.KdvOrani = kdv;
            m.GuncellemeTarihi = DateTime.Now;
            m.GuncelleyenAd = kullanici;
            await _db.SaveChangesAsync(ct);
            return new CtSonuc { Id = m.TedarikciID };
        }

        public async Task<CtSonuc> SozlesmeDogrulaAsync(int sozlesmeId, bool dogrulandi, string? kullanici, CancellationToken ct = default)
        {
            var s = await _db.Sozlesmeler.FirstOrDefaultAsync(x => x.SozlesmeID == sozlesmeId, ct);
            if (s == null) return CtSonuc.Hata("Sözleşme bulunamadı.");
            s.DogrulamaTarihi = dogrulandi ? DateTime.Now : null;
            s.DogrulayanAd = dogrulandi ? kullanici : null;
            await _db.SaveChangesAsync(ct);
            return new CtSonuc { Id = s.TakipDosyasiID };
        }
    }
}
