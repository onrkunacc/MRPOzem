using CRMOzem.Core.Enums;
using CRMOzem.Core.Models;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace CRMOzem.Business.Helpers
{
    /// <summary>
    /// Gelen faturayı tanımlarla satır satır karşılaştıran kurallar. Veritabanına dokunmaz.
    ///
    /// Eşleştirme: SAP sözleşme no → malzeme kodu → cihaz (seri no) → o ayda beklenen kalem.
    /// Bir kalem bir ayda en çok kendi miktarı kadar faturalanabilir; fazlası mükerrerdir,
    /// hiç gelmeyeni "Gelmedi" listesine düşer.
    /// </summary>
    public static class FaturaKontrolMotoru
    {
        private static readonly CultureInfo TR = CultureInfo.GetCultureInfo("tr-TR");
        /// <summary>TL yuvarlamasından doğan en büyük fark (birim başına, döviz).</summary>
        public const decimal Tolerans = 0.02m;

        public sealed class Kalem
        {
            public int KalemID, SozlesmeID, DosyaID;
            public string SapNo = "", SapAnahtar = "", DosyaAdi = "";
            public bool DosyaTaslak, Dogrulanmadi;
            public string MalzemeAnahtar = "";
            public string? MalzemeKodu;
            public string Tanim = "";
            public BedelTuru Bedel;
            public int? CihazID, HospitalID;
            public string? SeriNo, HastaneAdi;
            public decimal Miktar = 1, BirimTutar;
            public string ParaBirimi = "USD";
            public FaturaSikligi Siklik;
            public DateTime Bas;
            public DateTime? Bit;
        }

        public sealed class SozlesmeBilgi
        {
            public int SozlesmeID;
            public string SapNo = "";
            public string FaturaMusteriAnahtar = "";
            public string? FaturaMusteriNo;
            public int? VadeGun;
            public bool Dogrulanmadi;
            public string DosyaAdi = "";
            public int DosyaID;
        }

        public sealed class CihazBilgi
        {
            public int CihazID;
            public string SeriNo = "";
            public List<(DateTime Bas, DateTime? Bit, int HospitalID, string HastaneAdi, CihazMulkiyet Mulkiyet)> Yerler = new();
            public (DateTime Bas, DateTime? Bit, int HospitalID, string HastaneAdi, CihazMulkiyet Mulkiyet)? Yer(DateTime t)
            {
                foreach (var y in Yerler.OrderByDescending(y => y.Bas))
                    if (y.Bas <= t && (!y.Bit.HasValue || y.Bit.Value > t)) return y;
                return null;
            }
        }

        public sealed class Tanimlar
        {
            public List<Kalem> Kalemler = new();
            public Dictionary<string, SozlesmeBilgi> Sozlesmeler = new();
            public Dictionary<string, CihazBilgi> Cihazlar = new();
            /// <summary>Ship-to anahtarı → hastane.</summary>
            public Dictionary<string, (int? HospitalID, string? HastaneAdi)> Musteriler = new();
            public Dictionary<string, TedarikciMalzeme> Malzemeler = new();
        }

        public sealed class SatirSonuc
        {
            public GelenFaturaSatir Satir = null!;
            public Kalem? Kalem;
            public decimal? Doviz;          // satır tutarı, kalemin (yoksa USD) para biriminde
            public string DovizPb = "USD";
            public string? HastaneAdi;
            public CihazMulkiyet? Mulkiyet;
            public List<string> Farklar = new();
        }

        public sealed class FaturaSonucu
        {
            public GelenFatura Fatura = null!;
            public FaturaSonuc Sonuc;
            public SozlesmeBilgi? Sozlesme;
            public string? HastaneAdi;
            public List<string> Farklar = new();
            public List<SatirSonuc> Satirlar = new();
            /// <summary>Karar anındaki sonucun izi; sonradan değişirse karar düşer.</summary>
            public string Iz = "";
            public IEnumerable<string> TumFarklar => Farklar.Concat(Satirlar.SelectMany(s => s.Farklar));
        }

        public sealed class Gelmeyen
        {
            public Kalem Kalem = null!;
            public decimal EksikMiktar;
            public decimal Tutar;
        }

        public sealed class AySonucu
        {
            public List<FaturaSonucu> Faturalar = new();
            public List<Gelmeyen> Gelmeyenler = new();
        }

        public static decimal? DovizeCevir(decimal tutar, GelenFatura f, string hedef)
        {
            if (f.ParaBirimi == hedef) return tutar;
            var hedefKur = hedef switch { "TRY" => 1m, "USD" => f.UsdKuru, "EUR" => f.EurKuru, _ => null };
            var belgeKur = f.ParaBirimi switch { "TRY" => 1m, "USD" => f.UsdKuru, "EUR" => f.EurKuru, _ => null };
            if (hedefKur is not > 0 || belgeKur is not > 0) return null;
            return Math.Round(tutar * belgeKur.Value / hedefKur.Value, 2);
        }

        public static AySonucu Calistir(DateTime ay, IReadOnlyCollection<GelenFatura> faturalar, Tanimlar t)
        {
            ay = FaturaPlani.AyBasi(ay);
            var sonuc = new AySonucu();
            var kullanilan = new Dictionary<int, (decimal Miktar, string FaturaNo)>();
            var kalemS = t.Kalemler.ToLookup(k => k.SapAnahtar);
            var kalemM = t.Kalemler.ToLookup(k => k.MalzemeAnahtar);

            // Aynı gün kesilen faturalar aynı kuru taşır; çoğunluktan ayrılan işaretlenir
            var gunKuru = faturalar.Where(f => f.UsdKuru > 0)
                .GroupBy(f => f.FaturaTarihi.Date)
                .Where(g => g.Count() >= 3)
                .ToDictionary(g => g.Key, g => g.GroupBy(f => f.UsdKuru!.Value).OrderByDescending(x => x.Count()).First().Key);

            foreach (var f in faturalar.OrderBy(f => f.FaturaTarihi).ThenBy(f => f.FaturaNo, StringComparer.Ordinal))
            {
                var fs = new FaturaSonucu { Fatura = f };
                sonuc.Faturalar.Add(fs);
                t.Musteriler.TryGetValue(f.MusteriAnahtar, out var musteri);
                fs.HastaneAdi = musteri.HastaneAdi;

                if (f.SapAnahtar.Length == 0 || !t.Sozlesmeler.TryGetValue(f.SapAnahtar, out var soz))
                {
                    fs.Sonuc = FaturaSonuc.Tanimsiz;
                    fs.Farklar.Add(f.SapAnahtar.Length == 0
                        ? "Faturada SAP sözleşme numarası yok."
                        : $"SAP {f.SapSozlesmeNo} sözleşmesi tanımlı değil.");
                    foreach (var l in f.Satirlar.OrderBy(l => l.SatirNo))
                        fs.Satirlar.Add(new SatirSonuc { Satir = l, Doviz = DovizeCevir(l.Tutar, f, "USD") });
                    fs.Iz = IzHesapla(fs);
                    continue;
                }
                fs.Sozlesme = soz;

                // ── Fatura başlığı ──
                var iade = string.Equals(f.Tip, "IADE", StringComparison.OrdinalIgnoreCase);
                if (iade) fs.Farklar.Add("İade faturası: beklenen bedellerle eşleştirilmedi, elle değerlendirin.");

                if (soz.FaturaMusteriAnahtar.Length > 0)
                {
                    if (soz.FaturaMusteriAnahtar != f.MusteriAnahtar)
                        fs.Farklar.Add($"Ship-to farklı: bu sözleşme {soz.FaturaMusteriNo} numarasına kesilmeli, faturada {f.MusteriNo ?? "yok"}{(f.MusteriAd == null ? "" : " (" + f.MusteriAd + ")")}.");
                }
                else if (f.MusteriAnahtar.Length == 0) fs.Farklar.Add("Faturada Ship-to numarası yok.");
                else if (!musteri.HospitalID.HasValue) fs.Farklar.Add($"Ship-to {f.MusteriNo} bir hastaneye bağlı değil.");

                if (soz.VadeGun.HasValue && f.VadeGun.HasValue && soz.VadeGun != f.VadeGun)
                    fs.Farklar.Add($"Vade farklı: beklenen {soz.VadeGun} gün, faturada {f.VadeGun} gün.");
                if (f.UsdKuru > 0 && gunKuru.TryGetValue(f.FaturaTarihi.Date, out var gk) && gk != f.UsdKuru)
                    fs.Farklar.Add($"USD kuru aynı gün kesilen diğer faturalardan farklı: {f.UsdKuru:0.0000##} (diğerleri {gk:0.0000##}).");
                var satirTop = f.Satirlar.Sum(l => l.Tutar);
                if (Math.Abs(satirTop - f.KdvHaric) > 0.05m)
                    fs.Farklar.Add($"Satır toplamı fatura toplamını tutmuyor: satırlar {satirTop.ToString("N2", TR)}, fatura {f.KdvHaric.ToString("N2", TR)} {f.ParaBirimi}.");

                // ── Satırlar ──
                foreach (var l in f.Satirlar.OrderBy(l => l.SatirNo))
                    fs.Satirlar.Add(SatirKontrol(l, f, soz, musteri.HospitalID, musteri.HastaneAdi, iade, ay, t, kalemS, kalemM, kullanilan));

                fs.Sonuc = fs.TumFarklar.Any() ? FaturaSonuc.Farkli : FaturaSonuc.Uyuyor;
                fs.Iz = IzHesapla(fs);
            }

            // ── Beklenip gelmeyenler ──
            foreach (var k in t.Kalemler.Where(k => !k.DosyaTaslak && k.BirimTutar > 0))
            {
                if (!FaturaPlani.Donemler(k.Bas, k.Bit, k.Siklik, ay, ay).Any()) continue;
                var eksik = k.Miktar - (kullanilan.TryGetValue(k.KalemID, out var u) ? u.Miktar : 0m);
                if (eksik <= 0) continue;
                sonuc.Gelmeyenler.Add(new Gelmeyen { Kalem = k, EksikMiktar = eksik, Tutar = Math.Round(eksik * k.BirimTutar, 2) });
            }
            return sonuc;
        }

        private static SatirSonuc SatirKontrol(GelenFaturaSatir l, GelenFatura f, SozlesmeBilgi soz, int? musteriHastane, string? musteriHastaneAdi, bool iade,
            DateTime ay, Tanimlar t, ILookup<string, Kalem> kalemS, ILookup<string, Kalem> kalemM, Dictionary<int, (decimal Miktar, string FaturaNo)> kullanilan)
        {
            var s = new SatirSonuc { Satir = l };
            var ad = string.IsNullOrEmpty(l.SeriNo) ? l.MalzemeKodu ?? l.Tanim ?? $"Satır {l.SatirNo}" : l.SeriNo;
            t.Malzemeler.TryGetValue(l.MalzemeAnahtar, out var mal);
            CihazBilgi? cihaz = null;
            if (l.SeriAnahtar.Length > 0) t.Cihazlar.TryGetValue(l.SeriAnahtar, out cihaz);

            // Kalem: aynı sözleşme + malzeme; cihaza bağlı kalem önce, sonra bu ay geçerli olan
            var adaylar = kalemS[f.SapAnahtar].Where(k => k.MalzemeAnahtar == l.MalzemeAnahtar
                                                       && (k.CihazID == null || (cihaz != null && k.CihazID == cihaz.CihazID))).ToList();
            bool BuAy(Kalem k) => FaturaPlani.Donemler(k.Bas, k.Bit, k.Siklik, ay, ay).Any();
            decimal Kalan(Kalem k) => k.Miktar - (kullanilan.TryGetValue(k.KalemID, out var u) ? u.Miktar : 0m);
            var kalem = adaylar
                .OrderBy(k => BuAy(k) ? 0 : 1)
                .ThenBy(k => k.CihazID.HasValue ? 0 : 1)
                .ThenBy(k => Kalan(k) > 0 ? 0 : 1)
                .ThenByDescending(k => k.Bas)
                .FirstOrDefault();
            s.Kalem = kalem;
            s.DovizPb = kalem?.ParaBirimi ?? "USD";
            s.Doviz = DovizeCevir(l.Tutar, f, s.DovizPb);

            // Cihaz
            var yazilim = (kalem?.Bedel ?? mal?.BedelTuru ?? UblFaturaOkuyucu.BedelTahmin(l.Tanim)) == BedelTuru.Yazilim;
            var yer = cihaz?.Yer(f.FaturaTarihi.Date);
            s.HastaneAdi = yer?.HastaneAdi ?? kalem?.HastaneAdi;
            s.Mulkiyet = yer?.Mulkiyet;
            if (!yazilim && l.SeriAnahtar.Length > 0)
            {
                if (cihaz == null) s.Farklar.Add($"{ad}: bu seri numarası cihaz listemizde yok.");
                else if (yer == null) s.Farklar.Add($"{ad}: cihaz fatura tarihinde hiçbir hastanede görünmüyor.");
                else if (soz.FaturaMusteriAnahtar.Length == 0 && musteriHastane.HasValue && yer.Value.HospitalID != musteriHastane)
                    s.Farklar.Add($"{ad}: cihaz {yer.Value.HastaneAdi} kaydında, fatura {musteriHastaneAdi} için kesilmiş.");
            }

            if (iade) return s;

            // Bedel bekleniyor mu
            if (kalem == null)
            {
                var baska = kalemM[l.MalzemeAnahtar].FirstOrDefault(k => k.SapAnahtar != f.SapAnahtar && cihaz != null && k.CihazID == cihaz.CihazID);
                if (baska != null) s.Farklar.Add($"{ad}: bu bedel SAP {baska.SapNo} sözleşmesinde tanımlı, faturada SAP {f.SapSozlesmeNo}.");
                else if (cihaz != null || l.SeriAnahtar.Length == 0 || yazilim)
                    s.Farklar.Add($"{ad}: beklenmeyen bedel, sözleşmede {l.MalzemeKodu} {l.Tanim} yok{(yer?.Mulkiyet == CihazMulkiyet.Satis ? " (cihaz satın alınmış, SOLD)" : "")}.");
                KdvKontrol(l, mal, ad, s);
                return s;
            }

            if (!BuAy(kalem))
            {
                if (kalem.Bit.HasValue && FaturaPlani.AyBasi(kalem.Bit.Value) < ay) s.Farklar.Add($"{ad}: bedel süresi {kalem.Bit.Value:dd.MM.yyyy} tarihinde bitmiş.");
                else if (FaturaPlani.AyBasi(kalem.Bas) > ay) s.Farklar.Add($"{ad}: bedel {kalem.Bas:dd.MM.yyyy} tarihinde başlıyor.");
                else if (kalem.Siklik == FaturaSikligi.TekSefer) s.Farklar.Add($"{ad}: tek seferlik bedel, {kalem.Bas.ToString("MMMM yyyy", TR)} için tanımlı.");
                else s.Farklar.Add($"{ad}: bu ay beklenmiyordu ({CihazTakipAdlar.Ad(kalem.Siklik).ToLower(TR)} kesiliyor).");
            }

            // Mükerrer
            kullanilan.TryGetValue(kalem.KalemID, out var onceki);
            if (onceki.Miktar + l.Miktar > kalem.Miktar)
            {
                if (onceki.Miktar > 0) s.Farklar.Add($"{ad}: mükerrer, aynı bedel bu ay {(onceki.FaturaNo == f.FaturaNo ? "bu faturada" : onceki.FaturaNo + " numaralı faturada")} zaten kesilmiş.");
                else s.Farklar.Add($"{ad}: miktar fazla, beklenen {kalem.Miktar.ToString("0.##", TR)}, kesilen {l.Miktar.ToString("0.##", TR)}.");
            }
            kullanilan[kalem.KalemID] = (onceki.Miktar + l.Miktar, onceki.FaturaNo ?? f.FaturaNo);

            // Fiyat
            if (!s.Doviz.HasValue) s.Farklar.Add($"{ad}: faturada {kalem.ParaBirimi} kuru yok, fiyat karşılaştırılamadı.");
            else
            {
                var birim = l.Miktar == 0 ? s.Doviz.Value : s.Doviz.Value / l.Miktar;
                if (Math.Abs(birim - kalem.BirimTutar) > Tolerans)
                    s.Farklar.Add($"{ad}: fiyat farklı, beklenen {kalem.BirimTutar.ToString("#,0.00", TR)}, kesilen {birim.ToString("#,0.00", TR)} {kalem.ParaBirimi} ({(birim > kalem.BirimTutar ? "+" : "")}{(birim - kalem.BirimTutar).ToString("#,0.00", TR)}).");
            }
            KdvKontrol(l, mal, ad, s);
            return s;
        }

        private static void KdvKontrol(GelenFaturaSatir l, TedarikciMalzeme? mal, string ad, SatirSonuc s)
        {
            if (mal?.KdvOrani != null && l.KdvOrani.HasValue && mal.KdvOrani != l.KdvOrani)
                s.Farklar.Add($"{ad}: KDV farklı, {l.MalzemeKodu} için beklenen %{mal.KdvOrani.Value.ToString("0.##", TR)}, faturada %{l.KdvOrani.Value.ToString("0.##", TR)}.");
        }

        private static string IzHesapla(FaturaSonucu f)
        {
            var metin = (int)f.Sonuc + "|" + string.Join("|", f.TumFarklar);
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(metin)))[..32];
        }
    }
}
