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
using System.Threading;
using System.Threading.Tasks;

namespace CRMOzem.Business.Services
{
  
    public class CihazTakipService : ICihazTakipService
    {
        private static readonly CultureInfo TR = CultureInfo.GetCultureInfo("tr-TR");
        private static readonly string[] ParaBirimleri = { "USD", "EUR", "TRY" };
        private const string KurumsuzGrup = "Kurum belirtilmemiş";

        private readonly ApplicationDbContext _db;

        public CihazTakipService(ApplicationDbContext db) => _db = db;

        private static DateTime Bugun => DateTime.Today;
        private static string? Bosalt(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        private static string Tarih(DateTime d) => d.ToString("dd.MM.yyyy", TR);

        // ═══════════════════════════════════════════════════════════
        //  Ortak seçenekler
        // ═══════════════════════════════════════════════════════════

        private async Task<List<CtSecenek>> TedarikcilerAsync(int? dahil, CancellationToken ct)
        {
            var l = await _db.Tedarikciler.AsNoTracking()
                .Where(t => t.Aktif || t.TedarikciID == dahil)
                .OrderBy(t => t.Grup == TedarikciGrup.Abbott ? 0 : 1).ThenBy(t => t.Sira).ThenBy(t => t.Ad)
                .Select(t => new { t.TedarikciID, t.Ad })
                .ToListAsync(ct);
            return l.Select(t => new CtSecenek(t.TedarikciID, t.Ad)).ToList();
        }

        private async Task<int> VarsayilanTedarikciAsync(CancellationToken ct)
        {
            return await _db.Tedarikciler.AsNoTracking()
                .Where(t => t.Aktif)
                .OrderBy(t => t.Grup == TedarikciGrup.Abbott ? 0 : 1).ThenBy(t => t.Sira).ThenBy(t => t.Ad)
                .Select(t => t.TedarikciID)
                .FirstOrDefaultAsync(ct);
        }

        private async Task<List<CtSecenek>> HastanelerAsync(IEnumerable<int>? dahil, CancellationToken ct)
        {
            var d = (dahil ?? Enumerable.Empty<int>()).ToList();
            var l = await _db.Hospitals.AsNoTracking()
                .Where(h => h.Aktif || d.Contains(h.HospitalID))
                .OrderBy(h => h.HospitalName)
                .Select(h => new { h.HospitalID, h.HospitalName, h.Aktif })
                .ToListAsync(ct);
            // Pasif kurum yalnız kayıtta zaten seçiliyse listelenir; adında belirtilir
            return l.Select(h => new CtSecenek(h.HospitalID, h.Aktif ? h.HospitalName : h.HospitalName + " (pasif)")).ToList();
        }

        private async Task<List<CtSecenek>> KotalarAsync(CancellationToken ct)
        {
            var l = await _db.Kotalar.AsNoTracking()
                .OrderByDescending(k => k.KotaID)
                .Select(k => new { k.KotaID, k.KotaKodu, k.IsAdi })
                .ToListAsync(ct);
            return l.Select(k => new CtSecenek(k.KotaID,
                string.IsNullOrWhiteSpace(k.KotaKodu) ? k.IsAdi : k.KotaKodu + " · " + k.IsAdi)).ToList();
        }

        private async Task<List<CtSecenek>> DosyaSecenekleriAsync(int? tedarikciId, CancellationToken ct)
        {
            var l = await _db.TakipDosyalari.AsNoTracking()
                .Where(d => d.Durum != TakipDosyasiDurum.Kapandi && (!tedarikciId.HasValue || d.TedarikciID == tedarikciId))
                .OrderBy(d => d.Ad)
                .Select(d => new { d.TakipDosyasiID, d.Ad, d.TedarikciID })
                .ToListAsync(ct);
            return l.Select(d => new CtSecenek(d.TakipDosyasiID, d.Ad, d.TedarikciID.ToString(CultureInfo.InvariantCulture))).ToList();
        }

        // ═══════════════════════════════════════════════════════════
        //  Faturalama planı: kalemlerin çözülmüş hali
        // ═══════════════════════════════════════════════════════════

        private sealed class PlanKalem
        {
            public int KalemID { get; init; }
            public int SozlesmeID { get; init; }
            public string SapNo { get; init; } = "";
            public int DosyaID { get; init; }
            public string DosyaAdi { get; init; } = "";
            public TakipDosyasiDurum DosyaDurum { get; init; }
            public int TedarikciID { get; init; }
            public int? HospitalID { get; set; }
            public string? HastaneAdi { get; set; }
            public string Tanim { get; init; } = "";
            public BedelTuru Bedel { get; init; }
            public string? Seri { get; init; }
            public int? CihazID { get; init; }
            public string ParaBirimi { get; init; } = "USD";
            public decimal DonemTutari { get; init; }
            public FaturaSikligi Siklik { get; init; }
            public DateTime Bas { get; init; }
            public DateTime? Bit { get; init; }
            public int Sira { get; init; }

            public decimal AylikEsdeger => FaturaPlani.AylikEsdeger(DonemTutari, Siklik);
        }

        private async Task<List<PlanKalem>> PlanKalemleriAsync(int? dosyaId, int? tedarikciId, bool taslakDahil, CancellationToken ct)
        {
            var q = _db.SozlesmeKalemleri.AsNoTracking().AsQueryable();
            if (dosyaId.HasValue) q = q.Where(k => k.Sozlesme!.TakipDosyasiID == dosyaId.Value);
            if (tedarikciId.HasValue) q = q.Where(k => k.Sozlesme!.TakipDosyasi!.TedarikciID == tedarikciId.Value);
            if (!taslakDahil) q = q.Where(k => k.Sozlesme!.TakipDosyasi!.Durum != TakipDosyasiDurum.Taslak);

            var ham = await q.Select(k => new
            {
                k.SozlesmeKalemID,
                k.SozlesmeID,
                Sap = k.Sozlesme!.SapSozlesmeNo,
                k.Sozlesme.ParaBirimi,
                SBas = k.Sozlesme.BaslangicTarihi,
                SBit = k.Sozlesme.BitisTarihi,
                DosyaID = k.Sozlesme.TakipDosyasiID,
                DosyaAdi = k.Sozlesme.TakipDosyasi!.Ad,
                DBit = k.Sozlesme.TakipDosyasi.BitisTarihi,
                DDurum = k.Sozlesme.TakipDosyasi.Durum,
                TedID = k.Sozlesme.TakipDosyasi.TedarikciID,
                k.HospitalID,
                HastaneAdi = k.Hospital != null ? k.Hospital.HospitalName : null,
                k.Tanim,
                k.BedelTuru,
                k.CihazID,
                Seri = k.Cihaz != null ? k.Cihaz.SeriNo : null,
                k.Miktar,
                k.BirimTutar,
                k.Siklik,
                k.BaslangicTarihi,
                k.BitisTarihi,
                k.Sira
            }).ToListAsync(ct);

            // Kurumu belirtilmemiş kalem → dosyanın tek kurumu
            var dosyaIdler = ham.Select(h => h.DosyaID).Distinct().ToList();
            var tekKurum = (await _db.TakipDosyasiKurumlari.AsNoTracking()
                    .Where(k => dosyaIdler.Contains(k.TakipDosyasiID))
                    .Select(k => new { k.TakipDosyasiID, k.HospitalID, k.Hospital!.HospitalName })
                    .ToListAsync(ct))
                .GroupBy(k => k.TakipDosyasiID)
                .Where(g => g.Count() == 1)
                .ToDictionary(g => g.Key, g => g.First());

            return ham.Select(h =>
            {
                int? hid = h.HospitalID;
                var had = h.HastaneAdi;
                if (!hid.HasValue && tekKurum.TryGetValue(h.DosyaID, out var tk)) { hid = tk.HospitalID; had = tk.HospitalName; }
                return new PlanKalem
                {
                    KalemID = h.SozlesmeKalemID,
                    SozlesmeID = h.SozlesmeID,
                    SapNo = h.Sap,
                    DosyaID = h.DosyaID,
                    DosyaAdi = h.DosyaAdi,
                    DosyaDurum = h.DDurum,
                    TedarikciID = h.TedID,
                    HospitalID = hid,
                    HastaneAdi = had,
                    Tanim = h.Tanim,
                    Bedel = h.BedelTuru,
                    CihazID = h.CihazID,
                    Seri = h.Seri,
                    ParaBirimi = h.ParaBirimi,
                    DonemTutari = Math.Round(h.Miktar * h.BirimTutar, 2),
                    Siklik = h.Siklik,
                    Bas = h.BaslangicTarihi ?? h.SBas,
                    Bit = FaturaPlani.GecerliBitis(h.BitisTarihi, h.SBit, h.DBit, h.DDurum == TakipDosyasiDurum.Kapandi, Bugun),
                    Sira = h.Sira
                };
            }).ToList();
        }

        private static BeklenenTabloVm TabloKur(IEnumerable<PlanKalem> kalemler, DateTime ilkAy, int aySayisi, bool kalemli)
        {
            var t = new BeklenenTabloVm();
            ilkAy = FaturaPlani.AyBasi(ilkAy);
            for (int i = 0; i < aySayisi; i++) t.Aylar.Add(ilkAy.AddMonths(i));
            var sonAy = t.Aylar[^1];

            var satirlar = new Dictionary<string, BeklenenSatirVm>();
            var sayac = new Dictionary<string, int>();
            foreach (var k in kalemler)
            {
                var donemler = FaturaPlani.Donemler(k.Bas, k.Bit, k.Siklik, ilkAy, sonAy).ToList();
                if (donemler.Count == 0) continue;

                var anahtar = kalemli ? "k" + k.KalemID : $"g{k.HospitalID}|{k.DosyaID}|{k.ParaBirimi}";
                if (!satirlar.TryGetValue(anahtar, out var s))
                {
                    s = new BeklenenSatirVm
                    {
                        Grup = k.HastaneAdi ?? KurumsuzGrup,
                        HospitalID = k.HospitalID,
                        TakipDosyasiID = k.DosyaID,
                        DosyaAdi = k.DosyaAdi,
                        ParaBirimi = k.ParaBirimi,
                        Tutarlar = new decimal[aySayisi]
                    };
                    if (kalemli)
                    {
                        s.Baslik = k.Tanim;
                        var alt = new List<string> { "SAP " + k.SapNo, CihazTakipAdlar.Ad(k.Bedel), CihazTakipAdlar.Ad(k.Siklik) };
                        if (!string.IsNullOrEmpty(k.Seri)) alt.Add("Seri " + k.Seri);
                        s.Alt = string.Join(" · ", alt);
                    }
                    satirlar[anahtar] = s;
                }
                sayac[anahtar] = sayac.GetValueOrDefault(anahtar) + 1;
                foreach (var d in donemler)
                {
                    var i = (d.Year - ilkAy.Year) * 12 + d.Month - ilkAy.Month;
                    s.Tutarlar[i] += k.DonemTutari;
                }
            }

            if (!kalemli)
                foreach (var (a, s) in satirlar) s.Baslik = $"{sayac[a]} kalem";

            foreach (var s in satirlar.Values)
            {
                s.Toplam = s.Tutarlar.Sum();
                if (!t.AyToplamlari.TryGetValue(s.ParaBirimi, out var at)) t.AyToplamlari[s.ParaBirimi] = at = new decimal[aySayisi];
                for (int i = 0; i < aySayisi; i++) at[i] += s.Tutarlar[i];
                t.GenelToplam.Ekle(s.ParaBirimi, s.Toplam);
            }

            t.Satirlar = satirlar.Values
                .OrderBy(s => s.HospitalID.HasValue ? 0 : 1)
                .ThenBy(s => s.Grup, StringComparer.Create(TR, true))
                .ThenBy(s => s.DosyaAdi, StringComparer.Create(TR, true))
                .ThenBy(s => s.Baslik, StringComparer.Create(TR, true))
                .ToList();
            return t;
        }

        // ═══════════════════════════════════════════════════════════
        //  Cihaz yerleşimleri: bugünkü durum
        // ═══════════════════════════════════════════════════════════

        private sealed class GuncelYer
        {
            public int CihazID { get; init; }
            public int TedarikciID { get; init; }
            public int HospitalID { get; init; }
            public string HastaneAdi { get; init; } = "";
            public CihazMulkiyet Mulkiyet { get; init; }
            public DateTime Bas { get; init; }
            public string? Konum { get; init; }
            public int? DosyaID { get; init; }
            public string? DosyaAdi { get; init; }
        }

        /// <summary>Her cihazın bugün geçerli (bitişi boş ya da bugünden sonra) en son yerleşimi.</summary>
        private async Task<Dictionary<int, GuncelYer>> GuncelYerlerAsync(CancellationToken ct)
        {
            var bugun = Bugun;
            var l = await _db.CihazYerlesimleri.AsNoTracking()
                .Where(y => y.BitisTarihi == null || y.BitisTarihi > bugun)
                .Select(y => new GuncelYer
                {
                    CihazID = y.CihazID,
                    TedarikciID = y.Cihaz!.TedarikciID,
                    HospitalID = y.HospitalID,
                    HastaneAdi = y.Hospital!.HospitalName,
                    Mulkiyet = y.Mulkiyet,
                    Bas = y.BaslangicTarihi,
                    Konum = y.Birim != null ? (y.Konum != null ? y.Birim.BirimAdi + " · " + y.Konum : y.Birim.BirimAdi) : y.Konum,
                    DosyaID = y.TakipDosyasiID,
                    DosyaAdi = y.TakipDosyasi != null ? y.TakipDosyasi.Ad : null
                })
                .ToListAsync(ct);
            return l.GroupBy(y => y.CihazID).ToDictionary(g => g.Key, g => g.OrderByDescending(y => y.Bas).First());
        }

        // ═══════════════════════════════════════════════════════════
        //  Takip dosyası
        // ═══════════════════════════════════════════════════════════

        public async Task<TakipDosyasiListeVm> DosyalarAsync(int? tedarikciId, string? durum, CancellationToken ct = default)
        {
            durum = durum is "kapandi" or "hepsi" ? durum : "aktif";
            var vm = new TakipDosyasiListeVm
            {
                TedarikciID = tedarikciId,
                Durum = durum,
                Tedarikciler = await TedarikcilerAsync(tedarikciId, ct)
            };

            var q = _db.TakipDosyalari.AsNoTracking().AsQueryable();
            if (tedarikciId.HasValue) q = q.Where(d => d.TedarikciID == tedarikciId.Value);
            q = durum switch
            {
                "kapandi" => q.Where(d => d.Durum == TakipDosyasiDurum.Kapandi),
                "hepsi" => q,
                _ => q.Where(d => d.Durum != TakipDosyasiDurum.Kapandi)
            };

            var dosyalar = await q.Select(d => new
            {
                d.TakipDosyasiID,
                d.Ad,
                d.TedarikciID,
                TedarikciAdi = d.Tedarikci!.Ad,
                d.Tur,
                d.Durum,
                d.IhaleNo,
                KotaKodu = d.Kota != null ? (d.Kota.KotaKodu ?? d.Kota.IsAdi) : null,
                d.BaslangicTarihi,
                d.BitisTarihi,
                Kurumlar = d.Kurumlar.Select(k => new { k.HospitalID, k.Hospital!.HospitalName }).ToList(),
                Sozlesmeler = d.Sozlesmeler.Select(s => s.Kalemler.Count).ToList(),
                // Fatura Ship-to'su belli sözleşmede kurumun kendi numarası aranmaz
                ShipToGerekli = !d.Sozlesmeler.Any() || d.Sozlesmeler.Any(s => s.FaturaMusteriNo == null)
            }).ToListAsync(ct);

            var idler = dosyalar.Select(d => d.TakipDosyasiID).ToList();
            var plan = (await PlanKalemleriAsync(null, tedarikciId, taslakDahil: true, ct))
                       .Where(k => idler.Contains(k.DosyaID)).ToList();
            var yerler = await GuncelYerlerAsync(ct);
            var musteriNolu = (await _db.TedarikciMusteriNolari.AsNoTracking()
                    .Where(m => m.HospitalID != null)
                    .Select(m => new { m.TedarikciID, HospitalID = m.HospitalID!.Value })
                    .ToListAsync(ct))
                .Select(m => (m.TedarikciID, m.HospitalID)).ToHashSet();

            var bugun = Bugun;
            foreach (var d in dosyalar.OrderBy(d => d.Durum == TakipDosyasiDurum.Kapandi ? 1 : 0)
                                      .ThenBy(d => d.Ad, StringComparer.Create(TR, true)))
            {
                var kurumIdler = d.Kurumlar.Select(k => k.HospitalID).ToHashSet();
                var s = new TakipDosyasiSatirVm
                {
                    TakipDosyasiID = d.TakipDosyasiID,
                    Ad = d.Ad,
                    TedarikciAdi = d.TedarikciAdi,
                    Tur = d.Tur,
                    Durum = d.Durum,
                    IhaleNo = d.IhaleNo,
                    KotaKodu = d.KotaKodu,
                    BaslangicTarihi = d.BaslangicTarihi,
                    BitisTarihi = d.BitisTarihi,
                    Kurumlar = d.Kurumlar.Select(k => k.HospitalName).OrderBy(x => x, StringComparer.Create(TR, true)).ToList(),
                    SozlesmeSayisi = d.Sozlesmeler.Count,
                    KalemSayisi = d.Sozlesmeler.Sum(),
                    CihazSayisi = yerler.Values.Count(y => y.DosyaID == d.TakipDosyasiID
                        || (y.DosyaID == null && y.TedarikciID == d.TedarikciID && kurumIdler.Contains(y.HospitalID)))
                };
                foreach (var k in plan.Where(k => k.DosyaID == d.TakipDosyasiID && FaturaPlani.Yururlukte(k.Bas, k.Bit, bugun)))
                    s.AylikBeklenen.Ekle(k.ParaBirimi, k.AylikEsdeger);

                if (d.Durum != TakipDosyasiDurum.Kapandi)
                {
                    if (d.Kurumlar.Count == 0) s.Eksikler.Add("Kurum seçilmemiş");
                    if (d.Sozlesmeler.Count == 0) s.Eksikler.Add("Sözleşme yok");
                    else if (d.Sozlesmeler.Any(n => n == 0)) s.Eksikler.Add($"{d.Sozlesmeler.Count(n => n == 0)} sözleşmede kalem yok");
                    var shipsiz = d.Kurumlar.Count(k => !musteriNolu.Contains((d.TedarikciID, k.HospitalID)));
                    if (shipsiz > 0 && d.ShipToGerekli) s.Eksikler.Add($"{shipsiz} kurumun Ship-to numarası yok");
                    if (d.BitisTarihi.HasValue) s.KalanGun = (d.BitisTarihi.Value.Date - bugun).Days;
                }
                vm.Dosyalar.Add(s);
            }

            var aktifler = vm.Dosyalar.Where(d => d.Durum == TakipDosyasiDurum.Aktif).ToList();
            vm.AktifDosya = aktifler.Count;
            vm.KurumSayisi = dosyalar.Where(d => d.Durum == TakipDosyasiDurum.Aktif)
                                     .SelectMany(d => d.Kurumlar.Select(k => k.HospitalID)).Distinct().Count();
            vm.YerlesikCihaz = yerler.Values.Count(y => !tedarikciId.HasValue || y.TedarikciID == tedarikciId);
            foreach (var d in aktifler)
                foreach (var (pb, t) in d.AylikBeklenen) vm.AylikBeklenen.Ekle(pb, t);
            vm.EksikTanimli = vm.Dosyalar.Count(d => d.Eksikler.Count > 0);
            return vm;
        }

        public async Task<TakipDosyasiFormVm?> DosyaFormAsync(int? id, CancellationToken ct = default)
        {
            TakipDosyasiFormVm vm;
            if (id.HasValue && id.Value > 0)
            {
                var d = await _db.TakipDosyalari.AsNoTracking().Include(x => x.Kurumlar)
                    .FirstOrDefaultAsync(x => x.TakipDosyasiID == id.Value, ct);
                if (d == null) return null;
                vm = new TakipDosyasiFormVm
                {
                    TakipDosyasiID = d.TakipDosyasiID,
                    Ad = d.Ad,
                    TedarikciID = d.TedarikciID,
                    Tur = d.Tur,
                    Durum = d.Durum,
                    KotaID = d.KotaID,
                    IhaleNo = d.IhaleNo,
                    BaslangicTarihi = d.BaslangicTarihi,
                    BitisTarihi = d.BitisTarihi,
                    Sorumlu = d.Sorumlu,
                    Aciklama = d.Aciklama,
                    HospitalIDler = d.Kurumlar.Select(k => k.HospitalID).ToList()
                };
            }
            else
            {
                vm = new TakipDosyasiFormVm { TedarikciID = await VarsayilanTedarikciAsync(ct) };
            }
            await SeceneklerDoldurAsync(vm, ct);
            return vm;
        }

        public async Task SeceneklerDoldurAsync(TakipDosyasiFormVm vm, CancellationToken ct = default)
        {
            vm.Tedarikciler = await TedarikcilerAsync(vm.TedarikciID, ct);
            vm.Hastaneler = await HastanelerAsync(vm.HospitalIDler, ct);
            vm.Kotalar = await KotalarAsync(ct);
            vm.HastaneIhaleNolari = await HastaneIhaleNolariAsync(ct);
        }

        /// <summary>Hastane kartındaki ihale no; yoksa Hastane Birimleri'ndeki ilk dolu ihale kayıt no.</summary>
        private async Task<Dictionary<int, string>> HastaneIhaleNolariAsync(CancellationToken ct)
        {
            var kart = await _db.Hospitals.AsNoTracking()
                .Where(h => h.IhaleNumarasi != null && h.IhaleNumarasi != "")
                .Select(h => new { h.HospitalID, No = h.IhaleNumarasi! })
                .ToListAsync(ct);
            var birim = await _db.HospitalBirimler.AsNoTracking()
                .Where(hb => hb.Aktif && hb.IhaleKayitNo != null && hb.IhaleKayitNo != "")
                .Select(hb => new { hb.HospitalID, No = hb.IhaleKayitNo! })
                .ToListAsync(ct);
            var s = kart.GroupBy(x => x.HospitalID).ToDictionary(g => g.Key, g => g.First().No.Trim());
            foreach (var g in birim.GroupBy(x => x.HospitalID))
                s.TryAdd(g.Key, g.Select(x => x.No.Trim()).Distinct().First());
            return s;
        }

        public async Task<CtSonuc> DosyaKaydetAsync(TakipDosyasiFormVm vm, string? kullanici, CancellationToken ct = default)
        {
            var sonuc = new CtSonuc();
            var ad = Bosalt(vm.Ad);
            if (ad == null) sonuc.Hatalar.Add("Dosya adı zorunlu.");
            if (!await _db.Tedarikciler.AnyAsync(t => t.TedarikciID == vm.TedarikciID, ct)) sonuc.Hatalar.Add("Tedarikçi seçin.");
            if (vm.KotaID.HasValue && !await _db.Kotalar.AnyAsync(k => k.KotaID == vm.KotaID, ct)) sonuc.Hatalar.Add("Seçilen kota bulunamadı.");
            if (vm.BaslangicTarihi.HasValue && vm.BitisTarihi.HasValue && vm.BitisTarihi < vm.BaslangicTarihi)
                sonuc.Hatalar.Add("Bitiş tarihi başlangıçtan önce olamaz.");
            if (!Enum.IsDefined(vm.Tur)) sonuc.Hatalar.Add("Dosya türü geçersiz.");
            if (!Enum.IsDefined(vm.Durum)) sonuc.Hatalar.Add("Durum geçersiz.");

            var kurumlar = (vm.HospitalIDler ?? new()).Where(i => i > 0).Distinct().ToList();
            var gecerli = await _db.Hospitals.Where(h => kurumlar.Contains(h.HospitalID)).Select(h => h.HospitalID).ToListAsync(ct);
            if (gecerli.Count != kurumlar.Count) sonuc.Hatalar.Add("Seçilen kurumlardan biri bulunamadı.");
            if (!sonuc.Basarili) return sonuc;

            TakipDosyasi d;
            if (vm.Yeni)
            {
                d = new TakipDosyasi { OlusturanAd = kullanici, OlusturmaTarihi = DateTime.Now };
                _db.TakipDosyalari.Add(d);
            }
            else
            {
                d = await _db.TakipDosyalari.Include(x => x.Kurumlar).FirstOrDefaultAsync(x => x.TakipDosyasiID == vm.TakipDosyasiID, ct)
                    ?? throw new InvalidOperationException("Dosya bulunamadı.");
                d.GuncellemeTarihi = DateTime.Now;
                d.GuncelleyenAd = kullanici;

                if (d.TedarikciID != vm.TedarikciID)
                {
                    var cihazli = await _db.SozlesmeKalemleri.AnyAsync(k => k.Sozlesme!.TakipDosyasiID == d.TakipDosyasiID && k.CihazID != null, ct);
                    if (cihazli) return CtSonuc.Hata("Sözleşme kalemlerine cihaz bağlı olduğu için tedarikçi değiştirilemez.");
                }
            }

            d.Ad = ad!;
            d.TedarikciID = vm.TedarikciID;
            d.Tur = vm.Tur;
            d.Durum = vm.Durum;
            d.KotaID = vm.KotaID;
            d.IhaleNo = Bosalt(vm.IhaleNo);
            d.BaslangicTarihi = vm.BaslangicTarihi?.Date;
            d.BitisTarihi = vm.BitisTarihi?.Date;
            d.Sorumlu = Bosalt(vm.Sorumlu);
            d.Aciklama = Bosalt(vm.Aciklama);

            foreach (var k in d.Kurumlar.Where(k => !kurumlar.Contains(k.HospitalID)).ToList())
                d.Kurumlar.Remove(k);
            foreach (var h in kurumlar.Where(h => d.Kurumlar.All(k => k.HospitalID != h)))
                d.Kurumlar.Add(new TakipDosyasiKurum { HospitalID = h });

            await _db.SaveChangesAsync(ct);
            sonuc.Id = d.TakipDosyasiID;
            if (kurumlar.Count == 0) sonuc.Uyarilar.Add("Dosyaya kurum seçilmedi; faturalar kuruma bağlanamaz.");
            return sonuc;
        }

        public async Task<TakipDosyasiDetayVm?> DosyaDetayAsync(int id, DateTime? takvimBaslangic, CancellationToken ct = default)
        {
            var d = await _db.TakipDosyalari.AsNoTracking()
                .Include(x => x.Tedarikci)
                .Include(x => x.Kota)
                .Include(x => x.Kurumlar).ThenInclude(k => k.Hospital)
                .Include(x => x.Sozlesmeler).ThenInclude(s => s.Kalemler).ThenInclude(k => k.Hospital)
                .Include(x => x.Sozlesmeler).ThenInclude(s => s.Kalemler).ThenInclude(k => k.Cihaz)
                .AsSplitQuery()
                .FirstOrDefaultAsync(x => x.TakipDosyasiID == id, ct);
            if (d == null) return null;

            var bugun = Bugun;
            var buAy = FaturaPlani.AyBasi(bugun);
            var vm = new TakipDosyasiDetayVm
            {
                TakipDosyasiID = d.TakipDosyasiID,
                Ad = d.Ad,
                TedarikciID = d.TedarikciID,
                TedarikciAdi = d.Tedarikci?.Ad ?? "",
                Tur = d.Tur,
                Durum = d.Durum,
                IhaleNo = d.IhaleNo,
                KotaID = d.KotaID,
                KotaAdi = d.Kota == null ? null : (string.IsNullOrWhiteSpace(d.Kota.KotaKodu) ? d.Kota.IsAdi : d.Kota.KotaKodu + " · " + d.Kota.IsAdi),
                BaslangicTarihi = d.BaslangicTarihi,
                BitisTarihi = d.BitisTarihi,
                Sorumlu = d.Sorumlu,
                Aciklama = d.Aciklama,
                SonGuncelleme = d.GuncellemeTarihi.HasValue
                    ? $"{Tarih(d.GuncellemeTarihi.Value)} · {d.GuncelleyenAd}"
                    : $"{Tarih(d.OlusturmaTarihi)} · {d.OlusturanAd}",
                TakvimBaslangic = FaturaPlani.AyBasi(takvimBaslangic ?? buAy)
            };

            var plan = await PlanKalemleriAsync(id, null, taslakDahil: true, ct);
            var planD = plan.ToDictionary(k => k.KalemID);
            var yururlukte = plan.Where(k => FaturaPlani.Yururlukte(k.Bas, k.Bit, bugun)).ToList();
            foreach (var k in yururlukte) vm.AylikBeklenen.Ekle(k.ParaBirimi, k.AylikEsdeger);

            // Kurumlar
            var kurumIdler = d.Kurumlar.Select(k => k.HospitalID).ToHashSet();
            var musteriNolar = await _db.TedarikciMusteriNolari.AsNoTracking()
                .Where(m => m.TedarikciID == d.TedarikciID && m.HospitalID != null && kurumIdler.Contains(m.HospitalID.Value))
                .Select(m => new { HospitalID = m.HospitalID!.Value, m.MusteriNo })
                .ToListAsync(ct);
            var yerler = await GuncelYerlerAsync(ct);
            var dosyaCihazlari = yerler.Values.Where(y => y.DosyaID == id
                || (y.DosyaID == null && y.TedarikciID == d.TedarikciID && kurumIdler.Contains(y.HospitalID))).ToList();

            foreach (var k in d.Kurumlar.OrderBy(k => k.Hospital?.HospitalName, StringComparer.Create(TR, true)))
            {
                var kv = new DosyaKurumVm
                {
                    HospitalID = k.HospitalID,
                    Ad = k.Hospital?.HospitalName ?? "",
                    MusteriNolar = musteriNolar.Where(m => m.HospitalID == k.HospitalID).Select(m => m.MusteriNo).OrderBy(x => x).ToList(),
                    CihazSayisi = dosyaCihazlari.Count(y => y.HospitalID == k.HospitalID)
                };
                foreach (var p in yururlukte.Where(p => p.HospitalID == k.HospitalID)) kv.AylikBeklenen.Ekle(p.ParaBirimi, p.AylikEsdeger);
                vm.Kurumlar.Add(kv);
            }

            // Sözleşmeler
            foreach (var s in d.Sozlesmeler.OrderBy(s => s.BaslangicTarihi).ThenBy(s => s.SapSozlesmeNo))
            {
                var so = new SozlesmeOzetVm
                {
                    SozlesmeID = s.SozlesmeID,
                    SapSozlesmeNo = s.SapSozlesmeNo,
                    ProformaNo = s.ProformaNo,
                    ProformaTarihi = s.ProformaTarihi,
                    BaslangicTarihi = s.BaslangicTarihi,
                    BitisTarihi = s.BitisTarihi,
                    FaturaMusteriNo = s.FaturaMusteriNo,
                    VadeGun = s.VadeGun,
                    Dogrulanmadi = s.FaturadanOlustu && !s.DogrulamaTarihi.HasValue,
                    DogrulamaBilgi = s.DogrulamaTarihi.HasValue ? $"{Tarih(s.DogrulamaTarihi.Value)} · {s.DogrulayanAd}" : null,
                    ParaBirimi = s.ParaBirimi,
                    Aciklama = s.Aciklama
                };
                foreach (var k in s.Kalemler.OrderBy(k => k.Sira))
                {
                    var p = planD[k.SozlesmeKalemID];
                    so.Kalemler.Add(new SozlesmeKalemSatirVm
                    {
                        SozlesmeKalemID = k.SozlesmeKalemID,
                        Sira = k.Sira,
                        BedelTuru = k.BedelTuru,
                        MalzemeKodu = k.MalzemeKodu,
                        Tanim = k.Tanim,
                        HastaneAdi = p.HastaneAdi,
                        CihazID = k.CihazID,
                        CihazSeri = k.Cihaz?.SeriNo,
                        CihazModel = k.Cihaz?.Model,
                        Miktar = k.Miktar,
                        BirimTutar = k.BirimTutar,
                        DonemTutari = p.DonemTutari,
                        Siklik = k.Siklik,
                        Baslangic = p.Bas,
                        Bitis = p.Bit,
                        Gecmis = p.Bit.HasValue && FaturaPlani.AyBasi(p.Bit.Value) < buAy,
                        Gelecek = FaturaPlani.AyBasi(p.Bas) > buAy,
                        AylikEsdeger = p.AylikEsdeger
                    });
                }
                so.AylikBeklenen = yururlukte.Where(p => p.SozlesmeID == s.SozlesmeID).Sum(p => p.AylikEsdeger);
                vm.Sozlesmeler.Add(so);
            }

            // Cihazlar
            var cihazIdler = dosyaCihazlari.Select(y => y.CihazID).ToList();
            var kalemSayilari = await _db.SozlesmeKalemleri.AsNoTracking()
                .Where(k => k.CihazID != null && cihazIdler.Contains(k.CihazID.Value))
                .GroupBy(k => k.CihazID!.Value).Select(g => new { g.Key, N = g.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.N, ct);
            var cihazlar = await _db.Cihazlar.AsNoTracking().Where(c => cihazIdler.Contains(c.CihazID))
                .Select(c => new { c.CihazID, c.SeriNo, c.Model, c.MalzemeKodu, c.Tur, c.Aktif, TedarikciAdi = c.Tedarikci!.Ad })
                .ToListAsync(ct);
            foreach (var c in cihazlar)
            {
                var y = yerler[c.CihazID];
                vm.Cihazlar.Add(new CtCihazSatirVm
                {
                    CihazID = c.CihazID,
                    SeriNo = c.SeriNo,
                    Model = c.Model,
                    MalzemeKodu = c.MalzemeKodu,
                    Tur = c.Tur,
                    Aktif = c.Aktif,
                    TedarikciAdi = c.TedarikciAdi,
                    HospitalID = y.HospitalID,
                    HastaneAdi = y.HastaneAdi,
                    Mulkiyet = y.Mulkiyet,
                    YerlesimBaslangic = y.Bas,
                    Konum = y.Konum,
                    TakipDosyasiID = y.DosyaID,
                    DosyaAdi = y.DosyaAdi,
                    PlanKalemSayisi = kalemSayilari.TryGetValue(c.CihazID, out var n) ? n : 0
                });
            }
            vm.Cihazlar = vm.Cihazlar.OrderBy(c => c.HastaneAdi, StringComparer.Create(TR, true)).ThenBy(c => c.Model).ThenBy(c => c.SeriNo).ToList();

            vm.Takvim = TabloKur(plan, vm.TakvimBaslangic, 12, kalemli: true);

            // Eksikler
            if (d.Durum != TakipDosyasiDurum.Kapandi)
            {
                if (vm.Kurumlar.Count == 0) vm.Eksikler.Add("Dosyaya kurum seçilmemiş.");
                foreach (var k in vm.Kurumlar.Where(k => k.MusteriNolar.Count == 0 && (vm.Sozlesmeler.Count == 0 || vm.Sozlesmeler.Any(z => string.IsNullOrEmpty(z.FaturaMusteriNo)))))
                    vm.Eksikler.Add($"{k.Ad} için {vm.TedarikciAdi} müşteri numarası (Ship-to) tanımlı değil; faturalar bu kuruma bağlanamaz.");
                if (vm.Sozlesmeler.Count == 0) vm.Eksikler.Add("Sözleşme eklenmemiş; beklenen fatura hesaplanamaz.");
                foreach (var s in vm.Sozlesmeler.Where(s => s.Kalemler.Count == 0))
                    vm.Eksikler.Add($"SAP {s.SapSozlesmeNo} sözleşmesinde kalem yok.");
                if (vm.Kurumlar.Count > 1)
                {
                    var kurumsuz = plan.Count(p => !p.HospitalID.HasValue);
                    if (kurumsuz > 0) vm.Eksikler.Add($"{kurumsuz} kalemde kurum seçilmemiş (dosyada birden çok kurum var).");
                }
                foreach (var p in yururlukte.Where(p => p.CihazID.HasValue && p.HospitalID.HasValue))
                {
                    if (!yerler.TryGetValue(p.CihazID!.Value, out var y))
                        vm.Eksikler.Add($"\"{p.Tanim}\" kalemindeki {p.Seri} seri cihaz şu an hiçbir kurumda görünmüyor.");
                    else if (y.HospitalID != p.HospitalID)
                        vm.Eksikler.Add($"\"{p.Tanim}\" kalemi {p.HastaneAdi} adına, ama {p.Seri} seri cihaz şu an {y.HastaneAdi} kurumunda.");
                }
                var plansizKira = vm.Cihazlar.Count(c => c.Mulkiyet == CihazMulkiyet.Kira && c.Aktif && c.PlanKalemSayisi == 0);
                if (plansizKira > 0 && vm.Sozlesmeler.Count > 0)
                    vm.Eksikler.Add($"{plansizKira} kiralık cihaz hiçbir sözleşme kalemine bağlı değil.");
            }
            vm.Birimler = await BirimSecenekleriAsync(ct);
            return vm;
        }

        public async Task<CtSonuc> DosyaSilAsync(int id, CancellationToken ct = default)
        {
            var d = await _db.TakipDosyalari.FirstOrDefaultAsync(x => x.TakipDosyasiID == id, ct);
            if (d == null) return CtSonuc.Hata("Dosya bulunamadı.");

            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            await _db.CihazYerlesimleri.Where(y => y.TakipDosyasiID == id)
                .ExecuteUpdateAsync(s => s.SetProperty(y => y.TakipDosyasiID, (int?)null), ct);
            _db.TakipDosyalari.Remove(d);
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return new CtSonuc { Id = id };
        }

        // ═══════════════════════════════════════════════════════════
        //  Sözleşme
        // ═══════════════════════════════════════════════════════════

        public async Task<SozlesmeFormVm?> SozlesmeFormAsync(int takipDosyasiId, int? sozlesmeId, CancellationToken ct = default)
        {
            SozlesmeFormVm vm;
            if (sozlesmeId.HasValue && sozlesmeId.Value > 0)
            {
                var s = await _db.Sozlesmeler.AsNoTracking().Include(x => x.Kalemler)
                    .FirstOrDefaultAsync(x => x.SozlesmeID == sozlesmeId.Value, ct);
                if (s == null) return null;
                vm = new SozlesmeFormVm
                {
                    SozlesmeID = s.SozlesmeID,
                    TakipDosyasiID = s.TakipDosyasiID,
                    SapSozlesmeNo = s.SapSozlesmeNo,
                    ProformaNo = s.ProformaNo,
                    ProformaTarihi = s.ProformaTarihi,
                    BaslangicTarihi = s.BaslangicTarihi,
                    BitisTarihi = s.BitisTarihi,
                    ParaBirimi = s.ParaBirimi,
                    FaturaMusteriNo = s.FaturaMusteriNo,
                    VadeGun = s.VadeGun,
                    Aciklama = s.Aciklama,
                    Kalemler = s.Kalemler.OrderBy(k => k.Sira).Select(k => new SozlesmeKalemFormVm
                    {
                        SozlesmeKalemID = k.SozlesmeKalemID,
                        BedelTuru = k.BedelTuru,
                        MalzemeKodu = k.MalzemeKodu,
                        Tanim = k.Tanim,
                        HospitalID = k.HospitalID,
                        CihazID = k.CihazID,
                        Miktar = k.Miktar.ToString("0.##", TR),
                        BirimTutar = k.BirimTutar.ToString("#,0.00##", TR),
                        Siklik = k.Siklik,
                        BaslangicTarihi = k.BaslangicTarihi,
                        BitisTarihi = k.BitisTarihi,
                        Aciklama = k.Aciklama
                    }).ToList()
                };
            }
            else
            {
                var dosya = await _db.TakipDosyalari.AsNoTracking().FirstOrDefaultAsync(x => x.TakipDosyasiID == takipDosyasiId, ct);
                if (dosya == null) return null;
                vm = new SozlesmeFormVm
                {
                    TakipDosyasiID = takipDosyasiId,
                    BaslangicTarihi = dosya.BaslangicTarihi,
                    BitisTarihi = dosya.BitisTarihi
                };
            }
            return await SozlesmeSecenekleriAsync(vm, ct) ? vm : null;
        }

        public async Task<bool> SozlesmeSecenekleriAsync(SozlesmeFormVm vm, CancellationToken ct = default)
        {
            var d = await _db.TakipDosyalari.AsNoTracking()
                .Where(x => x.TakipDosyasiID == vm.TakipDosyasiID)
                .Select(x => new { x.Ad, x.TedarikciID, TedarikciAdi = x.Tedarikci!.Ad, Kurumlar = x.Kurumlar.Select(k => k.HospitalID).ToList() })
                .FirstOrDefaultAsync(ct);
            if (d == null) return false;
            vm.DosyaAdi = d.Ad;
            vm.TedarikciAdi = d.TedarikciAdi;

            var secili = vm.Kalemler.Where(k => k.HospitalID.HasValue).Select(k => k.HospitalID!.Value).Concat(d.Kurumlar).ToList();
            var tum = await HastanelerAsync(secili, ct);
            vm.Hastaneler = tum.Where(h => d.Kurumlar.Contains(h.Id)).Select(h => h with { Ek = "dosya" })
                .Concat(tum.Where(h => !d.Kurumlar.Contains(h.Id))).ToList();

            var yerler = await GuncelYerlerAsync(ct);
            var seciliCihaz = vm.Kalemler.Where(k => k.CihazID.HasValue).Select(k => k.CihazID!.Value).ToList();
            var cihazlar = await _db.Cihazlar.AsNoTracking()
                .Where(c => c.TedarikciID == d.TedarikciID && (c.Aktif || seciliCihaz.Contains(c.CihazID)))
                .Select(c => new { c.CihazID, c.SeriNo, c.Model })
                .ToListAsync(ct);
            vm.Cihazlar = cihazlar
                .Select(c => new
                {
                    c,
                    yer = yerler.TryGetValue(c.CihazID, out var y) ? y : null
                })
                .OrderBy(x => x.yer != null && d.Kurumlar.Contains(x.yer.HospitalID) ? 0 : 1)
                .ThenBy(x => x.yer?.HastaneAdi ?? "￿", StringComparer.Create(TR, true))
                .ThenBy(x => x.c.Model).ThenBy(x => x.c.SeriNo)
                .Select(x => new CtSecenek(x.c.CihazID, x.c.SeriNo + " · " + x.c.Model, x.yer?.HastaneAdi))
                .ToList();
            return true;
        }

        public async Task<CtSonuc> SozlesmeKaydetAsync(SozlesmeFormVm vm, string? kullanici, CancellationToken ct = default)
        {
            var sonuc = new CtSonuc();
            var dosya = await _db.TakipDosyalari.AsNoTracking()
                .Where(x => x.TakipDosyasiID == vm.TakipDosyasiID)
                .Select(x => new { x.TedarikciID, KurumSayisi = x.Kurumlar.Count })
                .FirstOrDefaultAsync(ct);
            if (dosya == null) return CtSonuc.Hata("Takip dosyası bulunamadı.");

            var sap = (vm.SapSozlesmeNo ?? "").Trim().Replace(" ", "");
            if (sap.Length == 0) sonuc.Hatalar.Add("SAP sözleşme numarası zorunlu (faturadaki \"SAP Sözleşme #\" ile eşleşir).");
            else
            {
                var cakisan = await _db.Sozlesmeler.AsNoTracking()
                    .Where(s => s.SapSozlesmeNo == sap && s.SozlesmeID != (vm.SozlesmeID ?? 0)
                                && s.TakipDosyasi!.TedarikciID == dosya.TedarikciID)
                    .Select(s => s.TakipDosyasi!.Ad)
                    .FirstOrDefaultAsync(ct);
                if (cakisan != null) sonuc.Hatalar.Add($"SAP {sap} numaralı sözleşme zaten \"{cakisan}\" dosyasında kayıtlı.");
            }
            if (!vm.BaslangicTarihi.HasValue) sonuc.Hatalar.Add("Sözleşme başlangıç tarihi zorunlu.");
            if (vm.BaslangicTarihi.HasValue && vm.BitisTarihi.HasValue && vm.BitisTarihi < vm.BaslangicTarihi)
                sonuc.Hatalar.Add("Sözleşme bitişi başlangıçtan önce olamaz.");
            var pb = (vm.ParaBirimi ?? "USD").Trim().ToUpperInvariant();
            if (vm.VadeGun is < 0 or > 720) sonuc.Hatalar.Add("Vade 0 ile 720 gün arasında olmalı.");
            if (!ParaBirimleri.Contains(pb)) sonuc.Hatalar.Add("Para birimi USD, EUR ya da TRY olmalı.");

            // Kalemler
            var dolu = vm.Kalemler.Where(k => !k.Bos).ToList();
            var hastaneIdler = dolu.Where(k => k.HospitalID.HasValue).Select(k => k.HospitalID!.Value).Distinct().ToList();
            var gecerliHastane = (await _db.Hospitals.Where(h => hastaneIdler.Contains(h.HospitalID)).Select(h => h.HospitalID).ToListAsync(ct)).ToHashSet();
            var cihazIdler = dolu.Where(k => k.CihazID.HasValue).Select(k => k.CihazID!.Value).Distinct().ToList();
            var gecerliCihaz = (await _db.Cihazlar.Where(c => cihazIdler.Contains(c.CihazID) && c.TedarikciID == dosya.TedarikciID)
                .Select(c => c.CihazID).ToListAsync(ct)).ToHashSet();

            var okunan = new List<(SozlesmeKalemFormVm f, decimal miktar, decimal tutar)>();
            for (int i = 0; i < dolu.Count; i++)
            {
                var k = dolu[i];
                var no = $"{i + 1}. kalem";
                if (string.IsNullOrWhiteSpace(k.Tanim)) sonuc.Hatalar.Add($"{no}: tanım boş.");
                if (!FaturaPlani.SayiOku(k.BirimTutar, out var tutar) || !tutar.HasValue)
                    sonuc.Hatalar.Add($"{no}: dönem tutarı {(string.IsNullOrWhiteSpace(k.BirimTutar) ? "boş" : "okunamadı (\"" + k.BirimTutar + "\")")}.");
                else if (tutar < 0) sonuc.Hatalar.Add($"{no}: dönem tutarı eksi olamaz.");
                if (!FaturaPlani.SayiOku(k.Miktar, out var miktar)) sonuc.Hatalar.Add($"{no}: miktar okunamadı (\"{k.Miktar}\").");
                else if (miktar.HasValue && miktar <= 0) sonuc.Hatalar.Add($"{no}: miktar sıfırdan büyük olmalı.");
                if (!Enum.IsDefined(k.BedelTuru)) sonuc.Hatalar.Add($"{no}: bedel türü geçersiz.");
                if (!Enum.IsDefined(k.Siklik)) sonuc.Hatalar.Add($"{no}: sıklık geçersiz.");
                if (k.HospitalID.HasValue && !gecerliHastane.Contains(k.HospitalID.Value)) sonuc.Hatalar.Add($"{no}: kurum bulunamadı.");
                if (k.CihazID.HasValue && !gecerliCihaz.Contains(k.CihazID.Value)) sonuc.Hatalar.Add($"{no}: cihaz bu tedarikçide bulunamadı.");
                var kBas = k.BaslangicTarihi ?? vm.BaslangicTarihi;
                var kBit = k.BitisTarihi ?? vm.BitisTarihi;
                if (kBas.HasValue && kBit.HasValue && kBit < kBas) sonuc.Hatalar.Add($"{no}: bitiş başlangıçtan önce.");
                if ((k.MalzemeKodu ?? "").Trim().Length > 40) sonuc.Hatalar.Add($"{no}: malzeme kodu çok uzun.");
                if ((k.Tanim ?? "").Trim().Length > 250) sonuc.Hatalar.Add($"{no}: tanım 250 karakteri geçemez.");
                okunan.Add((k, miktar ?? 1m, tutar ?? 0m));
            }
            if (!sonuc.Basarili) return sonuc;

            Sozlesme s;
            if (vm.Yeni)
            {
                s = new Sozlesme { TakipDosyasiID = vm.TakipDosyasiID, OlusturanAd = kullanici, OlusturmaTarihi = DateTime.Now };
                _db.Sozlesmeler.Add(s);
            }
            else
            {
                s = await _db.Sozlesmeler.Include(x => x.Kalemler).FirstOrDefaultAsync(x => x.SozlesmeID == vm.SozlesmeID, ct)
                    ?? throw new InvalidOperationException("Sözleşme bulunamadı.");
                if (s.TakipDosyasiID != vm.TakipDosyasiID) return CtSonuc.Hata("Sözleşme bu dosyaya ait değil.");
                s.GuncellemeTarihi = DateTime.Now;
                s.GuncelleyenAd = kullanici;
            }

            s.SapSozlesmeNo = sap;
            s.ProformaNo = Bosalt(vm.ProformaNo);
            s.ProformaTarihi = vm.ProformaTarihi?.Date;
            s.BaslangicTarihi = vm.BaslangicTarihi!.Value.Date;
            s.BitisTarihi = vm.BitisTarihi?.Date;
            s.ParaBirimi = pb;
            s.FaturaMusteriNo = Bosalt(vm.FaturaMusteriNo);
            s.VadeGun = vm.VadeGun;
            s.Aciklama = Bosalt(vm.Aciklama);

            var kalanIdler = okunan.Where(o => o.f.SozlesmeKalemID > 0).Select(o => o.f.SozlesmeKalemID!.Value).ToHashSet();
            foreach (var eski in s.Kalemler.Where(k => !kalanIdler.Contains(k.SozlesmeKalemID)).ToList())
                s.Kalemler.Remove(eski);

            int sira = 0;
            foreach (var (f, miktar, tutar) in okunan)
            {
                var k = f.SozlesmeKalemID > 0 ? s.Kalemler.FirstOrDefault(x => x.SozlesmeKalemID == f.SozlesmeKalemID) : null;
                if (k == null) { k = new SozlesmeKalem(); s.Kalemler.Add(k); }
                var mal = Bosalt(f.MalzemeKodu);
                k.Sira = ++sira;
                k.BedelTuru = f.BedelTuru;
                k.MalzemeKodu = mal;
                k.MalzemeAnahtar = mal == null ? null : ReferansKodu.Normalize(mal);
                k.Tanim = f.Tanim!.Trim();
                k.HospitalID = f.HospitalID;
                k.CihazID = f.CihazID;
                k.Miktar = miktar;
                k.BirimTutar = tutar;
                k.Siklik = f.Siklik;
                k.BaslangicTarihi = f.BaslangicTarihi?.Date;
                k.BitisTarihi = f.BitisTarihi?.Date;
                k.Aciklama = Bosalt(f.Aciklama);
            }

            await _db.SaveChangesAsync(ct);
            sonuc.Id = s.SozlesmeID;
            if (okunan.Count == 0) sonuc.Uyarilar.Add("Sözleşme kalemsiz kaydedildi; beklenen fatura hesaplanmaz.");
            if (dosya.KurumSayisi > 1 && okunan.Any(o => !o.f.HospitalID.HasValue))
                sonuc.Uyarilar.Add("Bazı kalemlerde kurum seçilmedi; dosyada birden çok kurum olduğu için bu kalemler kuruma dağıtılamaz.");
            return sonuc;
        }

        public async Task<CtSonuc> SozlesmeSilAsync(int sozlesmeId, CancellationToken ct = default)
        {
            var s = await _db.Sozlesmeler.FirstOrDefaultAsync(x => x.SozlesmeID == sozlesmeId, ct);
            if (s == null) return CtSonuc.Hata("Sözleşme bulunamadı.");
            var dosyaId = s.TakipDosyasiID;
            _db.Sozlesmeler.Remove(s);
            await _db.SaveChangesAsync(ct);
            return new CtSonuc { Id = dosyaId };
        }

        public async Task KalemExcelOkuAsync(SozlesmeFormVm vm, Stream dosya, string dosyaAdi, CancellationToken ct = default)
        {
            var o = CihazTakipExcel.KalemOku(dosya);
            if (o.Hata != null) { vm.Hatalar.Add(o.Hata); return; }

            var d = await _db.TakipDosyalari.AsNoTracking()
                .Where(x => x.TakipDosyasiID == vm.TakipDosyasiID)
                .Select(x => new { x.TedarikciID })
                .FirstOrDefaultAsync(ct);
            if (d == null) { vm.Hatalar.Add("Takip dosyası bulunamadı."); return; }

            var adlar = await HastaneAdlariAsync(ct);
            var musteri = await _db.TedarikciMusteriNolari.AsNoTracking()
                .Where(m => m.TedarikciID == d.TedarikciID)
                .Select(m => new { m.Anahtar, m.HospitalID })
                .ToDictionaryAsync(m => m.Anahtar, m => m.HospitalID, ct);
            var seriler = await _db.Cihazlar.AsNoTracking()
                .Where(c => c.TedarikciID == d.TedarikciID)
                .Select(c => new { c.SeriAnahtar, c.CihazID })
                .ToDictionaryAsync(c => c.SeriAnahtar, c => c.CihazID, ct);

            var kalemler = new List<SozlesmeKalemFormVm>();
            foreach (var r in o.Satirlar)
            {
                var no = $"Satır {r.Satir}";
                var k = new SozlesmeKalemFormVm
                {
                    MalzemeKodu = Bosalt(r.Malzeme),
                    Tanim = Bosalt(r.Tanim),
                    Miktar = Bosalt(r.Miktar),
                    BirimTutar = Bosalt(r.Tutar),
                    BaslangicTarihi = r.Baslangic,
                    BitisTarihi = r.Bitis,
                    Aciklama = Bosalt(r.Aciklama)
                };
                if (k.BirimTutar != null && FaturaPlani.SayiOku(k.BirimTutar, out var t) && t.HasValue)
                    k.BirimTutar = t.Value.ToString("#,0.00##", TR);
                if (k.Miktar != null && FaturaPlani.SayiOku(k.Miktar, out var m) && m.HasValue)
                    k.Miktar = m.Value.ToString("0.##", TR);

                var bt = CihazTakipAdlar.BedelTuruOku(r.Bedel);
                if (bt.HasValue && !Enum.IsDefined(bt.Value)) { vm.Uyarilar.Add($"{no}: bedel türü \"{r.Bedel}\" tanınmadı, AOS alındı."); bt = null; }
                k.BedelTuru = bt ?? BedelTuru.Aos;

                var sk = CihazTakipAdlar.SiklikOku(r.Siklik);
                if (sk.HasValue && !Enum.IsDefined(sk.Value)) { vm.Uyarilar.Add($"{no}: sıklık \"{r.Siklik}\" tanınmadı, Aylık alındı."); sk = null; }
                k.Siklik = sk ?? FaturaSikligi.Aylik;

                if (r.TarihHatali) vm.Uyarilar.Add($"{no}: tarih okunamadı, boş bırakıldı (sözleşme tarihleri geçerli).");

                var (hid, hHata) = KurumCoz(r.Hastane, r.MusteriNo, adlar, musteri);
                if (hHata != null) vm.Uyarilar.Add($"{no}: {hHata} Kurum boş bırakıldı.");
                k.HospitalID = hid;

                var seri = FaturaPlani.SeriAnahtar(r.Seri);
                if (seri.Length > 0)
                {
                    if (seriler.TryGetValue(seri, out var cid)) k.CihazID = cid;
                    else vm.Uyarilar.Add($"{no}: {r.Seri} seri numaralı cihaz tanımlı değil; önce Cihazlar ekranından ekleyin. Cihaz boş bırakıldı.");
                }
                kalemler.Add(k);
            }

            vm.Kalemler = kalemler;
            vm.KaynakDosya = dosyaAdi;
            await SozlesmeSecenekleriAsync(vm, ct);
        }

        // Ad (normalize) → hastane; aynı ada sahip iki hastane varsa belirsiz sayılır
        private async Task<Dictionary<string, int?>> HastaneAdlariAsync(CancellationToken ct)
        {
            var l = await _db.Hospitals.AsNoTracking().Select(h => new { h.HospitalID, h.HospitalName }).ToListAsync(ct);
            return l.GroupBy(h => ReferansKodu.AdNormalize(h.HospitalName))
                    .Where(g => g.Key.Length > 0)
                    .ToDictionary(g => g.Key, g => g.Count() == 1 ? g.First().HospitalID : (int?)null);
        }

        private static (int? id, string? hata) KurumCoz(string? hastane, string? musteriNo,
            Dictionary<string, int?> adlar, Dictionary<string, int?> musteri)
        {
            int? adId = null, noId = null;
            var a = ReferansKodu.AdNormalize(hastane);
            if (a.Length > 0)
            {
                if (!adlar.TryGetValue(a, out adId)) return (null, $"\"{hastane}\" adında hastane yok.");
                if (!adId.HasValue) return (null, $"\"{hastane}\" adıyla birden çok hastane var.");
            }
            var n = FaturaPlani.MusteriNoAnahtar(musteriNo);
            if (n.Length > 0)
            {
                if (!musteri.TryGetValue(n, out noId))
                {
                    if (adId.HasValue) return (adId, null);   // ad yeterli, numara henüz eşleşmede yok
                    return (null, $"{musteriNo} müşteri numarası Müşteri No Eşleşmeleri'nde yok.");
                }
                if (!noId.HasValue)
                {
                    if (adId.HasValue) return (adId, null);
                    return (null, $"{musteriNo} müşteri numarası henüz bir hastaneye bağlanmamış.");
                }
                if (adId.HasValue && adId != noId) return (null, $"\"{hastane}\" ile {musteriNo} müşteri numarası farklı hastaneleri gösteriyor.");
            }
            return (adId ?? noId, null);
        }

        // ═══════════════════════════════════════════════════════════
        //  Faturalama planı (tüm dosyalar)
        // ═══════════════════════════════════════════════════════════

        public async Task<FaturalamaPlaniVm> PlanAsync(int yil, int? tedarikciId, int? hospitalId, bool kalemli, CancellationToken ct = default)
        {
            if (yil < 2000 || yil > 2100) yil = Bugun.Year;
            var vm = new FaturalamaPlaniVm
            {
                Yil = yil,
                TedarikciID = tedarikciId,
                HospitalID = hospitalId,
                Kalemli = kalemli,
                Tedarikciler = await TedarikcilerAsync(tedarikciId, ct)
            };

            var plan = await PlanKalemleriAsync(null, tedarikciId, taslakDahil: false, ct);
            var hastaneIdler = plan.Where(p => p.HospitalID.HasValue).Select(p => p.HospitalID!.Value).Distinct().ToList();
            vm.Hastaneler = (await HastanelerAsync(hastaneIdler, ct)).Where(h => hastaneIdler.Contains(h.Id)).ToList();
            if (hospitalId.HasValue) plan = plan.Where(p => p.HospitalID == hospitalId).ToList();
            vm.TanimsizKurum = plan.Count(p => !p.HospitalID.HasValue);
            vm.Tablo = TabloKur(plan, new DateTime(yil, 1, 1), 12, kalemli);
            return vm;
        }

        // ═══════════════════════════════════════════════════════════
        //  Cihaz
        // ═══════════════════════════════════════════════════════════

        public async Task<CtCihazListeVm> CihazlarAsync(int? tedarikciId, int? hospitalId, CancellationToken ct = default)
        {
            var vm = new CtCihazListeVm
            {
                TedarikciID = tedarikciId,
                HospitalID = hospitalId,
                Tedarikciler = await TedarikcilerAsync(tedarikciId, ct)
            };

            var q = _db.Cihazlar.AsNoTracking().AsQueryable();
            if (tedarikciId.HasValue) q = q.Where(c => c.TedarikciID == tedarikciId.Value);
            var cihazlar = await q.Select(c => new { c.CihazID, c.SeriNo, c.Model, c.MalzemeKodu, c.Tur, c.Aktif, TedarikciAdi = c.Tedarikci!.Ad })
                .ToListAsync(ct);
            var yerler = await GuncelYerlerAsync(ct);
            var kalemSayilari = await _db.SozlesmeKalemleri.AsNoTracking()
                .Where(k => k.CihazID != null)
                .GroupBy(k => k.CihazID!.Value).Select(g => new { g.Key, N = g.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.N, ct);

            var hastaneIdler = yerler.Values.Select(y => y.HospitalID).Distinct().ToList();
            vm.Hastaneler = (await HastanelerAsync(hastaneIdler, ct)).Where(h => hastaneIdler.Contains(h.Id)).ToList();

            foreach (var c in cihazlar)
            {
                yerler.TryGetValue(c.CihazID, out var y);
                if (hospitalId.HasValue && y?.HospitalID != hospitalId) continue;
                vm.Cihazlar.Add(new CtCihazSatirVm
                {
                    CihazID = c.CihazID,
                    SeriNo = c.SeriNo,
                    Model = c.Model,
                    MalzemeKodu = c.MalzemeKodu,
                    Tur = c.Tur,
                    Aktif = c.Aktif,
                    TedarikciAdi = c.TedarikciAdi,
                    HospitalID = y?.HospitalID,
                    HastaneAdi = y?.HastaneAdi,
                    Mulkiyet = y?.Mulkiyet,
                    YerlesimBaslangic = y?.Bas,
                    Konum = y?.Konum,
                    TakipDosyasiID = y?.DosyaID,
                    DosyaAdi = y?.DosyaAdi,
                    PlanKalemSayisi = kalemSayilari.TryGetValue(c.CihazID, out var n) ? n : 0
                });
            }

            vm.Cihazlar = vm.Cihazlar
                .OrderBy(c => c.Aktif ? 0 : 1)
                .ThenBy(c => c.HastaneAdi ?? "￿", StringComparer.Create(TR, true))
                .ThenBy(c => c.Model).ThenBy(c => c.SeriNo).ToList();
            var aktif = vm.Cihazlar.Where(c => c.Aktif).ToList();
            vm.Toplam = aktif.Count;
            vm.Kira = aktif.Count(c => c.Mulkiyet == CihazMulkiyet.Kira);
            vm.Satis = aktif.Count(c => c.Mulkiyet == CihazMulkiyet.Satis);
            vm.Bosta = aktif.Count(c => !c.HospitalID.HasValue);
            vm.PlansizKira = aktif.Count(c => c.Mulkiyet == CihazMulkiyet.Kira && c.PlanKalemSayisi == 0);
            return vm;
        }

        public async Task<CtCihazFormVm?> CihazFormAsync(int? id, int? hospitalId, int? takipDosyasiId, CancellationToken ct = default)
        {
            CtCihazFormVm vm;
            if (id.HasValue && id.Value > 0)
            {
                var c = await _db.Cihazlar.AsNoTracking().FirstOrDefaultAsync(x => x.CihazID == id.Value, ct);
                if (c == null) return null;
                vm = new CtCihazFormVm
                {
                    CihazID = c.CihazID,
                    TedarikciID = c.TedarikciID,
                    SeriNo = c.SeriNo,
                    Model = c.Model,
                    MalzemeKodu = c.MalzemeKodu,
                    Tur = c.Tur,
                    Aciklama = c.Aciklama,
                    Aktif = c.Aktif
                };
            }
            else
            {
                vm = new CtCihazFormVm
                {
                    TedarikciID = await VarsayilanTedarikciAsync(ct),
                    HospitalID = hospitalId,
                    TakipDosyasiID = takipDosyasiId,
                    BaslangicTarihi = Bugun
                };
                if (takipDosyasiId.HasValue)
                {
                    var ted = await _db.TakipDosyalari.Where(d => d.TakipDosyasiID == takipDosyasiId).Select(d => (int?)d.TedarikciID).FirstOrDefaultAsync(ct);
                    if (ted.HasValue) vm.TedarikciID = ted.Value;
                }
            }
            await SeceneklerDoldurAsync(vm, ct);
            return vm;
        }

        public async Task SeceneklerDoldurAsync(CtCihazFormVm vm, CancellationToken ct = default)
        {
            vm.Tedarikciler = await TedarikcilerAsync(vm.TedarikciID, ct);
            vm.Hastaneler = await HastanelerAsync(vm.HospitalID.HasValue ? new[] { vm.HospitalID.Value } : null, ct);
            vm.Dosyalar = await DosyaSecenekleriAsync(null, ct);
            vm.Birimler = await BirimSecenekleriAsync(ct);
        }

        /// <summary>Aktif birimler ve her hastanenin Hastane Birimleri'nde aktif kayıtlı birimleri.</summary>
        private async Task<CtBirimSecenekleri> BirimSecenekleriAsync(CancellationToken ct)
        {
            var birimler = await _db.Birimler.AsNoTracking()
                .Where(b => b.Aktif)
                .OrderBy(b => b.BirimAdi)
                .Select(b => new { b.Id, b.BirimAdi, b.BirimKodu })
                .ToListAsync(ct);
            var eslesme = await _db.HospitalBirimler.AsNoTracking()
                .Where(hb => hb.Aktif)
                .Select(hb => new { hb.HospitalID, hb.BirimId })
                .ToListAsync(ct);
            return new CtBirimSecenekleri
            {
                Tumu = birimler.Select(b => new CtSecenek(b.Id, b.BirimAdi, b.BirimKodu)).ToList(),
                HastaneBirimleri = eslesme.GroupBy(x => x.HospitalID).ToDictionary(g => g.Key, g => g.Select(x => x.BirimId).Distinct().ToList())
            };
        }

        private async Task<string?> BirimDogrulaAsync(int? birimId, CancellationToken ct)
        {
            if (birimId is not > 0) return null;
            return await _db.Birimler.AnyAsync(b => b.Id == birimId.Value, ct) ? null : "Birim bulunamadı.";
        }

        public async Task<CtSonuc> CihazKaydetAsync(CtCihazFormVm vm, string? kullanici, CancellationToken ct = default)
        {
            var sonuc = new CtSonuc();
            var seri = Bosalt(vm.SeriNo);
            var anahtar = FaturaPlani.SeriAnahtar(seri);
            var model = Bosalt(vm.Model);
            if (anahtar.Length == 0) sonuc.Hatalar.Add("Seri numarası zorunlu.");
            if (model == null) sonuc.Hatalar.Add("Model zorunlu.");
            if (!Enum.IsDefined(vm.Tur)) sonuc.Hatalar.Add("Cihaz türü geçersiz.");
            if (!await _db.Tedarikciler.AnyAsync(t => t.TedarikciID == vm.TedarikciID, ct)) sonuc.Hatalar.Add("Tedarikçi seçin.");
            if (anahtar.Length > 0)
            {
                var kayitli = await _db.Cihazlar.AsNoTracking()
                    .Where(c => c.TedarikciID == vm.TedarikciID && c.SeriAnahtar == anahtar && c.CihazID != (vm.CihazID ?? 0))
                    .Select(c => c.Model).FirstOrDefaultAsync(ct);
                if (kayitli != null) sonuc.Hatalar.Add($"{seri} seri numaralı cihaz zaten kayıtlı ({kayitli}).");
            }
            if (vm.Yeni && vm.HospitalID.HasValue)
            {
                if (!await _db.Hospitals.AnyAsync(h => h.HospitalID == vm.HospitalID, ct)) sonuc.Hatalar.Add("Kurum bulunamadı.");
                if (!Enum.IsDefined(vm.Mulkiyet)) sonuc.Hatalar.Add("Mülkiyet geçersiz.");
                if (vm.TakipDosyasiID.HasValue && !await _db.TakipDosyalari.AnyAsync(d => d.TakipDosyasiID == vm.TakipDosyasiID && d.TedarikciID == vm.TedarikciID, ct))
                    sonuc.Hatalar.Add("Takip dosyası bulunamadı ya da başka tedarikçiye ait.");
                if (await BirimDogrulaAsync(vm.BirimId, ct) is string bh) sonuc.Hatalar.Add(bh);
            }
            if (!sonuc.Basarili) return sonuc;

            Cihaz c;
            if (vm.Yeni)
            {
                c = new Cihaz { OlusturanAd = kullanici, OlusturmaTarihi = DateTime.Now };
                _db.Cihazlar.Add(c);
                if (vm.HospitalID.HasValue)
                    c.Yerlesimler.Add(new CihazYerlesim
                    {
                        HospitalID = vm.HospitalID.Value,
                        Mulkiyet = vm.Mulkiyet,
                        BaslangicTarihi = (vm.BaslangicTarihi ?? Bugun).Date,
                        BirimId = vm.BirimId is > 0 ? vm.BirimId : null,
                        Konum = Bosalt(vm.Konum),
                        TakipDosyasiID = vm.TakipDosyasiID,
                        OlusturanAd = kullanici
                    });
            }
            else
            {
                c = await _db.Cihazlar.FirstOrDefaultAsync(x => x.CihazID == vm.CihazID, ct)
                    ?? throw new InvalidOperationException("Cihaz bulunamadı.");
                if (c.TedarikciID != vm.TedarikciID && await _db.SozlesmeKalemleri.AnyAsync(k => k.CihazID == c.CihazID, ct))
                    return CtSonuc.Hata("Cihaz sözleşme kalemlerinde kullanıldığı için tedarikçisi değiştirilemez.");
                c.GuncellemeTarihi = DateTime.Now;
                c.GuncelleyenAd = kullanici;
            }

            c.TedarikciID = vm.TedarikciID;
            c.SeriNo = seri!;
            c.SeriAnahtar = anahtar;
            c.Model = model!;
            c.MalzemeKodu = Bosalt(vm.MalzemeKodu);
            c.Tur = vm.Tur;
            c.Aciklama = Bosalt(vm.Aciklama);
            c.Aktif = vm.Aktif;

            await _db.SaveChangesAsync(ct);
            sonuc.Id = c.CihazID;
            return sonuc;
        }

        public async Task<CtSonuc> CihazTopluEkleAsync(CtCihazTopluVm vm, string? kullanici, CancellationToken ct = default)
        {
            var sonuc = new CtSonuc();
            var dosya = await _db.TakipDosyalari.Include(d => d.Kurumlar).FirstOrDefaultAsync(d => d.TakipDosyasiID == vm.TakipDosyasiID, ct);
            if (dosya == null) return CtSonuc.Hata("Takip dosyası bulunamadı.");
            if (dosya.Kurumlar.All(k => k.HospitalID != vm.HospitalID)) return CtSonuc.Hata("Hastane bu dosyada kayıtlı değil.");
            var model = Bosalt(vm.Model);
            if (model == null) sonuc.Hatalar.Add("Model zorunlu.");
            else if (model.Length > 150) sonuc.Hatalar.Add("Model 150 karakteri geçemez.");
            if (!Enum.IsDefined(vm.Tur) || !Enum.IsDefined(vm.Mulkiyet)) sonuc.Hatalar.Add("Seçim geçersiz.");
            if (await BirimDogrulaAsync(vm.BirimId, ct) is string bh) sonuc.Hatalar.Add(bh);

            var seriler = (vm.Seriler ?? "").Split(new[] { '\n', '\r', ',', ';', '\t' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim()).Where(x => FaturaPlani.SeriAnahtar(x).Length > 0)
                .DistinctBy(FaturaPlani.SeriAnahtar).ToList();
            if (seriler.Count == 0) sonuc.Hatalar.Add("En az bir seri numarası yazın.");
            if (seriler.Any(x => x.Length > 60)) sonuc.Hatalar.Add("Seri numarası 60 karakteri geçemez; her satıra bir seri yazın.");
            var anahtarlar = seriler.Select(FaturaPlani.SeriAnahtar).ToList();
            var kayitli = await _db.Cihazlar.Where(c => c.TedarikciID == dosya.TedarikciID && anahtarlar.Contains(c.SeriAnahtar)).Select(c => c.SeriNo).ToListAsync(ct);
            if (kayitli.Count > 0) sonuc.Hatalar.Add($"Zaten kayıtlı seri: {string.Join(", ", kayitli)}. Hiçbir cihaz eklenmedi.");
            if (!sonuc.Basarili) return sonuc;

            foreach (var x in seriler)
                _db.Cihazlar.Add(new Cihaz
                {
                    TedarikciID = dosya.TedarikciID, SeriNo = x, SeriAnahtar = FaturaPlani.SeriAnahtar(x), Model = model!, Tur = vm.Tur, OlusturanAd = kullanici,
                    Yerlesimler =
                    {
                        new CihazYerlesim
                        {
                            HospitalID = vm.HospitalID, TakipDosyasiID = dosya.TakipDosyasiID, Mulkiyet = vm.Mulkiyet, BirimId = vm.BirimId is > 0 ? vm.BirimId : null,
                            BaslangicTarihi = (vm.BaslangicTarihi ?? dosya.BaslangicTarihi ?? Bugun).Date, OlusturanAd = kullanici
                        }
                    }
                });
            await _db.SaveChangesAsync(ct);
            sonuc.Id = seriler.Count;
            return sonuc;
        }

        public async Task<CtCihazDetayVm?> CihazDetayAsync(int id, CancellationToken ct = default)
        {
            var c = await _db.Cihazlar.AsNoTracking()
                .Include(x => x.Tedarikci)
                .Include(x => x.Yerlesimler).ThenInclude(y => y.Hospital)
                .Include(x => x.Yerlesimler).ThenInclude(y => y.TakipDosyasi)
                .Include(x => x.Yerlesimler).ThenInclude(y => y.Birim)
                .AsSplitQuery()
                .FirstOrDefaultAsync(x => x.CihazID == id, ct);
            if (c == null) return null;

            var yerler = await GuncelYerlerAsync(ct);
            yerler.TryGetValue(id, out var g);
            var kalemler = await _db.SozlesmeKalemleri.AsNoTracking()
                .Where(k => k.CihazID == id)
                .Select(k => new CtCihazPlanKalemVm
                {
                    TakipDosyasiID = k.Sozlesme!.TakipDosyasiID,
                    DosyaAdi = k.Sozlesme.TakipDosyasi!.Ad,
                    SozlesmeID = k.SozlesmeID,
                    SapSozlesmeNo = k.Sozlesme.SapSozlesmeNo,
                    Tanim = k.Tanim,
                    BedelTuru = k.BedelTuru,
                    DonemTutari = k.Miktar * k.BirimTutar,
                    ParaBirimi = k.Sozlesme.ParaBirimi,
                    Siklik = k.Siklik,
                    Baslangic = k.BaslangicTarihi ?? k.Sozlesme.BaslangicTarihi,
                    Bitis = k.BitisTarihi ?? k.Sozlesme.BitisTarihi ?? k.Sozlesme.TakipDosyasi.BitisTarihi
                })
                .ToListAsync(ct);

            var vm = new CtCihazDetayVm
            {
                Ozet = new CtCihazSatirVm
                {
                    CihazID = c.CihazID,
                    SeriNo = c.SeriNo,
                    Model = c.Model,
                    MalzemeKodu = c.MalzemeKodu,
                    Tur = c.Tur,
                    Aktif = c.Aktif,
                    TedarikciAdi = c.Tedarikci?.Ad ?? "",
                    HospitalID = g?.HospitalID,
                    HastaneAdi = g?.HastaneAdi,
                    Mulkiyet = g?.Mulkiyet,
                    YerlesimBaslangic = g?.Bas,
                    Konum = g?.Konum,
                    TakipDosyasiID = g?.DosyaID,
                    DosyaAdi = g?.DosyaAdi,
                    PlanKalemSayisi = kalemler.Count
                },
                Aciklama = c.Aciklama,
                SonGuncelleme = c.GuncellemeTarihi.HasValue
                    ? $"{Tarih(c.GuncellemeTarihi.Value)} · {c.GuncelleyenAd}"
                    : $"{Tarih(c.OlusturmaTarihi)} · {c.OlusturanAd}",
                Yerlesimler = c.Yerlesimler.OrderByDescending(y => y.BaslangicTarihi).Select(y => new CtYerlesimSatirVm
                {
                    CihazYerlesimID = y.CihazYerlesimID,
                    HastaneAdi = y.Hospital?.HospitalName ?? "",
                    Mulkiyet = y.Mulkiyet,
                    BaslangicTarihi = y.BaslangicTarihi,
                    BitisTarihi = y.BitisTarihi,
                    Konum = y.Birim != null ? (y.Konum != null ? y.Birim.BirimAdi + " · " + y.Konum : y.Birim.BirimAdi) : y.Konum,
                    DosyaAdi = y.TakipDosyasi?.Ad,
                    TakipDosyasiID = y.TakipDosyasiID,
                    Aciklama = y.Aciklama,
                    OlusturanAd = y.OlusturanAd
                }).ToList(),
                PlanKalemleri = kalemler.OrderByDescending(k => k.Baslangic).ToList(),
                YeniYerlesim = new CtYerlesimFormVm
                {
                    CihazID = id,
                    BaslangicTarihi = Bugun,
                    Mulkiyet = g?.Mulkiyet ?? CihazMulkiyet.Kira
                },
                Hastaneler = await HastanelerAsync(null, ct),
                Dosyalar = await DosyaSecenekleriAsync(c.TedarikciID, ct),
                Birimler = await BirimSecenekleriAsync(ct)
            };
            return vm;
        }

        public async Task<CtSonuc> YerlestirAsync(CtYerlesimFormVm vm, string? kullanici, CancellationToken ct = default)
        {
            var c = await _db.Cihazlar.Include(x => x.Yerlesimler).ThenInclude(y => y.Hospital).FirstOrDefaultAsync(x => x.CihazID == vm.CihazID, ct);
            if (c == null) return CtSonuc.Hata("Cihaz bulunamadı.");
            if (!vm.BaslangicTarihi.HasValue) return CtSonuc.Hata("Başlangıç tarihi zorunlu.");
            if (!await _db.Hospitals.AnyAsync(h => h.HospitalID == vm.HospitalID, ct)) return CtSonuc.Hata("Kurum seçin.");
            if (!Enum.IsDefined(vm.Mulkiyet)) return CtSonuc.Hata("Mülkiyet geçersiz.");
            if (vm.TakipDosyasiID.HasValue && !await _db.TakipDosyalari.AnyAsync(d => d.TakipDosyasiID == vm.TakipDosyasiID && d.TedarikciID == c.TedarikciID, ct))
                return CtSonuc.Hata("Takip dosyası bulunamadı ya da başka tedarikçiye ait.");
            if (await BirimDogrulaAsync(vm.BirimId, ct) is string bh) return CtSonuc.Hata(bh);

            var bas = vm.BaslangicTarihi.Value.Date;
            var hata = YerlesimEkle(c, vm.HospitalID, vm.Mulkiyet, bas, vm.BirimId is > 0 ? vm.BirimId : null, Bosalt(vm.Konum), vm.TakipDosyasiID, Bosalt(vm.Aciklama), kullanici, out var kapanan);
            if (hata != null) return CtSonuc.Hata(hata);

            c.GuncellemeTarihi = DateTime.Now;
            c.GuncelleyenAd = kullanici;
            await _db.SaveChangesAsync(ct);
            var s = new CtSonuc { Id = c.CihazID };
            if (kapanan != null) s.Uyarilar.Add($"Önceki yerleşim ({kapanan}) {Tarih(bas.AddDays(-1))} tarihinde kapatıldı.");
            return s;
        }

        /// <summary>
        /// Yeni yerleşim ekler; açık olan önceki yerleşimi yeni başlangıçtan bir gün önce kapatır.
        /// Yeni başlangıçtan sonra başlayan bir yerleşim varsa eklemez (sıra bozulmasın).
        /// </summary>
        private static string? YerlesimEkle(Cihaz c, int hospitalId, CihazMulkiyet mulkiyet, DateTime bas, int? birimId, string? konum,
            int? dosyaId, string? aciklama, string? kullanici, out string? kapananKurum)
        {
            kapananKurum = null;
            if (c.Yerlesimler.Any(y => y.BaslangicTarihi >= bas))
                return $"Bu cihazın {Tarih(bas)} ya da sonrasında başlayan bir yerleşimi var. Tarihi ondan sonraya alın ya da o kaydı silin.";

            foreach (var acik in c.Yerlesimler.Where(y => !y.BitisTarihi.HasValue || y.BitisTarihi >= bas))
            {
                acik.BitisTarihi = bas.AddDays(-1);
                kapananKurum = acik.Hospital?.HospitalName ?? "önceki kurum";
            }

            c.Yerlesimler.Add(new CihazYerlesim
            {
                HospitalID = hospitalId,
                Mulkiyet = mulkiyet,
                BaslangicTarihi = bas,
                BirimId = birimId,
                Konum = konum,
                TakipDosyasiID = dosyaId,
                Aciklama = aciklama,
                OlusturanAd = kullanici,
                OlusturmaTarihi = DateTime.Now
            });
            return null;
        }

        public async Task<CtSonuc> YerlesimiKapatAsync(int yerlesimId, DateTime bitis, CancellationToken ct = default)
        {
            var y = await _db.CihazYerlesimleri.FirstOrDefaultAsync(x => x.CihazYerlesimID == yerlesimId, ct);
            if (y == null) return CtSonuc.Hata("Yerleşim bulunamadı.");
            if (bitis.Date < y.BaslangicTarihi) return CtSonuc.Hata("Bitiş tarihi yerleşimin başlangıcından önce olamaz.");
            y.BitisTarihi = bitis.Date;
            await _db.SaveChangesAsync(ct);
            return new CtSonuc { Id = y.CihazID };
        }

        public async Task<CtSonuc> YerlesimSilAsync(int yerlesimId, CancellationToken ct = default)
        {
            var y = await _db.CihazYerlesimleri.FirstOrDefaultAsync(x => x.CihazYerlesimID == yerlesimId, ct);
            if (y == null) return CtSonuc.Hata("Yerleşim bulunamadı.");
            var cihazId = y.CihazID;
            _db.CihazYerlesimleri.Remove(y);
            await _db.SaveChangesAsync(ct);
            return new CtSonuc { Id = cihazId };
        }

        public async Task<CtSonuc> CihazSilAsync(int id, CancellationToken ct = default)
        {
            var c = await _db.Cihazlar.FirstOrDefaultAsync(x => x.CihazID == id, ct);
            if (c == null) return CtSonuc.Hata("Cihaz bulunamadı.");
            var kalem = await _db.SozlesmeKalemleri.CountAsync(k => k.CihazID == id, ct);
            if (kalem > 0)
                return CtSonuc.Hata($"Cihaz {kalem} sözleşme kalemine bağlı; silinemez. Kullanımdan kalktıysa \"Aktif\" işaretini kaldırın.");
            _db.Cihazlar.Remove(c);
            await _db.SaveChangesAsync(ct);
            return new CtSonuc { Id = id };
        }

        public async Task<CtCihazAktarimSonucVm> CihazExcelAktarAsync(Stream dosya, string dosyaAdi, int tedarikciId, string? kullanici, CancellationToken ct = default)
        {
            var s = new CtCihazAktarimSonucVm { DosyaAdi = dosyaAdi };
            if (!await _db.Tedarikciler.AnyAsync(t => t.TedarikciID == tedarikciId, ct)) { s.Hatalar.Add("Tedarikçi seçin."); return s; }

            var o = CihazTakipExcel.CihazOku(dosya);
            if (o.Hata != null) { s.Hatalar.Add(o.Hata); return s; }

            var adlar = await HastaneAdlariAsync(ct);
            var musteri = await _db.TedarikciMusteriNolari.AsNoTracking()
                .Where(m => m.TedarikciID == tedarikciId)
                .Select(m => new { m.Anahtar, m.HospitalID })
                .ToDictionaryAsync(m => m.Anahtar, m => m.HospitalID, ct);
            var mevcut = await _db.Cihazlar.Include(c => c.Yerlesimler).ThenInclude(y => y.Hospital)
                .Where(c => c.TedarikciID == tedarikciId)
                .ToDictionaryAsync(c => c.SeriAnahtar, ct);

            // "Konum" sütunu bir birimin adı ya da koduysa (Biyokimya, BYK) birime bağlanır
            var birimAd = new Dictionary<string, int>();
            foreach (var b in await _db.Birimler.AsNoTracking().Select(b => new { b.Id, b.BirimAdi, b.BirimKodu }).ToListAsync(ct))
            {
                foreach (var ad in new[] { b.BirimAdi, b.BirimKodu })
                {
                    var k = ReferansKodu.AdNormalize(ad);
                    if (k.Length > 0) birimAd.TryAdd(k, b.Id);
                }
            }
            (int? birim, string? konum) BirimVeKonum(string? metin)
            {
                var m = Bosalt(metin);
                if (m == null) return (null, null);
                return birimAd.TryGetValue(ReferansKodu.AdNormalize(m), out var id) ? (id, null) : (null, m);
            }

            var gorulen = new HashSet<string>();
            var hazir = new List<(CihazTakipExcel.CihazSatir r, string anahtar, CihazTuru? tur, CihazMulkiyet mulk, int? hid)>();
            var bugun = Bugun;

            foreach (var r in o.Satirlar)
            {
                var no = $"Satır {r.Satir}";
                var anahtar = FaturaPlani.SeriAnahtar(r.Seri);
                var once = s.Hatalar.Count;
                if (anahtar.Length == 0) s.Hatalar.Add($"{no}: seri numarası boş.");
                else if (!gorulen.Add(anahtar)) s.Hatalar.Add($"{no}: {r.Seri} seri numarası dosyada birden çok kez geçiyor.");
                if (r.Model.Length == 0 && !mevcut.ContainsKey(anahtar)) s.Hatalar.Add($"{no}: model boş.");
                if (r.Seri.Length > 60) s.Hatalar.Add($"{no}: seri numarası 60 karakteri geçemez.");
                if (r.Model.Length > 150) s.Hatalar.Add($"{no}: model 150 karakteri geçemez.");

                var tur = CihazTakipAdlar.CihazTuruOku(r.Tur);
                if (tur.HasValue && !Enum.IsDefined(tur.Value)) s.Hatalar.Add($"{no}: tür \"{r.Tur}\" tanınmadı (Analizör / Yazılım / Yardımcı cihaz / Diğer).");
                var mk = CihazTakipAdlar.MulkiyetOku(r.Mulkiyet);
                if (mk.HasValue && !Enum.IsDefined(mk.Value)) s.Hatalar.Add($"{no}: mülkiyet \"{r.Mulkiyet}\" tanınmadı (RENT / SOLD / Bedelsiz).");
                if (r.BaslangicHatali) s.Hatalar.Add($"{no}: başlangıç tarihi okunamadı.");

                int? hid = null;
                if (r.Hastane.Length > 0 || r.MusteriNo.Length > 0)
                {
                    var (id, hata) = KurumCoz(r.Hastane, r.MusteriNo, adlar, musteri);
                    if (hata != null) s.Hatalar.Add($"{no}: {hata}");
                    hid = id;
                }

                if (s.Hatalar.Count == once && hid.HasValue && mevcut.TryGetValue(anahtar, out var kayitliCihaz))
                {
                    var bas = (r.Baslangic ?? bugun).Date;
                    var acik = kayitliCihaz.Yerlesimler.Where(y => !y.BitisTarihi.HasValue || y.BitisTarihi > bugun).OrderByDescending(y => y.BaslangicTarihi).FirstOrDefault();
                    if (acik != null && acik.HospitalID != hid && acik.BaslangicTarihi >= bas)
                        s.Hatalar.Add($"{no}: cihaz {Tarih(acik.BaslangicTarihi)} tarihinden beri {acik.Hospital?.HospitalName} kurumunda; yeni kurum için daha sonraki bir başlangıç tarihi girin.");
                }

                if (s.Hatalar.Count == once)
                    hazir.Add((r, anahtar, tur, mk ?? CihazMulkiyet.Kira, hid));
            }

            if (s.Hatalar.Count > 0) return s;

            foreach (var (r, anahtar, tur, mulk, hid) in hazir)
            {
                var bas = (r.Baslangic ?? bugun).Date;
                if (!mevcut.TryGetValue(anahtar, out var c))
                {
                    c = new Cihaz
                    {
                        TedarikciID = tedarikciId,
                        SeriNo = r.Seri.Trim(),
                        SeriAnahtar = anahtar,
                        Model = r.Model,
                        MalzemeKodu = Bosalt(r.Malzeme),
                        Tur = tur ?? CihazTuru.Analizor,
                        Aciklama = Bosalt(r.Aciklama),
                        OlusturanAd = kullanici
                    };
                    if (hid.HasValue)
                        c.Yerlesimler.Add(new CihazYerlesim
                        {
                            HospitalID = hid.Value,
                            Mulkiyet = mulk,
                            BaslangicTarihi = bas,
                            Konum = Bosalt(r.Konum),
                            OlusturanAd = kullanici
                        });
                    _db.Cihazlar.Add(c);
                    mevcut[anahtar] = c;
                    s.Eklenen++;
                    continue;
                }

                bool degisti = false;
                if (r.Model.Length > 0 && c.Model != r.Model) { c.Model = r.Model; degisti = true; }
                var mal = Bosalt(r.Malzeme);
                if (mal != null && c.MalzemeKodu != mal) { c.MalzemeKodu = mal; degisti = true; }
                if (tur.HasValue && c.Tur != tur.Value) { c.Tur = tur.Value; degisti = true; }
                var ac = Bosalt(r.Aciklama);
                if (ac != null && c.Aciklama != ac) { c.Aciklama = ac; degisti = true; }

                bool tasindi = false;
                if (hid.HasValue)
                {
                    var acik = c.Yerlesimler.Where(y => !y.BitisTarihi.HasValue || y.BitisTarihi > bugun).OrderByDescending(y => y.BaslangicTarihi).FirstOrDefault();
                    if (acik != null && acik.HospitalID == hid.Value)
                    {
                        var (birimId, konum) = BirimVeKonum(r.Konum);
                        if (CihazTakipAdlar.MulkiyetOku(r.Mulkiyet).HasValue && acik.Mulkiyet != mulk) { acik.Mulkiyet = mulk; degisti = true; }
                        if (birimId != null && acik.BirimId != birimId) { acik.BirimId = birimId; degisti = true; }
                        if (konum != null && acik.Konum != konum) { acik.Konum = konum; degisti = true; }
                    }
                    else
                    {
                        var (birimId, konum) = BirimVeKonum(r.Konum);
                        var hata = YerlesimEkle(c, hid.Value, mulk, bas, birimId, konum, null, null, kullanici, out _);
                        if (hata != null) { s.Hatalar.Add($"Satır {r.Satir}: {hata}"); continue; }
                        tasindi = true;
                    }
                }

                if (tasindi) s.Tasinan++;
                else if (degisti) s.Guncellenen++;
                else s.Degismeyen++;
                if (tasindi || degisti) { c.GuncellemeTarihi = DateTime.Now; c.GuncelleyenAd = kullanici; }
            }

            if (s.Hatalar.Count > 0)
            {
                // Hiçbir şey kaydedilmesin
                foreach (var e in _db.ChangeTracker.Entries().ToList()) e.State = EntityState.Detached;
                s.Eklenen = s.Guncellenen = s.Tasinan = s.Degismeyen = 0;
                return s;
            }

            await _db.SaveChangesAsync(ct);
            s.Kaydedildi = true;
            var kurumsuz = hazir.Count(h => !h.hid.HasValue && !mevcut[h.anahtar].Yerlesimler.Any());
            if (kurumsuz > 0) s.Uyarilar.Add($"{kurumsuz} cihaz kurumsuz kaydedildi (Hastane ve Ship-to boş).");
            return s;
        }

        // ═══════════════════════════════════════════════════════════
        //  Müşteri no (Ship-to)
        // ═══════════════════════════════════════════════════════════

        public async Task<MusteriNoListeVm> MusteriNolarAsync(int? tedarikciId, CancellationToken ct = default)
        {
            var vm = new MusteriNoListeVm
            {
                TedarikciID = tedarikciId,
                Tedarikciler = await TedarikcilerAsync(tedarikciId, ct),
                Hastaneler = await HastanelerAsync(null, ct)
            };
            vm.Form.TedarikciID = tedarikciId ?? await VarsayilanTedarikciAsync(ct);

            var q = _db.TedarikciMusteriNolari.AsNoTracking().AsQueryable();
            if (tedarikciId.HasValue) q = q.Where(m => m.TedarikciID == tedarikciId.Value);
            var l = await q.Select(m => new MusteriNoSatirVm
            {
                TedarikciMusteriNoID = m.TedarikciMusteriNoID,
                TedarikciID = m.TedarikciID,
                TedarikciAdi = m.Tedarikci!.Ad,
                MusteriNo = m.MusteriNo,
                Ad = m.Ad,
                HospitalID = m.HospitalID,
                HastaneAdi = m.Hospital != null ? m.Hospital.HospitalName : null,
                Aciklama = m.Aciklama
            }).ToListAsync(ct);

            var dosyaKurum = await _db.TakipDosyasiKurumlari.AsNoTracking()
                .Where(k => k.TakipDosyasi!.Durum != TakipDosyasiDurum.Kapandi)
                .Select(k => new { k.HospitalID, k.TakipDosyasi!.TedarikciID })
                .ToListAsync(ct);
            foreach (var s in l)
                s.DosyaSayisi = s.HospitalID.HasValue ? dosyaKurum.Count(k => k.HospitalID == s.HospitalID && k.TedarikciID == s.TedarikciID) : 0;

            vm.Satirlar = l.OrderBy(s => s.HospitalID.HasValue ? 1 : 0)
                .ThenBy(s => s.HastaneAdi ?? "", StringComparer.Create(TR, true))
                .ThenBy(s => s.MusteriNo).ToList();
            vm.Bagsiz = l.Count(s => !s.HospitalID.HasValue);
            return vm;
        }

        public async Task<CtSonuc> MusteriNoKaydetAsync(MusteriNoFormVm vm, string? kullanici, CancellationToken ct = default)
        {
            var sonuc = new CtSonuc();
            var no = Bosalt(vm.MusteriNo);
            var anahtar = FaturaPlani.MusteriNoAnahtar(no);
            if (anahtar.Length == 0) sonuc.Hatalar.Add("Müşteri numarası zorunlu.");
            if (!await _db.Tedarikciler.AnyAsync(t => t.TedarikciID == vm.TedarikciID, ct)) sonuc.Hatalar.Add("Tedarikçi seçin.");
            if (vm.HospitalID.HasValue && !await _db.Hospitals.AnyAsync(h => h.HospitalID == vm.HospitalID, ct)) sonuc.Hatalar.Add("Kurum bulunamadı.");
            if (anahtar.Length > 0)
            {
                var kayitli = await _db.TedarikciMusteriNolari.AsNoTracking()
                    .Where(m => m.TedarikciID == vm.TedarikciID && m.Anahtar == anahtar && m.TedarikciMusteriNoID != (vm.TedarikciMusteriNoID ?? 0))
                    .Select(m => m.Hospital != null ? m.Hospital.HospitalName : "kurumsuz kayıt")
                    .FirstOrDefaultAsync(ct);
                if (kayitli != null) sonuc.Hatalar.Add($"{no} numarası zaten kayıtlı ({kayitli}).");
            }
            if (!sonuc.Basarili) return sonuc;

            TedarikciMusteriNo m;
            if (vm.TedarikciMusteriNoID > 0)
            {
                m = await _db.TedarikciMusteriNolari.FirstOrDefaultAsync(x => x.TedarikciMusteriNoID == vm.TedarikciMusteriNoID, ct)
                    ?? throw new InvalidOperationException("Kayıt bulunamadı.");
                m.GuncellemeTarihi = DateTime.Now;
            }
            else
            {
                m = new TedarikciMusteriNo();
                _db.TedarikciMusteriNolari.Add(m);
            }
            m.TedarikciID = vm.TedarikciID;
            m.MusteriNo = no!;
            m.Anahtar = anahtar;
            m.Ad = Bosalt(vm.Ad);
            m.HospitalID = vm.HospitalID;
            m.Aciklama = Bosalt(vm.Aciklama);
            m.GuncelleyenAd = kullanici;
            await _db.SaveChangesAsync(ct);
            sonuc.Id = m.TedarikciMusteriNoID;
            return sonuc;
        }

        public async Task<CtSonuc> MusteriNoSilAsync(int id, CancellationToken ct = default)
        {
            var m = await _db.TedarikciMusteriNolari.FirstOrDefaultAsync(x => x.TedarikciMusteriNoID == id, ct);
            if (m == null) return CtSonuc.Hata("Kayıt bulunamadı.");
            _db.TedarikciMusteriNolari.Remove(m);
            await _db.SaveChangesAsync(ct);
            return new CtSonuc { Id = id };
        }
    }
}
