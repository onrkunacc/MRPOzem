using CRMOzem.Business.Interfaces;
using CRMOzem.Core.Enums;
using CRMOzem.Core.Models;
using CRMOzem.Core.ViewModels;
using CRMOzem.DataAccess.Context;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace CRMOzem.Business.Services
{
    /// <summary>
    /// Kota raporlama: yıl × ay karşılaştırması, iki dönem arasındaki farkın kaynakları
    /// (kota / tedarikçi / kalem / hastane, TL'de kur etkisi), proforma birim fiyat değişiklikleri
    /// ve gider hesaplarının ay ay karşılaştırması (adet etkisi / fiyat etkisi).
    /// </summary>
    public class KotaRaporService : IKotaRaporService
    {
        private readonly ApplicationDbContext _db;
        private static readonly CultureInfo TR = CultureInfo.GetCultureInfo("tr-TR");
        private const int KirilimSatir = 12;

        public KotaRaporService(ApplicationDbContext db) => _db = db;

        private static string AyAd(DateTime d) => TR.TextInfo.ToTitleCase(d.ToString("MMMM yyyy", TR));
        private static string AyKisa(DateTime d) => TR.TextInfo.ToTitleCase(d.ToString("MMM yyyy", TR));
        private static string DonemAd(DateTime bas, DateTime bit) =>
            bas == bit ? AyAd(bas) : bas.Year == bit.Year ? $"{TR.TextInfo.ToTitleCase(bas.ToString("MMM", TR))} – {AyKisa(bit)}" : $"{AyKisa(bas)} – {AyKisa(bit)}";

        public static DateTime? AyCoz(string? s) =>
            DateTime.TryParseExact((s ?? "") + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
        private static string AyAnahtar(DateTime d) => d.ToString("yyyy-MM", CultureInfo.InvariantCulture);

        public async Task<KotaRaporVm> BuildAsync(KotaRaporFiltre f, CancellationToken ct = default)
        {
            var vm = new KotaRaporVm { Filtre = f };
            vm.Kotalar = await _db.Kotalar.AsNoTracking().OrderBy(k => k.IsAdi)
                .Select(k => new KotaOptionVm { KotaID = k.KotaID, IsAdi = k.IsAdi, KotaKodu = k.KotaKodu }).ToListAsync(ct);
            var secili = vm.Kotalar.FirstOrDefault(k => k.KotaID == f.KotaId);
            if (secili == null) f.KotaId = null;
            vm.SeciliKotaAd = secili == null ? null : (string.IsNullOrWhiteSpace(secili.KotaKodu) ? secili.IsAdi : $"{secili.KotaKodu} — {secili.IsAdi}");

            // ── Hareketler ──
            var q = _db.KotaHareketleri.AsNoTracking().Include(h => h.Tedarikci).Include(h => h.Kota).Include(h => h.Hospital)
                .Where(h => h.HareketTuru == f.Tur && h.Yil > 2000 && h.Ay >= 1 && h.Ay <= 12);
            if (f.KotaId.HasValue) q = q.Where(h => h.KotaID == f.KotaId);
            if (f.TedarikciGrup.HasValue) q = q.Where(h => h.Tedarikci!.Grup == f.TedarikciGrup);
            var hareketler = await q.ToListAsync(ct);
            decimal Deger(KotaHareket h) => vm.Tl ? h.TLKarsiligi : h.UsdKarsiligi;

            var bugun = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            vm.SonAy = hareketler.Count > 0 ? new[] { hareketler.Max(h => new DateTime(h.Yil, h.Ay, 1)), bugun }.Max() : bugun;
            vm.IlkAy = hareketler.Count > 0 ? hareketler.Min(h => new DateTime(h.Yil, h.Ay, 1)) : bugun.AddYears(-1);
            if (vm.IlkAy > bugun.AddYears(-1)) vm.IlkAy = new DateTime(bugun.Year - 1, 1, 1);

            // ── 1) Yıl × ay ──
            vm.Yillar = hareketler.Select(h => h.Yil).Distinct().OrderByDescending(y => y).Take(4).OrderBy(y => y).ToList();
            if (vm.Yillar.Count == 0) vm.Yillar.Add(DateTime.Today.Year);
            foreach (var y in vm.Yillar)
            {
                var satir = new decimal[13];
                var kur = new decimal?[13];
                foreach (var g in hareketler.Where(h => h.Yil == y).GroupBy(h => h.Ay))
                {
                    satir[g.Key] = g.Sum(Deger);
                    var usd = g.Sum(h => h.UsdKarsiligi); var tl = g.Sum(h => h.TLKarsiligi);
                    kur[g.Key] = usd != 0 && tl != 0 ? Math.Round(tl / usd, 2) : null;
                }
                vm.Matris[y] = satir;
                vm.KurMatris[y] = kur;
                vm.YilToplam[y] = satir.Sum();
            }

            // ── 2) Dönem karşılaştırma ──
            // Varsayılan: B = bu yılın başından bu aya, A = geçen yılın aynı dönemi
            var bBas = AyCoz(f.BBas) ?? new DateTime(bugun.Year, 1, 1);
            var bBit = AyCoz(f.BBit) ?? bugun;
            if (bBit < bBas) (bBas, bBit) = (bBit, bBas);
            var aBas = AyCoz(f.ABas) ?? bBas.AddYears(-1);
            var aBit = AyCoz(f.ABit) ?? bBit.AddYears(-1);
            if (aBit < aBas) (aBas, aBit) = (aBit, aBas);
            f.ABas = AyAnahtar(aBas); f.ABit = AyAnahtar(aBit); f.BBas = AyAnahtar(bBas); f.BBit = AyAnahtar(bBit);
            vm.ADonemAd = DonemAd(aBas, aBit);
            vm.BDonemAd = DonemAd(bBas, bBit);

            bool Icinde(KotaHareket h, DateTime bas, DateTime bit) { var d = new DateTime(h.Yil, h.Ay, 1); return d >= bas && d <= bit; }
            var aH = hareketler.Where(h => Icinde(h, aBas, aBit)).ToList();
            var bH = hareketler.Where(h => Icinde(h, bBas, bBit)).ToList();
            vm.AToplam = aH.Sum(Deger); vm.BToplam = bH.Sum(Deger);
            vm.AUsd = aH.Sum(h => h.UsdKarsiligi); vm.BUsd = bH.Sum(h => h.UsdKarsiligi);
            vm.ATl = aH.Sum(h => h.TLKarsiligi); vm.BTl = bH.Sum(h => h.TLKarsiligi);

            List<KotaRaporKirilim> Kir(Func<KotaHareket, string> anahtar, Func<KotaHareket, string?>? alt = null)
            {
                var anahtarlar = aH.Concat(bH).GroupBy(anahtar).Select(g => new
                {
                    g.Key,
                    Alt = alt == null ? null : g.Select(alt).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x))
                }).ToList();
                var liste = anahtarlar.Select(k => new KotaRaporKirilim
                {
                    Ad = k.Key,
                    Alt = k.Alt,
                    A = aH.Where(h => anahtar(h) == k.Key).Sum(Deger),
                    B = bH.Where(h => anahtar(h) == k.Key).Sum(Deger)
                }).Where(x => x.A != 0 || x.B != 0).OrderByDescending(x => Math.Abs(x.Fark)).ThenByDescending(x => x.B).ToList();

                if (liste.Count > KirilimSatir)
                {
                    var kalan = liste.Skip(KirilimSatir - 1).ToList();
                    liste = liste.Take(KirilimSatir - 1).ToList();
                    liste.Add(new KotaRaporKirilim { Ad = $"Diğer ({kalan.Count})", A = kalan.Sum(x => x.A), B = kalan.Sum(x => x.B) });
                }
                var fark = vm.Fark;
                foreach (var x in liste) x.Pay = fark != 0 ? Math.Round(x.Fark / Math.Abs(fark) * 100, 1) : null;
                return liste;
            }

            vm.KotaKirilim = Kir(h => h.Kota == null ? "—" : (string.IsNullOrWhiteSpace(h.Kota.KotaKodu) ? h.Kota.IsAdi : $"{h.Kota.KotaKodu} · {h.Kota.IsAdi}"), h => h.Kota?.Bolge);
            vm.TedarikciKirilim = Kir(h => h.Tedarikci?.Ad ?? "—", h => h.Tedarikci == null ? null : GrupAd(h.Tedarikci.Grup));
            vm.KalemKirilim = Kir(h => KalemAd(h.Aciklama));
            vm.HastaneKirilim = Kir(h => h.Hospital?.HospitalName ?? "Hastane belirtilmemiş");

            // ── 3) Birim fiyat değişiklikleri (proforma) ──
            var dq = _db.KotaFiyatDegisimleri.AsNoTracking().Include(d => d.Kota).AsQueryable();
            if (f.KotaId.HasValue) dq = dq.Where(d => d.KotaID == f.KotaId);
            var degBas = new[] { aBas, bBas }.Min();
            var degBit = new[] { aBit, bBit }.Max().AddMonths(1);
            vm.FiyatDegisimleri = (await dq.Where(d => d.Tarih >= degBas && d.Tarih < degBit)
                    .OrderByDescending(d => d.Tarih).ThenByDescending(d => d.KotaFiyatDegisimID).Take(300).ToListAsync(ct))
                .Select(d => new KotaRaporFiyatDegisim
                {
                    Tarih = d.Tarih,
                    KotaID = d.KotaID,
                    KotaAd = d.Kota == null ? "" : (string.IsNullOrWhiteSpace(d.Kota.KotaKodu) ? d.Kota.IsAdi : d.Kota.KotaKodu!),
                    RefNo = d.RefNo,
                    UrunAdi = d.UrunAdi,
                    Eski = d.EskiFiyatUsd,
                    Yeni = d.YeniFiyatUsd,
                    Tur = d.Tur,
                    Kaynak = d.Kaynak,
                    Kullanici = d.KullaniciAd
                }).ToList();

            // ── 4) Gider hesapları ──
            var hq = _db.KotaGiderHesaplari.AsNoTracking().AsQueryable();
            if (f.KotaId.HasValue) hq = hq.Where(h => h.KotaID == f.KotaId);
            var hesaplar = await hq.OrderByDescending(h => h.KotaGiderHesapID).ToListAsync(ct);
            // Aynı kota + ay için birden çok hesap varsa en sonuncusu sayılır
            var sonHesaplar = hesaplar.GroupBy(h => new { h.KotaID, h.Yil, h.Ay }).Select(g => g.First()).ToList();
            vm.HesapAylari = sonHesaplar.GroupBy(h => new { h.Yil, h.Ay }).OrderBy(g => g.Key.Yil).ThenBy(g => g.Key.Ay)
                .Select(g => new KotaRaporHesapAy
                {
                    Yil = g.Key.Yil,
                    Ay = g.Key.Ay,
                    DonemAd = AyAd(new DateTime(g.Key.Yil, g.Key.Ay, 1)),
                    KotaSayisi = g.Select(x => x.KotaID).Distinct().Count(),
                    ToplamUsd = g.Sum(x => x.ToplamUsd),
                    ToplamTl = g.Sum(x => x.ToplamTl)
                }).ToList();
            for (var i = 1; i < vm.HesapAylari.Count; i++)
            {
                var o = vm.HesapAylari[i - 1]; var s = vm.HesapAylari[i];
                s.OncekiFarkUsd = s.ToplamUsd - o.ToplamUsd;
                s.OncekiYuzde = o.ToplamUsd != 0 ? Math.Round(s.OncekiFarkUsd.Value / o.ToplamUsd * 100, 1) : null;
            }
            vm.HesapAylari.Reverse();

            if (f.KotaId.HasValue)
            {
                var kotaHesaplari = sonHesaplar.OrderByDescending(h => h.Yil).ThenByDescending(h => h.Ay).ToList();
                vm.HesapSecimleri = kotaHesaplari.Select(h => new KotaRaporHesapSecim
                {
                    Id = h.KotaGiderHesapID,
                    Ad = $"{AyAd(new DateTime(h.Yil, h.Ay, 1))} · ${h.ToplamUsd.ToString("N0", TR)}"
                }).ToList();

                if (kotaHesaplari.Count >= 2)
                {
                    var bId = f.HesapB.HasValue && kotaHesaplari.Any(x => x.KotaGiderHesapID == f.HesapB) ? f.HesapB.Value : kotaHesaplari[0].KotaGiderHesapID;
                    var aId = f.HesapA.HasValue && kotaHesaplari.Any(x => x.KotaGiderHesapID == f.HesapA) && f.HesapA != bId
                        ? f.HesapA.Value
                        : kotaHesaplari.First(x => x.KotaGiderHesapID != bId).KotaGiderHesapID;
                    f.HesapA = aId; f.HesapB = bId;
                    vm.HesapKarsilastirma = await HesapKarsilastirAsync(aId, bId, ct);
                }
            }

            return vm;
        }

        private async Task<KotaRaporHesapKarsilastirma> HesapKarsilastirAsync(int aId, int bId, CancellationToken ct)
        {
            var iki = await _db.KotaGiderHesaplari.AsNoTracking().Include(h => h.Kalemler)
                .Where(h => h.KotaGiderHesapID == aId || h.KotaGiderHesapID == bId).ToListAsync(ct);
            var a = iki.First(h => h.KotaGiderHesapID == aId);
            var b = iki.First(h => h.KotaGiderHesapID == bId);

            string Anahtar(KotaGiderHesapKalem k) => !string.IsNullOrEmpty(k.RefAnahtar) ? k.RefAnahtar! : "AD:" + (k.UrunAdi ?? "").Trim().ToUpperInvariant();
            var aD = a.Kalemler.GroupBy(Anahtar).ToDictionary(g => g.Key, g => g.ToList());
            var bD = b.Kalemler.GroupBy(Anahtar).ToDictionary(g => g.Key, g => g.ToList());

            var sonuc = new KotaRaporHesapKarsilastirma
            {
                AAd = AyAd(new DateTime(a.Yil, a.Ay, 1)),
                BAd = AyAd(new DateTime(b.Yil, b.Ay, 1)),
                AToplam = a.ToplamUsd,
                BToplam = b.ToplamUsd
            };
            foreach (var k in aD.Keys.Union(bD.Keys))
            {
                aD.TryGetValue(k, out var al); bD.TryGetValue(k, out var bl);
                var adetA = al?.Sum(x => x.Adet) ?? 0; var adetB = bl?.Sum(x => x.Adet) ?? 0;
                var tutarA = al?.Sum(x => x.TutarUsd) ?? 0; var tutarB = bl?.Sum(x => x.TutarUsd) ?? 0;
                decimal? fA = adetA != 0 ? Math.Round(tutarA / adetA, 4) : al?.FirstOrDefault()?.BirimFiyatUsd;
                decimal? fB = adetB != 0 ? Math.Round(tutarB / adetB, 4) : bl?.FirstOrDefault()?.BirimFiyatUsd;
                // Fark = adet etkisi (eski fiyatla) + fiyat etkisi (yeni adetle)
                var refFiyat = fA ?? fB ?? 0;
                var adetEtkisi = Math.Round((adetB - adetA) * refFiyat, 2);
                var fiyatEtkisi = Math.Round(tutarB - tutarA - adetEtkisi, 2);
                var ilk = (bl ?? al)!.First();
                sonuc.Satirlar.Add(new KotaRaporHesapSatir
                {
                    RefNo = ilk.RefNo,
                    UrunAdi = ilk.UrunAdi,
                    AdetA = adetA,
                    AdetB = adetB,
                    FiyatA = fA,
                    FiyatB = fB,
                    TutarA = tutarA,
                    TutarB = tutarB,
                    AdetEtkisi = adetEtkisi,
                    FiyatEtkisi = fiyatEtkisi
                });
            }
            sonuc.AdetEtkisi = sonuc.Satirlar.Sum(s => s.AdetEtkisi);
            sonuc.FiyatEtkisi = sonuc.Satirlar.Sum(s => s.FiyatEtkisi);
            sonuc.Satirlar = sonuc.Satirlar.Where(s => s.Fark != 0).OrderByDescending(s => Math.Abs(s.Fark)).Take(25).ToList();
            return sonuc;
        }

        private static string GrupAd(TedarikciGrup g) => g switch
        {
            TedarikciGrup.Abbott => "Abbott",
            TedarikciGrup.ThirdParty => "3rd Party",
            TedarikciGrup.Ozem => "Özem",
            _ => "Diğer"
        };

        /// <summary>Açıklama alanından kalem adı: "Reaktif - Ekim" → "Reaktif".</summary>
        private static string KalemAd(string? aciklama)
        {
            if (string.IsNullOrWhiteSpace(aciklama)) return "Açıklamasız";
            var s = aciklama.Trim();
            var kes = s.IndexOfAny(new[] { '-', '–', '/', '(', ',' });
            if (kes > 2) s = s[..kes].Trim();
            if (s.Length > 40) s = s[..40] + "…";
            return TR.TextInfo.ToTitleCase(s.ToLower(TR));
        }
    }
}
