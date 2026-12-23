using CRMOzem.Business.Interfaces;
using CRMOzem.Core.Enums;
using CRMOzem.Core.ViewModels;
using CRMOzem.DataAccess.Context;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CRMOzem.Business.Services
{
    public class SaglikRaporuService : ISaglikRaporuService
    {
        private readonly ApplicationDbContext _db;

        public SaglikRaporuService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<SaglikRaporuVm> UretAsync(CancellationToken ct)
        {
            var vm = new SaglikRaporuVm();

            vm.Kontroller.Add(await K01_EslesmeyenReaktifler(ct));
            vm.Kontroller.Add(await K02_NegatifStok(ct));
            vm.Kontroller.Add(await K03_SayimEskiVeyaYok(ct));
            vm.Kontroller.Add(await K04_OnayliAmaEksikKalemler(ct));
            vm.Kontroller.Add(await K05_OluMappingler(ct));
            vm.Kontroller.Add(await K06_UcSapmalar(ct));
            vm.Kontroller.Add(await K07_DonemUyumsuzlugu(ct));
            vm.Kontroller.Add(await K08_KullanimGirisiGeride(ct));
            vm.Kontroller.Add(await K09_BenzerlikleEslesenler(ct));
            vm.Kontroller.Add(await K10_SayimdanEklenenTestler(ct));
            // K11 (gönderim–kullanım birimi) kapalı: gönderim stok hesabına girmiyor.
            vm.Kontroller.Add(await K12_GruplanmamisTestler(ct));

            return vm;
        }

        // ═══════════════════════════════════════════════════════════
        //  K01 — Snapshot'ta Reaktif var ama Tests tablosuyla eşleşmedi
        // ═══════════════════════════════════════════════════════════
        private async Task<SaglikKontrolVm> K01_EslesmeyenReaktifler(CancellationToken ct)
        {
            var sw = Stopwatch.StartNew();
            var k = new SaglikKontrolVm
            {
                Kod = "K01",
                Kategori = "Eşleştirme",
                Baslik = "Sayımda olup katalogda bulunmayan reaktifler",
                Aciklama = "Katalogda (Testler) karşılığı olmayan reaktiflerin sayımı stok hesabına girmez. Sayım alınırken katalog referansa, referans köküne ve ada göre aranır; bulunamayan reaktif kataloğa kendiliğinden eklenir.",
                CozumOnerisi = "Burada ürün görünüyorsa önce Dashboard'dan \"Sayımları Yenile\" deyin: arama ve ekleme o sırada yapılır. Yenilemeden sonra hâlâ kalanların sayım uygulamasındaki referans numarası boştur; referans orada girilmeli.",
                AksiyonUrl = "/Istatistik/Test/Index",
                AksiyonText = "Testler listesi"
            };

            var ham = await _db.FizikiSayimSnapshotlari
                .AsNoTracking()
                .Where(s => s.SayimAktifMi
                         && s.UrunTipi == UrunTipi.Reaktif
                         && !s.MappedTestID.HasValue)
                .Select(s => new { s.ProductName, s.ReferenceNumber, s.HospitalID })
                .ToListAsync(ct);

            // Aynı ürün her hastanede ve her lotta ayrı satırdır — ürün bazında topla
            var urunler = ham
                .GroupBy(x => (x.ReferenceNumber ?? "").Trim().ToUpperInvariant())
                .Select(g => new
                {
                    Ref = g.Key,
                    Ad = g.First().ProductName,
                    Hastane = g.Select(x => x.HospitalID).Distinct().Count()
                })
                .OrderByDescending(x => x.Hastane)
                .ToList();

            k.BulguAdeti = urunler.Count;
            if (urunler.Count == 0)
            {
                k.Durum = KontrolDurumu.Gecti;
            }
            else
            {
                k.Durum = urunler.Count > 10 ? KontrolDurumu.Hata : KontrolDurumu.Dikkat;
                k.BulguDetaylar = urunler
                    .Take(20)
                    .Select(x => $"{x.Ad} · Ref: {(x.Ref.Length > 0 ? x.Ref : "—")} · {x.Hastane} hastanede")
                    .ToList();
            }

            k.SureMs = sw.ElapsedMilliseconds;
            return k;
        }

        // ═══════════════════════════════════════════════════════════
        //  K02 — Hesap stok negatif
        // ═══════════════════════════════════════════════════════════
        private async Task<SaglikKontrolVm> K02_NegatifStok(CancellationToken ct)
        {
            var sw = Stopwatch.StartNew();
            var k = new SaglikKontrolVm
            {
                Kod = "K02",
                Kategori = "Hesaplama",
                Baslik = "Negatif güncel stok",
                Aciklama = "Bekleyen siparişlerde kalan (sayım − sayımdan sonraki kullanım) eksi çıkan kalemler: sayımdan sonra ürün gelmiş ya da kullanım fazla girilmiş.",
                CozumOnerisi = "Hastanenin yeni sayımını bekleyin ya da İstatistik girişlerini kontrol edin. Yeni sayım gelince kalan kendiliğinden düzelir.",
                AksiyonUrl = "/Lojistik/Rapor",
                AksiyonText = "Raporlama"
            };

            var negatifler = await _db.SiparisTalepKalemleri
                .AsNoTracking()
                .Include(x => x.SiparisTalep)
                .ThenInclude(t => t!.Hospital)
                .Where(x => x.HesapGuncelStok < 0
                         && x.SiparisTalep!.Durum == SiparisTalepDurumu.Beklemede)
                .Select(x => new
                {
                    x.ProductName,
                    x.ReferenceNumber,
                    x.HesapGuncelStok,
                    HospitalName = x.SiparisTalep!.Hospital!.HospitalName
                })
                .ToListAsync(ct);

            k.BulguAdeti = negatifler.Count;
            if (negatifler.Count == 0)
            {
                k.Durum = KontrolDurumu.Gecti;
            }
            else
            {
                k.Durum = KontrolDurumu.Hata;
                k.BulguDetaylar = negatifler
                    .Take(20)
                    .Select(x => $"{x.HospitalName} · {x.ProductName} · hesaplanan stok: {x.HesapGuncelStok:N0} test")
                    .ToList();
            }

            k.SureMs = sw.ElapsedMilliseconds;
            return k;
        }

        // ═══════════════════════════════════════════════════════════
        //  K03 — Sayım eski veya hiç yok
        // ═══════════════════════════════════════════════════════════
        private async Task<SaglikKontrolVm> K03_SayimEskiVeyaYok(CancellationToken ct)
        {
            var sw = Stopwatch.StartNew();
            var k = new SaglikKontrolVm
            {
                Kod = "K03",
                Kategori = "Veri bütünlüğü",
                Baslik = "Fiziki sayım güncelliği",
                Aciklama = "Sipariş veren hastanelerde son sayım 120 günden eski mi, ya da hiç sayım kaydı yok mu?",
                CozumOnerisi = "Sayımı eski hastanelerde yeni sayım planlayın (kural: 3 ayda bir). \"Hiç sayım kaydı yok\" görünen hastanede sayım yapıldıysa sorun eşleşmededir: aşağıdaki \"Düşmeyen sayımlar\" bölümüne bakın.",
                AksiyonUrl = "/Lojistik/Dashboard/SayimEslesme",
                AksiyonText = "Sayım eşleşmesi"
            };

            var sinir = DateTime.Now.AddDays(-120);

            var aktifMap = await _db.HospitalEslesmeleri
                .AsNoTracking()
                .Where(e => !e.Yoksay && e.InternalHospitalID.HasValue)
                .Select(e => new { HospitalID = e.InternalHospitalID!.Value })
                .Distinct()
                .ToListAsync(ct);

            var hospitalIds = aktifMap.Select(x => x.HospitalID).ToList();

            var sonSayim = await _db.FizikiSayimSnapshotlari
                .AsNoTracking()
                .Where(s => hospitalIds.Contains(s.HospitalID) && s.SayimAktifMi)
                .GroupBy(s => s.HospitalID)
                .Select(g => new { HospitalID = g.Key, MaxTarih = g.Max(s => s.SayimTarihi) })
                .ToListAsync(ct);

            var sayimYapilan = sonSayim.Select(s => s.HospitalID).ToHashSet();

            var hastaneAdlari = await _db.Hospitals
                .AsNoTracking()
                .Where(h => hospitalIds.Contains(h.HospitalID))
                .Select(h => new { h.HospitalID, h.HospitalName })
                .ToListAsync(ct);
            var adMap = hastaneAdlari.ToDictionary(x => x.HospitalID, x => x.HospitalName);

            var bulgular = new List<string>();

            // Sayım hiç yok
            foreach (var id in hospitalIds.Where(id => !sayimYapilan.Contains(id)))
            {
                bulgular.Add($"{adMap.GetValueOrDefault(id, "—")} · hiç sayım kaydı yok");
            }

            // Sayım eski
            foreach (var s in sonSayim.Where(x => x.MaxTarih < sinir))
            {
                var gun = (int)(DateTime.Now - s.MaxTarih).TotalDays;
                bulgular.Add($"{adMap.GetValueOrDefault(s.HospitalID, "—")} · son sayım {gun} gün önce ({s.MaxTarih:dd.MM.yyyy})");
            }

            k.BulguAdeti = bulgular.Count;
            if (bulgular.Count == 0)
            {
                k.Durum = KontrolDurumu.Gecti;
            }
            else
            {
                k.Durum = bulgular.Count > 3 ? KontrolDurumu.Hata : KontrolDurumu.Dikkat;
                k.BulguDetaylar = bulgular.Take(20).ToList();
            }

            k.SureMs = sw.ElapsedMilliseconds;
            return k;
        }

        // ═══════════════════════════════════════════════════════════
        //  K04 — Onaylanmış talepte OnaylananTest NULL/0 kalemler
        // ═══════════════════════════════════════════════════════════
        private async Task<SaglikKontrolVm> K04_OnayliAmaEksikKalemler(CancellationToken ct)
        {
            var sw = Stopwatch.StartNew();
            var k = new SaglikKontrolVm
            {
                Kod = "K04",
                Kategori = "Veri bütünlüğü",
                Baslik = "Onaylanmış ama miktarı kaydedilmemiş kalemler",
                Aciklama = "Onaylanan siparişte her kalemin onay miktarı kayıtlı olmalı. Miktarı bilerek 0 yapılan (gönderilmeyecek) kalemler sorun sayılmaz; burada yalnızca miktarı hiç yazılmamış olanlar listelenir.",
                CozumOnerisi = "Bu kayıtlar eski sürümde onaylanmış olabilir. Sayıları azsa yok sayılabilir; \"yolda\" hesabına girmezler."
            };

            var hatalilar = await _db.SiparisTalepKalemleri
                .AsNoTracking()
                .Include(x => x.SiparisTalep)
                .ThenInclude(t => t!.Hospital)
                .Where(x => (x.SiparisTalep!.Durum == SiparisTalepDurumu.OnaylandiAynen
                          || x.SiparisTalep.Durum == SiparisTalepDurumu.OnaylandiDuzeltildi)
                         && !x.OnaylananTest.HasValue)
                .Select(x => new
                {
                    x.SiparisTalepID,
                    x.ProductName,
                    HospitalName = x.SiparisTalep!.Hospital!.HospitalName,
                    x.OnaylananTest
                })
                .ToListAsync(ct);

            k.BulguAdeti = hatalilar.Count;
            if (hatalilar.Count == 0)
            {
                k.Durum = KontrolDurumu.Gecti;
            }
            else
            {
                k.Durum = KontrolDurumu.Dikkat;
                k.BulguDetaylar = hatalilar
                    .Take(20)
                    .Select(x => $"Talep #{x.SiparisTalepID} · {x.HospitalName} · {x.ProductName}")
                    .ToList();
            }

            k.SureMs = sw.ElapsedMilliseconds;
            return k;
        }

        // ═══════════════════════════════════════════════════════════
        //  K05 — Ölü mapping: Aktif eşleşme ama 90+ gündür sipariş gelmemiş
        // ═══════════════════════════════════════════════════════════
        private async Task<SaglikKontrolVm> K05_OluMappingler(CancellationToken ct)
        {
            var sw = Stopwatch.StartNew();
            var k = new SaglikKontrolVm
            {
                Kod = "K05",
                Kategori = "Eşleştirme",
                Baslik = "Uzun süredir sipariş gelmeyen hastaneler",
                Aciklama = "Sipariş yazılımıyla eşleştirilmiş ama 90 günden uzun süredir siparişi görünmeyen müşteri kodları.",
                CozumOnerisi = "Hastane sipariş vermeyi bırakmış ya da sipariş yazılımındaki müşteri kodu değişmiş olabilir. Kod değiştiyse yeni kodu Hastane Eşleşmesi ekranında bağlayın; aşağıdaki \"Gelmeyen siparişler\" bölümü yeni kodu gösterir.",
                AksiyonUrl = "/Lojistik/HospitalEslesmesi/Index",
                AksiyonText = "Eşleştirmeyi Düzenle"
            };

            var sinir = DateTime.Now.AddDays(-90);

            var aktifEslesmeler = await _db.HospitalEslesmeleri
                .AsNoTracking()
                .Include(e => e.InternalHospital)
                .Where(e => !e.Yoksay && e.InternalHospitalID.HasValue)
                .ToListAsync(ct);

            // Her mapping için son sipariş tarihi
            var hospitalIds = aktifEslesmeler.Select(e => e.InternalHospitalID!.Value).Distinct().ToList();

            var sonSiparisler = await _db.SiparisTalepler
                .AsNoTracking()
                .Where(t => hospitalIds.Contains(t.HospitalID))
                .GroupBy(t => t.HospitalID)
                .Select(g => new { HospitalID = g.Key, SonTarih = g.Max(t => t.TalepTarihi) })
                .ToListAsync(ct);
            var sonMap = sonSiparisler.ToDictionary(x => x.HospitalID, x => x.SonTarih);

            var oluler = aktifEslesmeler
                .Where(e =>
                {
                    var hospitalId = e.InternalHospitalID!.Value;
                    if (!sonMap.TryGetValue(hospitalId, out var sonTarih))
                        return true;  // hiç sipariş yok
                    return sonTarih < sinir;
                })
                .Select(e =>
                {
                    var hospitalId = e.InternalHospitalID!.Value;
                    var sonTarih = sonMap.TryGetValue(hospitalId, out var dt) ? dt : (DateTime?)null;
                    var hastaneAdi = e.InternalHospital?.HospitalName ?? "—";
                    var gun = sonTarih.HasValue ? ((int)(DateTime.Now - sonTarih.Value).TotalDays).ToString() + " gün önce" : "hiç";
                    return $"{(string.IsNullOrWhiteSpace(e.ExternalKurumAdi) ? e.ExternalMusteriKodu : e.ExternalKurumAdi)} → {hastaneAdi} · son sipariş: {gun}";
                })
                .ToList();

            k.BulguAdeti = oluler.Count;
            if (oluler.Count == 0)
            {
                k.Durum = KontrolDurumu.Gecti;
            }
            else
            {
                k.Durum = KontrolDurumu.Dikkat;
                k.BulguDetaylar = oluler.Take(20).ToList();
            }

            k.SureMs = sw.ElapsedMilliseconds;
            return k;
        }

        // ═══════════════════════════════════════════════════════════
        //  K06 — Uç sapmalar (HastaneTalepTest çok büyük veya çok küçük)
        // ═══════════════════════════════════════════════════════════
        private async Task<SaglikKontrolVm> K06_UcSapmalar(CancellationToken ct)
        {
            var sw = Stopwatch.StartNew();
            var k = new SaglikKontrolVm
            {
                Kod = "K06",
                Kategori = "Hesaplama",
                Baslik = "Öneriden çok uzak istekler",
                Aciklama = "Bekleyen siparişlerde istenen miktar önerinin 4 katından fazla (ya da neredeyse hiç) olan kalemler. Çoğu zaman gerçek ihtiyaç değil, birim ya da veri hatasıdır.",
                CozumOnerisi = "Kalemde şunlara bakın: kutu yerine adet (ya da tersi) mi yazılmış, Testler listesindeki \"kutu başına adet\" doğru mu, hastane yanlış sayı mı girmiş?",
                AksiyonUrl = "/Lojistik/Dogrulama",
                AksiyonText = "Doğrulama"
            };

            var sapanlar = await _db.SiparisTalepKalemleri
                .AsNoTracking()
                .Include(x => x.SiparisTalep)
                .ThenInclude(t => t!.Hospital)
                .Where(x => x.SiparisTalep!.Durum == SiparisTalepDurumu.Beklemede
                         && x.SapmaYuzde.HasValue
                         && (x.SapmaYuzde > 300m || x.SapmaYuzde < -95m))
                .Select(x => new
                {
                    x.SiparisTalepID,
                    x.ProductName,
                    HospitalName = x.SiparisTalep!.Hospital!.HospitalName,
                    x.HastaneTalepTest,
                    x.OnerilenTest,
                    x.SapmaYuzde
                })
                .Take(50)
                .ToListAsync(ct);

            k.BulguAdeti = sapanlar.Count;
            if (sapanlar.Count == 0)
            {
                k.Durum = KontrolDurumu.Gecti;
            }
            else
            {
                k.Durum = KontrolDurumu.Dikkat;
                k.BulguDetaylar = sapanlar
                    .Take(20)
                    .Select(x =>
                        $"Talep #{x.SiparisTalepID} · {x.HospitalName} · {x.ProductName} · " +
                        $"istenen: {x.HastaneTalepTest:N0} test · önerilen: {x.OnerilenTest:N0} test · fark: %{x.SapmaYuzde:+0;-0;0}")
                    .ToList();
            }

            k.SureMs = sw.ElapsedMilliseconds;
            return k;
        }

        // ═══════════════════════════════════════════════════════════
        //  K07 — Dönem uyumsuzluğu (çok eski veya çok ileri)
        // ═══════════════════════════════════════════════════════════
        private async Task<SaglikKontrolVm> K07_DonemUyumsuzlugu(CancellationToken ct)
        {
            var sw = Stopwatch.StartNew();
            var k = new SaglikKontrolVm
            {
                Kod = "K07",
                Kategori = "Veri bütünlüğü",
                Baslik = "Tarihi tuhaf siparişler",
                Aciklama = "Bekleyen siparişlerden tarihi bugünden 90 günden fazla geride ya da ileride olanlar.",
                CozumOnerisi = "Sipariş yazılımındaki sipariş tarihi yanlış olabilir. Sipariş geçerli değilse Doğrulama ekranından reddedin."
            };

            var ustSinir = DateTime.Now.AddDays(90);
            var altSinir = DateTime.Now.AddDays(-90);

            var anormaller = await _db.SiparisTalepler
                .AsNoTracking()
                .Include(t => t.Hospital)
                .Where(t => t.Durum == SiparisTalepDurumu.Beklemede
                         && t.HedefDonem.HasValue
                         && (t.HedefDonem < altSinir || t.HedefDonem > ustSinir))
                .Select(t => new
                {
                    t.ID,
                    HospitalName = t.Hospital!.HospitalName,
                    t.HedefDonem,
                    t.TalepTarihi
                })
                .Take(50)
                .ToListAsync(ct);

            k.BulguAdeti = anormaller.Count;
            if (anormaller.Count == 0)
            {
                k.Durum = KontrolDurumu.Gecti;
            }
            else
            {
                k.Durum = KontrolDurumu.Dikkat;
                k.BulguDetaylar = anormaller
                    .Take(20)
                    .Select(x => $"Talep #{x.ID} · {x.HospitalName} · dönem: {x.HedefDonem:MMMM yyyy} · talep tarihi: {x.TalepTarihi:dd.MM.yyyy}")
                    .ToList();
            }

            k.SureMs = sw.ElapsedMilliseconds;
            return k;
        }

        // ═══════════════════════════════════════════════════════════
        //  K08 — Kullanım (İstatistik) girişi geride kalan hastaneler
        // ═══════════════════════════════════════════════════════════
        //  Stok hesabındaki "kullanım" İstatistik modülündeki aylık test
        //  sayılarından (MonthlyStatistics) gelir. Giriş yapılmayan aylar
        //  ortalamadan TAHMİN edilir; giriş ne kadar gerideyse tahmin payı
        //  o kadar büyür.
        private async Task<SaglikKontrolVm> K08_KullanimGirisiGeride(CancellationToken ct)
        {
            var sw = Stopwatch.StartNew();
            var k = new SaglikKontrolVm
            {
                Kod = "K08",
                Kategori = "Veri bütünlüğü",
                Baslik = "Kullanım (istatistik) girişi geride kalan hastaneler",
                Aciklama = "Stok hesabındaki kullanım, İstatistik modülüne girilen aylık test sayılarından alınır. Geçen ayın girişi yapılmamış hastanelerde aradaki dönem ortalamadan tahmin edilir.",
                CozumOnerisi = "Bu hastanelerin eksik aylarını İstatistik modülünden girin. Giriş tamamlanınca stok tahmini kesinleşir ve veri güveni yükselir.",
                AksiyonUrl = "/Lojistik/Rapor",
                AksiyonText = "Raporlama"
            };

            var buAy = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            var gecenAy = buAy.AddMonths(-1);

            var hospitalIds = await _db.HospitalEslesmeleri
                .AsNoTracking()
                .Where(e => !e.Yoksay && e.InternalHospitalID.HasValue)
                .Select(e => e.InternalHospitalID!.Value)
                .Distinct()
                .ToListAsync(ct);

            var sonAylar = await _db.MonthlyStatistics
                .AsNoTracking()
                .Where(m => hospitalIds.Contains(m.HospitalID))
                .GroupBy(m => m.HospitalID)
                .Select(g => new { HospitalID = g.Key, Son = g.Max(x => x.Month) })
                .ToListAsync(ct);
            var sonMap = sonAylar.ToDictionary(x => x.HospitalID, x => x.Son);

            var adlar = await _db.Hospitals
                .AsNoTracking()
                .Where(h => hospitalIds.Contains(h.HospitalID))
                .Select(h => new { h.HospitalID, h.HospitalName })
                .ToListAsync(ct);

            var bulgular = new List<(int Sira, string Metin)>();
            foreach (var h in adlar)
            {
                if (!sonMap.TryGetValue(h.HospitalID, out var son))
                {
                    bulgular.Add((999, $"{h.HospitalName} · hiç kullanım girişi yok"));
                    continue;
                }

                var sonAy = new DateTime(son.Year, son.Month, 1);
                if (sonAy >= gecenAy) continue;

                var eksik = ((buAy.Year - sonAy.Year) * 12 + buAy.Month - sonAy.Month) - 1;
                bulgular.Add((eksik, $"{h.HospitalName} · son giriş {sonAy:MMMM yyyy} · {eksik} ay eksik"));
            }

            k.BulguAdeti = bulgular.Count;
            if (bulgular.Count == 0)
            {
                k.Durum = KontrolDurumu.Gecti;
            }
            else
            {
                k.Durum = KontrolDurumu.Dikkat;
                k.BulguDetaylar = bulgular
                    .OrderByDescending(x => x.Sira)
                    .Take(20)
                    .Select(x => x.Metin)
                    .ToList();
            }

            k.SureMs = sw.ElapsedMilliseconds;
            return k;
        }

        // ═══════════════════════════════════════════════════════════
        //  K09 — Referansı farklı olduğu halde eşleştirilen ürünler
        // ═══════════════════════════════════════════════════════════
        //  Sayımdaki referans katalogdakiyle birebir aynı değil; eşleşme
        //  referans kökünden (ambalaj haneleri hariç) ya da addan yapıldı.
        //  Doğru olması beklenir ama bir kez gözle doğrulanmalı.
        private async Task<SaglikKontrolVm> K09_BenzerlikleEslesenler(CancellationToken ct)
        {
            var sw = Stopwatch.StartNew();
            var k = new SaglikKontrolVm
            {
                Kod = "K09",
                Kategori = "Eşleştirme",
                Baslik = "Referansı farklı olduğu halde eşleştirilen ürünler",
                Aciklama = "Sayımdaki referans katalogdakiyle birebir aynı değil; ürün referansın kökünden (yalnızca ambalaj haneleri farklı) ya da adından eşleştirildi. Bir kez göz atıp doğrulayın.",
                CozumOnerisi = "Eşleşme yanlışsa Testler listesinde doğru testin referans (SUT) kodunu sayımdaki referansla aynı yapın ya da ürünü ayrı bir test olarak ekleyin; sonra \"Sayımları Yenile\" deyin. Birebir referans her zaman önceliklidir.",
                AksiyonUrl = "/Istatistik/Test/Index",
                AksiyonText = "Testler listesi"
            };

            var ham = await _db.FizikiSayimSnapshotlari
                .AsNoTracking()
                .Where(s => s.SayimAktifMi && s.MappedTestID.HasValue)
                .Select(s => new
                {
                    s.ProductName,
                    s.ReferenceNumber,
                    TestAdi = s.MappedTest!.TestName,
                    TestRef = s.MappedTest!.SutCode
                })
                .Distinct()
                .ToListAsync(ct);

            var farkli = ham
                .Where(x => !Helpers.ReferansKodu.Kodlar(x.TestRef).Contains(Helpers.ReferansKodu.Normalize(x.ReferenceNumber)))
                .GroupBy(x => (Helpers.ReferansKodu.Normalize(x.ReferenceNumber), x.TestAdi))
                .Select(g => g.First())
                .OrderBy(x => x.ProductName)
                .ToList();

            k.BulguAdeti = farkli.Count;
            if (farkli.Count == 0)
            {
                k.Durum = KontrolDurumu.Gecti;
            }
            else
            {
                k.Durum = KontrolDurumu.Dikkat;
                k.BulguDetaylar = farkli
                    .Take(60)
                    .Select(x => $"Sayım: {x.ProductName} ({x.ReferenceNumber})  →  Katalog: {x.TestAdi} ({(string.IsNullOrWhiteSpace(x.TestRef) ? "referans yok" : x.TestRef)})")
                    .ToList();
            }

            k.SureMs = sw.ElapsedMilliseconds;
            return k;
        }

        // ═══════════════════════════════════════════════════════════
        //  K10 — Sayımdan kataloğa kendiliğinden eklenen testler
        // ═══════════════════════════════════════════════════════════
        private async Task<SaglikKontrolVm> K10_SayimdanEklenenTestler(CancellationToken ct)
        {
            var sw = Stopwatch.StartNew();
            var k = new SaglikKontrolVm
            {
                Kod = "K10",
                Kategori = "Eşleştirme",
                Baslik = "Sayımdan kataloğa eklenen testler",
                Aciklama = "Katalogda bulunamadığı için sayım alınırken Testler listesine kendiliğinden eklenen reaktifler. Stok hesabına girerler; aynı testin başka ürünüyle birlikte Test Grupları ekranında gruplanmalıdır.",
                CozumOnerisi = "Testler listesinde \"Sayımdan eklendi\" kategorisindeki kayıtları gözden geçirin: adı ve kategoriyi düzenleyin. Aynı test listede başka bir adla zaten varsa yenisini silip eski testin referans kodunu düzeltmek daha doğrudur.",
                AksiyonUrl = "/Istatistik/Test/Index",
                AksiyonText = "Testler listesi"
            };

            var eklenenler = await _db.Tests
                .AsNoTracking()
                .Where(t => t.Kategori == "Sayımdan eklendi")
                .OrderBy(t => t.TestName)
                .Select(t => new { t.TestName, t.SutCode, t.Platform })
                .ToListAsync(ct);

            k.BulguAdeti = eklenenler.Count;
            if (eklenenler.Count == 0)
            {
                k.Durum = KontrolDurumu.Gecti;
            }
            else
            {
                k.Durum = KontrolDurumu.Dikkat;
                k.BulguDetaylar = eklenenler
                    .Take(60)
                    .Select(x => $"{x.TestName} · Ref: {x.SutCode}" + (string.IsNullOrWhiteSpace(x.Platform) ? "" : $" · {x.Platform}"))
                    .ToList();
            }

            k.SureMs = sw.ElapsedMilliseconds;
            return k;
        }

        // ═══════════════════════════════════════════════════════════
        //  K12 — Aynı testin gruplanmamış ürünleri (Test Grupları önerisi)
        // ═══════════════════════════════════════════════════════════
        private async Task<SaglikKontrolVm> K12_GruplanmamisTestler(CancellationToken ct)
        {
            var sw = Stopwatch.StartNew();
            var k = new SaglikKontrolVm
            {
                Kod = "K12",
                Kategori = "Eşleştirme",
                Baslik = "Aynı testin gruplanmamış ürünleri",
                Aciklama = "Aynı adlı (farklı platform ya da kutu) reaktifler bir istatistik testine bağlanmamış. Gruplanmadıkça istatistik ürün ürün girilir ve sayım − kullanım ürün bazında hesaplanır.",
                CozumOnerisi = "Test Grupları ekranında önerilen grupları kontrol edip gruba alın.",
                AksiyonUrl = "/Istatistik/TestGrup",
                AksiyonText = "Test Grupları"
            };

            var sayfa = await new TestGrupService(_db).SayfaAsync(null, ct);
            k.BulguAdeti = sayfa.Oneriler.Count;
            k.Durum = sayfa.Oneriler.Count == 0 ? KontrolDurumu.Gecti : KontrolDurumu.Dikkat;
            k.BulguDetaylar = sayfa.Oneriler.Take(60)
                .Select(o => $"{o.Ad}: " + string.Join(", ", o.Urunler.Select(u => string.IsNullOrEmpty(u.Referans) ? u.TestName : $"{u.TestName} ({u.Referans})")))
                .ToList();
            k.SureMs = sw.ElapsedMilliseconds;
            return k;
        }

        // ═══════════════════════════════════════════════════════════
        //  K11 — Gönderim ve kullanım aynı birimle mi girilmiş?
        // ═══════════════════════════════════════════════════════════
        //  Stok hesabı gönderimi ve kullanımı TEST ADEDİ olarak bekler.
        //  İki belirti aranır (son 6 tam ay):
        //   a) Kutuyla satılan üründe gönderim miktarları kutu içi adedin
        //      katı değil ve çoğu ondan küçük → gönderim KUTU olarak girilmiş.
        //   b) Aynı ürün, aynı hastane, aynı aylarda kullanım gönderimin
        //      3 katından fazla → kayıtlar birbirini tutmuyor.
        private async Task<SaglikKontrolVm> K11_GonderimKullanimBirimi(CancellationToken ct)
        {
            var sw = Stopwatch.StartNew();
            var k = new SaglikKontrolVm
            {
                Kod = "K11",
                Kategori = "Veri bütünlüğü",
                Baslik = "Gönderim ve kullanım kayıtları birbirini tutmuyor",
                Aciklama = "Stok hesabı gönderimi ve kullanımı test adedi olarak bekler. Gönderim kutu olarak girildiyse ya da eksik girildiyse hesaplanan stok eksiye düşer ve Stok Raporu'nda \"Kayıtları kontrol edin\" görünür.",
                CozumOnerisi = "Listelenen ürünlerin gönderim kayıtlarını açın: miktar kutu olarak girildiyse test adedine çevirin (kutu × kutu içi test). Gönderim eksikse tamamlayın. Kutu içi adet yanlışsa Testler listesinden düzeltin.",
                AksiyonUrl = "/Istatistik/Shipment/Index",
                AksiyonText = "Giden listesi"
            };

            var buAy = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            var bas = buAy.AddMonths(-6);

            var testler = await _db.Tests.AsNoTracking()
                .Select(t => new { t.TestID, t.TestName, t.GirisTipi, t.KutuBasinaAdet })
                .ToListAsync(ct);
            var testMap = testler.ToDictionary(t => t.TestID);

            var gonderim = await _db.MonthlyShipments.AsNoTracking()
                .Where(m => m.Month >= bas && m.Month < buAy && m.SentCount > 0)
                .Select(m => new { m.HospitalID, m.TestID, m.Month, m.SentCount })
                .ToListAsync(ct);

            var kullanim = await _db.MonthlyStatistics.AsNoTracking()
                .Where(m => m.Month >= bas && m.Month < buAy)
                .Select(m => new { m.HospitalID, m.TestID, m.Month, m.TestCount })
                .ToListAsync(ct);

            var bulgular = new List<(int Agirlik, string Metin)>();

            // a) Gönderim kutu olarak girilmiş görünüyor
            foreach (var g in gonderim.GroupBy(x => x.TestID))
            {
                if (!testMap.TryGetValue(g.Key, out var t)) continue;
                if (t.GirisTipi != CRMOzem.Core.Models.TestGirisTipi.Kutu || t.KutuBasinaAdet is not > 1) continue;

                var kutuIci = t.KutuBasinaAdet!.Value;
                var kayit = g.Count();
                var kusurlu = g.Count(x => x.SentCount < kutuIci || x.SentCount % kutuIci != 0);
                if (kayit >= 3 && kusurlu * 2 > kayit)
                {
                    bulgular.Add((kusurlu * 10,
                        $"{t.TestName} · gönderim kutu olarak girilmiş görünüyor: {kayit} kaydın {kusurlu} tanesi " +
                        $"kutu içi adedin ({kutuIci}) katı değil (örn. {g.First(x => x.SentCount < kutuIci || x.SentCount % kutuIci != 0).SentCount})"));
                }
            }

            // b) Aynı aylarda kullanım gönderimin 3 katından fazla (ya da tersi)
            var kullanimAylari = kullanim
                .GroupBy(x => x.HospitalID)
                .ToDictionary(g => g.Key, g => g.Select(x => new DateTime(x.Month.Year, x.Month.Month, 1)).ToHashSet());

            var urunBazinda = kullanim
                .GroupBy(x => x.TestID)
                .Select(g =>
                {
                    var kul = g.Sum(x => (long)x.TestCount);
                    var hastaneler = g.Select(x => x.HospitalID).ToHashSet();
                    var gon = gonderim
                        .Where(x => x.TestID == g.Key && hastaneler.Contains(x.HospitalID)
                                 && kullanimAylari[x.HospitalID].Contains(new DateTime(x.Month.Year, x.Month.Month, 1)))
                        .Sum(x => (long)x.SentCount);
                    return new { TestID = g.Key, Kullanim = kul, Gonderim = gon, Hastane = hastaneler.Count };
                })
                .Where(x => x.Kullanim >= 100)
                .ToList();

            foreach (var u in urunBazinda)
            {
                if (!testMap.TryGetValue(u.TestID, out var t)) continue;
                if (u.Gonderim == 0)
                {
                    bulgular.Add((5, $"{t.TestName} · {u.Hastane} hastanede {u.Kullanim:N0} test kullanılmış, aynı aylarda gönderim kaydı yok"));
                }
                else if (u.Kullanim > u.Gonderim * 3)
                {
                    bulgular.Add(((int)Math.Min(int.MaxValue / 2, u.Kullanim / Math.Max(1, u.Gonderim)),
                        $"{t.TestName} · kullanım gönderimin {(decimal)u.Kullanim / u.Gonderim:0.#} katı ({u.Kullanim:N0} test kullanılmış, {u.Gonderim:N0} gönderilmiş)"));
                }
            }

            k.BulguAdeti = bulgular.Count;
            if (bulgular.Count == 0)
            {
                k.Durum = KontrolDurumu.Gecti;
            }
            else
            {
                k.Durum = bulgular.Count > 10 ? KontrolDurumu.Hata : KontrolDurumu.Dikkat;
                k.BulguDetaylar = bulgular
                    .OrderByDescending(x => x.Agirlik)
                    .Take(40)
                    .Select(x => x.Metin)
                    .ToList();
            }

            k.SureMs = sw.ElapsedMilliseconds;
            return k;
        }
    }
}
