using ClosedXML.Excel;
using CRMOzem.Business.Helpers;
using CRMOzem.Business.Interfaces;
using CRMOzem.Core.Models;
using CRMOzem.Core.ViewModels;
using CRMOzem.DataAccess.Context;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace CRMOzem.Business.Services
{
    public class KotaGiderService : IKotaGiderService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITcmbKurService _kur;
        private static readonly CultureInfo TR = CultureInfo.GetCultureInfo("tr-TR");

        public KotaGiderService(ApplicationDbContext db, ITcmbKurService kur)
        {
            _db = db;
            _kur = kur;
        }

        public static string DonemAdi(int yil, int ay) =>
            TR.TextInfo.ToTitleCase(new DateTime(yil, Math.Clamp(ay, 1, 12), 1).ToString("MMMM yyyy", TR));

        // ═══════════════════════════════════════════════════════════
        //  Ana ekran
        // ═══════════════════════════════════════════════════════════

        public async Task<KotaGiderIndexVm> IndexAsync(int? kotaId, CancellationToken ct = default)
        {
            var proformaSay = await _db.KotaProformaKalemleri.AsNoTracking()
                .GroupBy(k => k.KotaID).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N, ct);
            var hesapSay = await _db.KotaGiderHesaplari.AsNoTracking()
                .GroupBy(k => k.KotaID).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N, ct);

            var vm = new KotaGiderIndexVm
            {
                Kotalar = (await _db.Kotalar.AsNoTracking().OrderBy(k => k.Durum == Core.Enums.KotaDurum.Aktif ? 0 : 1).ThenBy(k => k.Durum).ThenBy(k => k.IsAdi).ToListAsync(ct))
                    .Select(k => new KotaGiderKotaVm
                    {
                        KotaID = k.KotaID,
                        KotaKodu = k.KotaKodu,
                        IsAdi = k.IsAdi,
                        Bolge = k.Bolge,
                        Durum = k.Durum,
                        ProformaKalemSayisi = proformaSay.GetValueOrDefault(k.KotaID),
                        HesapSayisi = hesapSay.GetValueOrDefault(k.KotaID)
                    }).ToList()
            };

            var kur = await _kur.GetGuncelKurAsync(ct);
            vm.GuncelKur = kur?.UsdSatis;
            vm.GuncelKurTarihi = kur?.Tarih;

            if (kotaId == null) return vm;
            vm.Secili = vm.Kotalar.FirstOrDefault(k => k.KotaID == kotaId);
            if (vm.Secili == null) return vm;

            var kalemler = _db.KotaProformaKalemleri.AsNoTracking().Where(k => k.KotaID == kotaId);
            if (vm.Secili.ProformaKalemSayisi > 0)
            {
                vm.ProformaSonGuncelleme = await kalemler.MaxAsync(k => k.GuncellemeTarihi ?? k.OlusturmaTarihi, ct);
            }

            var hesaplar = await _db.KotaGiderHesaplari.AsNoTracking()
                .Where(h => h.KotaID == kotaId)
                .OrderByDescending(h => h.Yil).ThenByDescending(h => h.Ay).ThenByDescending(h => h.KotaGiderHesapID)
                .ToListAsync(ct);
            vm.Hesaplar = hesaplar.Select(Ozet).ToList();
            // Önceki hesaba göre fark (liste yeniden eskiye)
            for (var i = 0; i < vm.Hesaplar.Count - 1; i++)
                vm.Hesaplar[i].OncekiFarkUsd = vm.Hesaplar[i].ToplamUsd - vm.Hesaplar[i + 1].ToplamUsd;
            return vm;
        }

        private static KotaGiderHesapOzetVm Ozet(KotaGiderHesap h) => new()
        {
            KotaGiderHesapID = h.KotaGiderHesapID,
            Yil = h.Yil,
            Ay = h.Ay,
            DonemAd = DonemAdi(h.Yil, h.Ay),
            ToplamUsd = h.ToplamUsd,
            ToplamTl = h.ToplamTl,
            Kur = h.Kur,
            KalemSayisi = h.KalemSayisi,
            EslesmeyenSayisi = h.EslesmeyenSayisi,
            ElleSayisi = h.ElleSayisi,
            StokDosyaAdi = h.StokDosyaAdi,
            OlusturmaTarihi = h.GuncellemeTarihi ?? h.OlusturmaTarihi,
            OlusturanAd = h.OlusturanAd
        };

        public async Task<KotaGiderKotaVm?> KotaAsync(int kotaId, CancellationToken ct = default)
        {
            var k = await _db.Kotalar.AsNoTracking().FirstOrDefaultAsync(x => x.KotaID == kotaId, ct);
            if (k == null) return null;
            return new KotaGiderKotaVm
            {
                KotaID = k.KotaID,
                KotaKodu = k.KotaKodu,
                IsAdi = k.IsAdi,
                Bolge = k.Bolge,
                Durum = k.Durum,
                ProformaKalemSayisi = await _db.KotaProformaKalemleri.CountAsync(x => x.KotaID == kotaId, ct),
                HesapSayisi = await _db.KotaGiderHesaplari.CountAsync(x => x.KotaID == kotaId, ct)
            };
        }

        // ═══════════════════════════════════════════════════════════
        //  Proforma fiyat listesi
        // ═══════════════════════════════════════════════════════════

        public KotaExcelOkuma ProformaOku(Stream dosya, string dosyaAdi) =>
            KotaExcelOkuyucu.Oku(dosya, dosyaAdi, KotaExcelOkuyucu.Tur.Proforma);

        public async Task<KotaProformaVm?> ProformaAsync(int kotaId, CancellationToken ct = default)
        {
            var kota = await KotaAsync(kotaId, ct);
            if (kota == null) return null;
            return new KotaProformaVm
            {
                Kota = kota,
                Kalemler = await _db.KotaProformaKalemleri.AsNoTracking().Where(k => k.KotaID == kotaId)
                    .OrderBy(k => k.Sira).ThenBy(k => k.RefNo).ToListAsync(ct),
                SonDegisimler = await _db.KotaFiyatDegisimleri.AsNoTracking().Where(d => d.KotaID == kotaId)
                    .OrderByDescending(d => d.Tarih).ThenByDescending(d => d.KotaFiyatDegisimID).Take(30).ToListAsync(ct)
            };
        }

        public async Task<ProformaOnizlemeVm> ProformaOnizleAsync(int kotaId, KotaExcelOkuma okuma, CancellationToken ct = default)
        {
            var mevcut = await _db.KotaProformaKalemleri.AsNoTracking().Where(k => k.KotaID == kotaId).ToListAsync(ct);
            var mevcutD = mevcut.ToDictionary(k => k.RefAnahtar);
            var vm = new ProformaOnizlemeVm
            {
                Kota = (await KotaAsync(kotaId, ct))!,
                DosyaAdi = okuma.DosyaAdi,
                KolonOzeti = okuma.KolonOzeti,
                Uyarilar = okuma.Uyarilar,
                IlkYukleme = mevcut.Count == 0,
                VeriJson = System.Text.Json.JsonSerializer.Serialize(okuma.Satirlar)
            };
            foreach (var s in okuma.Satirlar)
            {
                mevcutD.TryGetValue(s.RefAnahtar, out var m);
                vm.Satirlar.Add(new ProformaKarsilastirmaSatir
                {
                    RefNo = s.RefNo ?? s.RefAnahtar,
                    UrunAdi = s.UrunAdi ?? m?.UrunAdi,
                    EskiFiyat = m?.BirimFiyatUsd,
                    YeniFiyat = s.Deger,
                    Durum = m == null ? ProformaKarsilastirmaDurum.Yeni
                          : m.BirimFiyatUsd != s.Deger ? ProformaKarsilastirmaDurum.Degisti
                          : ProformaKarsilastirmaDurum.Ayni
                });
            }
            var yeniAnahtarlar = okuma.Satirlar.Select(s => s.RefAnahtar).ToHashSet();
            foreach (var m in mevcut.Where(m => !yeniAnahtarlar.Contains(m.RefAnahtar)).OrderBy(m => m.RefNo))
                vm.Satirlar.Add(new ProformaKarsilastirmaSatir
                {
                    RefNo = m.RefNo,
                    UrunAdi = m.UrunAdi,
                    EskiFiyat = m.BirimFiyatUsd,
                    YeniFiyat = null,
                    Durum = ProformaKarsilastirmaDurum.Cikacak
                });

            // Önce değişenler, sonra yeniler, sonra çıkacaklar, en son aynılar
            int Sira(string d) => d switch { ProformaKarsilastirmaDurum.Degisti => 0, ProformaKarsilastirmaDurum.Yeni => 1, ProformaKarsilastirmaDurum.Cikacak => 2, _ => 3 };
            vm.Satirlar = vm.Satirlar.OrderBy(s => Sira(s.Durum)).ToList();
            return vm;
        }

        public async Task<ProformaKaydetSonuc> ProformaKaydetAsync(int kotaId, List<KotaExcelSatir> satirlar, bool listedeOlmayanlariSil,
            string? kullanici, CancellationToken ct = default)
        {
            var sonuc = new ProformaKaydetSonuc();
            var simdi = DateTime.Now;
            var mevcut = await _db.KotaProformaKalemleri.Where(k => k.KotaID == kotaId).ToListAsync(ct);
            var mevcutD = mevcut.ToDictionary(k => k.RefAnahtar);
            var sira = 0;

            foreach (var s in satirlar.Where(s => !string.IsNullOrWhiteSpace(s.RefAnahtar)))
            {
                sira++;
                if (mevcutD.TryGetValue(s.RefAnahtar, out var m))
                {
                    m.Sira = sira;
                    if (!string.IsNullOrWhiteSpace(s.UrunAdi)) m.UrunAdi = s.UrunAdi;
                    if (!string.IsNullOrWhiteSpace(s.RefNo)) m.RefNo = s.RefNo!;
                    if (m.BirimFiyatUsd != s.Deger)
                    {
                        _db.KotaFiyatDegisimleri.Add(Degisim(kotaId, m.RefNo, m.UrunAdi, m.BirimFiyatUsd, s.Deger, KotaFiyatDegisimTuru.Guncellendi, "Excel", kullanici, simdi));
                        m.BirimFiyatUsd = s.Deger;
                        m.GuncellemeTarihi = simdi;
                        m.GuncelleyenAd = kullanici;
                        sonuc.Guncellenen++;
                    }
                    else sonuc.Ayni++;
                    mevcutD.Remove(s.RefAnahtar);
                }
                else
                {
                    var yeni = new KotaProformaKalem
                    {
                        KotaID = kotaId,
                        RefNo = s.RefNo ?? s.RefAnahtar,
                        RefAnahtar = s.RefAnahtar,
                        UrunAdi = s.UrunAdi,
                        BirimFiyatUsd = s.Deger,
                        Sira = sira,
                        OlusturmaTarihi = simdi,
                        GuncelleyenAd = kullanici
                    };
                    _db.KotaProformaKalemleri.Add(yeni);
                    // İlk yüklemede her satır için "eklendi" kaydı tutmaya gerek yok; sonradan eklenenler kayda girer
                    if (mevcut.Count > 0)
                        _db.KotaFiyatDegisimleri.Add(Degisim(kotaId, yeni.RefNo, yeni.UrunAdi, null, s.Deger, KotaFiyatDegisimTuru.Eklendi, "Excel", kullanici, simdi));
                    sonuc.Eklenen++;
                }
            }

            if (listedeOlmayanlariSil)
            {
                foreach (var m in mevcutD.Values)
                {
                    _db.KotaFiyatDegisimleri.Add(Degisim(kotaId, m.RefNo, m.UrunAdi, m.BirimFiyatUsd, null, KotaFiyatDegisimTuru.Silindi, "Excel", kullanici, simdi));
                    _db.KotaProformaKalemleri.Remove(m);
                    sonuc.Silinen++;
                }
            }

            await _db.SaveChangesAsync(ct);
            return sonuc;
        }

        public async Task<string?> ProformaKalemKaydetAsync(int kotaId, int? kalemId, string refNo, string? urunAdi, decimal birimFiyatUsd,
            string? kullanici, CancellationToken ct = default)
        {
            refNo = (refNo ?? "").Trim();
            var anahtar = ReferansKodu.Normalize(refNo);
            if (anahtar.Length == 0) return "Ref numarası boş olamaz.";
            if (birimFiyatUsd < 0) return "Birim fiyat eksi olamaz.";
            birimFiyatUsd = Math.Round(birimFiyatUsd, 4);
            var simdi = DateTime.Now;

            var cakisan = await _db.KotaProformaKalemleri.FirstOrDefaultAsync(k => k.KotaID == kotaId && k.RefAnahtar == anahtar && k.KotaProformaKalemID != (kalemId ?? 0), ct);
            if (cakisan != null) return $"{cakisan.RefNo} bu listede zaten var.";

            if (kalemId is > 0)
            {
                var k = await _db.KotaProformaKalemleri.FirstOrDefaultAsync(x => x.KotaProformaKalemID == kalemId && x.KotaID == kotaId, ct);
                if (k == null) return "Kalem bulunamadı.";
                if (k.BirimFiyatUsd != birimFiyatUsd)
                    _db.KotaFiyatDegisimleri.Add(Degisim(kotaId, refNo, urunAdi ?? k.UrunAdi, k.BirimFiyatUsd, birimFiyatUsd, KotaFiyatDegisimTuru.Guncellendi, "Elle", kullanici, simdi));
                k.RefNo = refNo; k.RefAnahtar = anahtar; k.UrunAdi = string.IsNullOrWhiteSpace(urunAdi) ? null : urunAdi.Trim();
                k.BirimFiyatUsd = birimFiyatUsd; k.GuncellemeTarihi = simdi; k.GuncelleyenAd = kullanici;
            }
            else
            {
                var sira = (await _db.KotaProformaKalemleri.Where(x => x.KotaID == kotaId).MaxAsync(x => (int?)x.Sira, ct) ?? 0) + 1;
                _db.KotaProformaKalemleri.Add(new KotaProformaKalem
                {
                    KotaID = kotaId,
                    RefNo = refNo,
                    RefAnahtar = anahtar,
                    UrunAdi = string.IsNullOrWhiteSpace(urunAdi) ? null : urunAdi.Trim(),
                    BirimFiyatUsd = birimFiyatUsd,
                    Sira = sira,
                    OlusturmaTarihi = simdi,
                    GuncelleyenAd = kullanici
                });
                _db.KotaFiyatDegisimleri.Add(Degisim(kotaId, refNo, urunAdi, null, birimFiyatUsd, KotaFiyatDegisimTuru.Eklendi, "Elle", kullanici, simdi));
            }
            await _db.SaveChangesAsync(ct);
            return null;
        }

        public async Task ProformaKalemSilAsync(int kotaId, int kalemId, string? kullanici, CancellationToken ct = default)
        {
            var k = await _db.KotaProformaKalemleri.FirstOrDefaultAsync(x => x.KotaProformaKalemID == kalemId && x.KotaID == kotaId, ct);
            if (k == null) return;
            _db.KotaFiyatDegisimleri.Add(Degisim(kotaId, k.RefNo, k.UrunAdi, k.BirimFiyatUsd, null, KotaFiyatDegisimTuru.Silindi, "Elle", kullanici, DateTime.Now));
            _db.KotaProformaKalemleri.Remove(k);
            await _db.SaveChangesAsync(ct);
        }

        public async Task<byte[]?> ProformaExcelAsync(int kotaId, CancellationToken ct = default)
        {
            var vm = await ProformaAsync(kotaId, ct);
            if (vm == null) return null;
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Proforma");
            ws.Cell(1, 1).Value = "Ref Numarası"; ws.Cell(1, 2).Value = "Ürün Adı"; ws.Cell(1, 3).Value = "Birim Fiyat (USD)";
            ws.Range(1, 1, 1, 3).Style.Font.Bold = true;
            ws.Range(1, 1, 1, 3).Style.Fill.BackgroundColor = XLColor.FromHtml("#E8EEF3");
            var r = 2;
            foreach (var k in vm.Kalemler)
            {
                ws.Cell(r, 1).Value = k.RefNo; ws.Cell(r, 2).Value = k.UrunAdi; ws.Cell(r, 3).Value = k.BirimFiyatUsd;
                r++;
            }
            ws.Column(3).Style.NumberFormat.Format = "#,##0.00##";
            ws.Columns().AdjustToContents();
            using var ms = new MemoryStream(); wb.SaveAs(ms); return ms.ToArray();
        }

        private static KotaFiyatDegisim Degisim(int kotaId, string refNo, string? ad, decimal? eski, decimal? yeni, string tur, string kaynak, string? kullanici, DateTime t) => new()
        {
            KotaID = kotaId,
            RefNo = refNo.Length > 60 ? refNo[..60] : refNo,
            UrunAdi = ad,
            EskiFiyatUsd = eski,
            YeniFiyatUsd = yeni,
            Tur = tur,
            Kaynak = kaynak,
            KullaniciAd = kullanici,
            Tarih = t
        };

        // ═══════════════════════════════════════════════════════════
        //  Hesap
        // ═══════════════════════════════════════════════════════════

        public KotaExcelOkuma StokOku(Stream dosya, string dosyaAdi) =>
            KotaExcelOkuyucu.Oku(dosya, dosyaAdi, KotaExcelOkuyucu.Tur.Stok);

        public DateTime VarsayilanKurTarihi(int yil, int ay)
        {
            var bugun = DateTime.Today;
            var ayBasi = new DateTime(yil, ay, 1);
            if (ayBasi.Year > bugun.Year || (ayBasi.Year == bugun.Year && ayBasi.Month >= bugun.Month)) return bugun;
            return ayBasi.AddMonths(1).AddDays(-1);
        }

        public async Task<(decimal? Kur, DateTime? Tarih)> KurAsync(DateTime tarih, CancellationToken ct = default)
        {
            try
            {
                var k = tarih.Date >= DateTime.Today ? await _kur.GetGuncelKurAsync(ct) : await _kur.GetKurAsync(tarih, ct);
                return (k?.UsdSatis, k?.Tarih);
            }
            catch
            {
                return (null, null);
            }
        }

        public async Task<KotaGiderHesap> HesaplaAsync(int kotaId, int yil, int ay, KotaExcelOkuma stok, string? kullanici, CancellationToken ct = default)
        {
            var proforma = await _db.KotaProformaKalemleri.AsNoTracking().Where(k => k.KotaID == kotaId).ToListAsync(ct);
            var refD = proforma.GroupBy(p => p.RefAnahtar).ToDictionary(g => g.Key, g => g.First());
            // İsimle yedek eşleşme yalnızca adı tek olan ürünlerde
            var adD = proforma.Where(p => !string.IsNullOrWhiteSpace(p.UrunAdi))
                .GroupBy(p => ReferansKodu.AdNormalize(p.UrunAdi))
                .Where(g => g.Key.Length > 3 && g.Count() == 1)
                .ToDictionary(g => g.Key, g => g.First());

            var (kur, kurTarihi) = await KurAsync(VarsayilanKurTarihi(yil, ay), ct);

            var hesap = new KotaGiderHesap
            {
                KotaID = kotaId,
                Yil = yil,
                Ay = ay,
                StokDosyaAdi = stok.DosyaAdi,
                Kur = kur ?? 0,
                KurTarihi = kurTarihi,
                KurElle = false,
                OlusturanAd = kullanici,
                OlusturmaTarihi = DateTime.Now
            };

            var sira = 0;
            foreach (var s in stok.Satirlar)
            {
                KotaProformaKalem? p = null;
                var eslesme = KotaEslesme.Yok;
                if (s.RefAnahtar.Length > 0 && refD.TryGetValue(s.RefAnahtar, out p)) eslesme = KotaEslesme.Ref;
                else if (adD.TryGetValue(ReferansKodu.AdNormalize(s.UrunAdi), out p)) eslesme = KotaEslesme.Ad;

                hesap.Kalemler.Add(new KotaGiderHesapKalem
                {
                    RefNo = s.RefNo ?? p?.RefNo,
                    RefAnahtar = s.RefAnahtar.Length > 0 ? s.RefAnahtar : p?.RefAnahtar,
                    UrunAdi = s.UrunAdi ?? p?.UrunAdi,
                    Adet = s.Deger,
                    ProformaFiyatUsd = p?.BirimFiyatUsd,
                    BirimFiyatUsd = p?.BirimFiyatUsd,
                    Eslesme = eslesme,
                    Sira = ++sira
                });
            }
            Topla(hesap);
            _db.KotaGiderHesaplari.Add(hesap);
            await _db.SaveChangesAsync(ct);
            return hesap;
        }

        private static void Topla(KotaGiderHesap h)
        {
            foreach (var k in h.Kalemler)
                k.TutarUsd = k.BirimFiyatUsd.HasValue ? Math.Round(k.Adet * k.BirimFiyatUsd.Value, 2) : 0;
            h.ToplamUsd = h.Kalemler.Sum(k => k.TutarUsd);
            h.ToplamTl = Math.Round(h.ToplamUsd * h.Kur, 2);
            h.KalemSayisi = h.Kalemler.Count;
            h.EslesmeyenSayisi = h.Kalemler.Count(k => k.Eslesme == KotaEslesme.Yok && !k.ElleGirildi);
            h.ElleSayisi = h.Kalemler.Count(k => k.ElleGirildi);
        }

        public async Task<KotaGiderHesapVm?> HesapAsync(int hesapId, CancellationToken ct = default)
        {
            var h = await _db.KotaGiderHesaplari.AsNoTracking().Include(x => x.Kalemler)
                .FirstOrDefaultAsync(x => x.KotaGiderHesapID == hesapId, ct);
            if (h == null) return null;
            h.Kalemler = h.Kalemler
                .OrderBy(k => k.Eslesme == KotaEslesme.Yok && !k.ElleGirildi ? 0 : 1)  // eşleşmeyenler en üstte
                .ThenBy(k => k.Sira).ToList();

            var onceki = await _db.KotaGiderHesaplari.AsNoTracking()
                .Where(x => x.KotaID == h.KotaID && x.KotaGiderHesapID != h.KotaGiderHesapID
                         && (x.Yil < h.Yil || (x.Yil == h.Yil && x.Ay < h.Ay)))
                .OrderByDescending(x => x.Yil).ThenByDescending(x => x.Ay).ThenByDescending(x => x.KotaGiderHesapID)
                .FirstOrDefaultAsync(ct);

            return new KotaGiderHesapVm
            {
                Hesap = h,
                Kota = (await KotaAsync(h.KotaID, ct))!,
                DonemAd = DonemAdi(h.Yil, h.Ay),
                Onceki = onceki == null ? null : Ozet(onceki)
            };
        }

        public async Task<string?> HesapGuncelleAsync(int hesapId, List<KotaGiderKalemFiyat> fiyatlar, decimal? elleKur, DateTime? kurTarihi,
            bool elleFiyatlariProformayaIsle, string? aciklama, string? kullanici, CancellationToken ct = default)
        {
            var h = await _db.KotaGiderHesaplari.Include(x => x.Kalemler).FirstOrDefaultAsync(x => x.KotaGiderHesapID == hesapId, ct);
            if (h == null) return "Hesap bulunamadı.";

            var fD = fiyatlar.GroupBy(f => f.Id).ToDictionary(g => g.Key, g => g.Last().Fiyat);
            foreach (var k in h.Kalemler)
            {
                if (!fD.TryGetValue(k.KotaGiderHesapKalemID, out var f)) continue;
                if (f is < 0) return $"{k.RefNo}: birim fiyat eksi olamaz.";
                f = f.HasValue ? Math.Round(f.Value, 4) : null;
                k.BirimFiyatUsd = f;
                k.ElleGirildi = f.HasValue && f != k.ProformaFiyatUsd;
            }

            // Kur
            if (elleKur is > 0)
            {
                h.Kur = Math.Round(elleKur.Value, 4);
                h.KurElle = true;
                h.KurTarihi = kurTarihi ?? h.KurTarihi;
            }
            else if (kurTarihi.HasValue && (h.KurElle || kurTarihi.Value.Date != h.KurTarihi?.Date || h.Kur <= 0))
            {
                var (kur, t) = await KurAsync(kurTarihi.Value, ct);
                if (kur == null) return $"{kurTarihi:dd.MM.yyyy} için TCMB kuru alınamadı. Kuru elle girebilirsiniz.";
                h.Kur = kur.Value; h.KurTarihi = t; h.KurElle = false;
            }

            h.Aciklama = string.IsNullOrWhiteSpace(aciklama) ? null : aciklama.Trim();
            h.GuncellemeTarihi = DateTime.Now;
            Topla(h);

            if (elleFiyatlariProformayaIsle)
            {
                var proforma = await _db.KotaProformaKalemleri.Where(p => p.KotaID == h.KotaID).ToListAsync(ct);
                var pD = proforma.ToDictionary(p => p.RefAnahtar);
                var simdi = DateTime.Now;
                var sira = proforma.Count == 0 ? 0 : proforma.Max(p => p.Sira);
                foreach (var k in h.Kalemler.Where(k => k.ElleGirildi && k.BirimFiyatUsd.HasValue && !string.IsNullOrEmpty(k.RefAnahtar)))
                {
                    if (pD.TryGetValue(k.RefAnahtar!, out var p))
                    {
                        if (p.BirimFiyatUsd == k.BirimFiyatUsd) continue;
                        _db.KotaFiyatDegisimleri.Add(Degisim(h.KotaID, p.RefNo, p.UrunAdi, p.BirimFiyatUsd, k.BirimFiyatUsd, KotaFiyatDegisimTuru.Guncellendi, "Hesaplama", kullanici, simdi));
                        p.BirimFiyatUsd = k.BirimFiyatUsd!.Value; p.GuncellemeTarihi = simdi; p.GuncelleyenAd = kullanici;
                    }
                    else
                    {
                        var yeni = new KotaProformaKalem
                        {
                            KotaID = h.KotaID,
                            RefNo = k.RefNo ?? k.RefAnahtar!,
                            RefAnahtar = k.RefAnahtar!,
                            UrunAdi = k.UrunAdi,
                            BirimFiyatUsd = k.BirimFiyatUsd!.Value,
                            Sira = ++sira,
                            OlusturmaTarihi = simdi,
                            GuncelleyenAd = kullanici
                        };
                        _db.KotaProformaKalemleri.Add(yeni);
                        pD[yeni.RefAnahtar] = yeni;
                        _db.KotaFiyatDegisimleri.Add(Degisim(h.KotaID, yeni.RefNo, yeni.UrunAdi, null, yeni.BirimFiyatUsd, KotaFiyatDegisimTuru.Eklendi, "Hesaplama", kullanici, simdi));
                    }
                    // Artık proforma fiyatı bu
                    k.ProformaFiyatUsd = k.BirimFiyatUsd;
                    k.ElleGirildi = false;
                    if (k.Eslesme == KotaEslesme.Yok) k.Eslesme = KotaEslesme.Ref;
                }
                Topla(h);
            }

            await _db.SaveChangesAsync(ct);
            return null;
        }

        public async Task<int?> HesapSilAsync(int hesapId, CancellationToken ct = default)
        {
            var h = await _db.KotaGiderHesaplari.FirstOrDefaultAsync(x => x.KotaGiderHesapID == hesapId, ct);
            if (h == null) return null;
            _db.KotaGiderHesaplari.Remove(h);   // kalemler cascade
            await _db.SaveChangesAsync(ct);
            return h.KotaID;
        }

        public async Task<(byte[] Dosya, string Ad)?> HesapExcelAsync(int hesapId, CancellationToken ct = default)
        {
            var vm = await HesapAsync(hesapId, ct);
            if (vm == null) return null;
            var h = vm.Hesap;

            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Gider Hesabı");
            ws.Cell(1, 1).Value = "Kota"; ws.Cell(1, 2).Value = vm.Kota.Gorunen;
            ws.Cell(2, 1).Value = "Dönem"; ws.Cell(2, 2).Value = vm.DonemAd;
            ws.Cell(3, 1).Value = "Kur (USD/TL)"; ws.Cell(3, 2).Value = h.Kur;
            ws.Cell(3, 3).Value = h.KurElle ? "elle girildi" : $"TCMB döviz satış · {h.KurTarihi:dd.MM.yyyy}";
            ws.Cell(4, 1).Value = "Stok dosyası"; ws.Cell(4, 2).Value = h.StokDosyaAdi;
            ws.Range(1, 1, 4, 1).Style.Font.Bold = true;

            var bas = 6;
            string[] basliklar = { "Ref Numarası", "Ürün Adı", "Adet", "Birim Fiyat (USD)", "Tutar (USD)", "Tutar (TL)", "Durum" };
            for (var i = 0; i < basliklar.Length; i++) ws.Cell(bas, i + 1).Value = basliklar[i];
            var b = ws.Range(bas, 1, bas, basliklar.Length);
            b.Style.Font.Bold = true; b.Style.Fill.BackgroundColor = XLColor.FromHtml("#E8EEF3");

            var r = bas + 1;
            foreach (var k in h.Kalemler.OrderBy(x => x.Sira))
            {
                ws.Cell(r, 1).Value = k.RefNo;
                ws.Cell(r, 2).Value = k.UrunAdi;
                ws.Cell(r, 3).Value = k.Adet;
                if (k.BirimFiyatUsd.HasValue) ws.Cell(r, 4).Value = k.BirimFiyatUsd.Value;
                ws.Cell(r, 5).FormulaA1 = $"=IF(D{r}=\"\",0,ROUND(C{r}*D{r},2))";
                ws.Cell(r, 6).FormulaA1 = $"=ROUND(E{r}*$B$3,2)";
                ws.Cell(r, 7).Value = k.ElleGirildi ? "Elle fiyat" : k.Eslesme switch
                {
                    KotaEslesme.Ref => "Eşleşti",
                    KotaEslesme.Ad => "Adla eşleşti",
                    _ => k.BirimFiyatUsd.HasValue ? "Elle fiyat" : "Proformada yok"
                };
                if (!k.BirimFiyatUsd.HasValue) ws.Range(r, 1, r, 7).Style.Fill.BackgroundColor = XLColor.FromHtml("#FDECEC");
                else if (k.ElleGirildi || k.Eslesme != KotaEslesme.Ref) ws.Range(r, 1, r, 7).Style.Fill.BackgroundColor = XLColor.FromHtml("#FFF6E0");
                r++;
            }
            ws.Cell(r, 2).Value = "DİP TOPLAM";
            ws.Cell(r, 3).FormulaA1 = $"=SUM(C{bas + 1}:C{r - 1})";
            ws.Cell(r, 5).FormulaA1 = $"=SUM(E{bas + 1}:E{r - 1})";
            ws.Cell(r, 6).FormulaA1 = $"=SUM(F{bas + 1}:F{r - 1})";
            var top = ws.Range(r, 1, r, 7);
            top.Style.Font.Bold = true; top.Style.Border.TopBorder = XLBorderStyleValues.Medium;

            ws.Column(3).Style.NumberFormat.Format = "#,##0.##";
            ws.Column(4).Style.NumberFormat.Format = "#,##0.00##";
            ws.Column(5).Style.NumberFormat.Format = "#,##0.00";
            ws.Column(6).Style.NumberFormat.Format = "#,##0.00";
            ws.Cell(3, 2).Style.NumberFormat.Format = "0.0000";
            ws.Columns().AdjustToContents();
            ws.Column(2).Width = Math.Min(ws.Column(2).Width, 60);
            ws.SheetView.FreezeRows(bas);

            using var ms = new MemoryStream(); wb.SaveAs(ms);
            var ad = $"gider-{(vm.Kota.KotaKodu ?? "kota" + vm.Kota.KotaID)}-{h.Yil}-{h.Ay:00}.xlsx";
            foreach (var c in Path.GetInvalidFileNameChars()) ad = ad.Replace(c, '-');
            return (ms.ToArray(), ad);
        }
    }
}
