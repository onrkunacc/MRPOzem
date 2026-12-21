namespace CRMOzem.Core.ViewModels
{
    // ═══════════════════════════════════════════════════════════════
    //  İhale Takip — hastane ihalesinde kalan test ve kalan puan
    // ═══════════════════════════════════════════════════════════════

    /// <summary>Kalemin durumu; ekranda renk ve uyarı metni buna göre seçilir.</summary>
    public enum IhaleKalemDurum
    {
        Normal = 0,
        /// <summary>İhale miktarının %90'ı kullanıldı.</summary>
        Yaklasiyor = 1,
        /// <summary>Son 3 ayın hızıyla ihale bitmeden tükenecek.</summary>
        BitistenOnceTukenir = 2,
        /// <summary>Çalışılan test ihale miktarını geçti.</summary>
        Asildi = 3,
        /// <summary>Bu SUT kodunu taşıyan test yok — çalışılan hiç düşmez.</summary>
        Eslesmedi = 4
    }

    // ── Liste (tüm hastaneler) ──────────────────────────────────────

    public class IhaleTakipIndexVm
    {
        public List<IhaleTakipHastaneSatirVm> Ihaleler { get; set; } = new();
        public List<IhaleTakipGecmisVm> GecmisIhaleler { get; set; } = new();
        public List<IhaleTakipHastaneSecimVm> IhalesizHastaneler { get; set; } = new();

        public decimal ToplamIhalePuan => Ihaleler.Sum(x => x.IhaleToplamPuan);
        public decimal ToplamKalanPuan => Ihaleler.Sum(x => x.KalanPuan);
        public int UyariliIhale => Ihaleler.Count(x => x.AsilanKalem + x.TukenecekKalem > 0);
    }

    public class IhaleTakipHastaneSatirVm
    {
        public int HastaneIhaleID { get; set; }
        public int HospitalID { get; set; }
        public string HastaneAdi { get; set; } = "";
        public string? IhaleNo { get; set; }
        public DateTime BaslangicAyi { get; set; }
        public DateTime? BitisAyi { get; set; }

        /// <summary>İhale dönemi içinde istatistiği girilmiş son ay.</summary>
        public DateTime? SonVeriAyi { get; set; }

        public int KalemSayisi { get; set; }
        public int IhaleToplamTest { get; set; }
        public int CalisilanToplamTest { get; set; }
        public int KalanTest => IhaleToplamTest - CalisilanToplamTest;

        public decimal IhaleToplamPuan { get; set; }
        public decimal CalisilanPuan { get; set; }
        public decimal KalanPuan => IhaleToplamPuan - CalisilanPuan;

        /// <summary>Kullanılan puan / ihale puanı (0–1+).</summary>
        public decimal GerceklesmeOrani => IhaleToplamPuan > 0 ? CalisilanPuan / IhaleToplamPuan : 0m;
        /// <summary>İhale süresinin geçen kısmı (0–1); bitiş yoksa null.</summary>
        public decimal? SureOrani { get; set; }

        public int AsilanKalem { get; set; }
        public int TukenecekKalem { get; set; }
        public int EslesmeyenKalem { get; set; }
    }

    public class IhaleTakipGecmisVm
    {
        public int HastaneIhaleID { get; set; }
        public string HastaneAdi { get; set; } = "";
        public string? IhaleNo { get; set; }
        public DateTime BaslangicAyi { get; set; }
        public DateTime? BitisAyi { get; set; }
        public int KalemSayisi { get; set; }
    }

    public class IhaleTakipHastaneSecimVm
    {
        public int HospitalID { get; set; }
        public string HastaneAdi { get; set; } = "";
    }

    // ── İhale tanımı (oluştur / düzenle) ───────────────────────────

    public class IhaleTanimFormVm
    {
        public int? HastaneIhaleID { get; set; }
        public int HospitalID { get; set; }
        public string? HastaneAdi { get; set; }

        public string? IhaleNo { get; set; }
        /// <summary>"yyyy-MM"</summary>
        public string? BaslangicAyi { get; set; }
        /// <summary>"yyyy-MM" — boşsa süresiz.</summary>
        public string? BitisAyi { get; set; }
        public int IhaleSutYili { get; set; } = DateTime.Today.Year;
        /// <summary>Kalemlerdeki "güncel SUT puanı" sütununun ait olduğu yıl.</summary>
        public int GuncelSutYili { get; set; } = DateTime.Today.Year;
        public string? Aciklama { get; set; }

        public List<IhaleTanimKalemVm> Kalemler { get; set; } = new();

        /// <summary>Hastanenin test setindeki testler (kaleme bağlama listesi).</summary>
        public List<IhaleTestSecenekVm> TestSecenekleri { get; set; } = new();
        /// <summary>Test setinde olup hiçbir kaleme bağlanmamış testler (bilgi).</summary>
        public List<string> BaglanmamisTestler { get; set; } = new();

        /// <summary>Yeni ihale kaydedilince pasife düşecek aktif ihale (bilgi).</summary>
        public string? PasifeDusecekIhale { get; set; }
        /// <summary>Excel'den okunduysa dosya adı (bilgi).</summary>
        public string? KaynakDosya { get; set; }
        public List<string> Uyarilar { get; set; } = new();

        public bool Yeni => !HastaneIhaleID.HasValue || HastaneIhaleID.Value <= 0;
    }

    public class IhaleTanimKalemVm
    {
        public string? SutKodu { get; set; }
        public string? TestAdi { get; set; }
        public decimal? IhaleSutPuani { get; set; }
        public int? IhaleTestSayisi { get; set; }
        /// <summary>Kaydedilince SUT puan tablosuna (GuncelSutYili) yazılır.</summary>
        public decimal? GuncelSutPuani { get; set; }

        /// <summary>Kaleme bağlı sistem testleri. Kaydedilince bu testlerin SGK SUT kodu kalemin koduna ayarlanır.</summary>
        public List<int> TestIdleri { get; set; } = new();
        /// <summary>Bağlantı sistem önerisiyle geldi (kullanıcı henüz kaydetmedi).</summary>
        public bool Onerildi { get; set; }

        // Yalnızca gösterim
        public bool KutuGirisli { get; set; }
    }

    public class IhaleTestSecenekVm
    {
        public int TestID { get; set; }
        public string Ad { get; set; } = "";
        /// <summary>Referans no (Test.SutCode) — ayırt etmek için gösterilir.</summary>
        public string? Ref { get; set; }
        public string? Platform { get; set; }
        /// <summary>Testte kayıtlı SGK SUT kodu.</summary>
        public string? SgkSutKodu { get; set; }
        public bool KutuGirisli { get; set; }
        /// <summary>Hastanenin test setinde aktif değil (yalnızca daha önce bağlandıysa listelenir).</summary>
        public bool SetDisi { get; set; }
    }

    /// <summary>İhale Excel'inin okunma sonucu.</summary>
    public class IhaleExcelOkuma
    {
        public bool Basarili { get; set; }
        public string? Hata { get; set; }
        public string? SayfaAdi { get; set; }
        public List<IhaleTanimKalemVm> Kalemler { get; set; } = new();
        public List<string> Uyarilar { get; set; } = new();
    }

    public class IhaleKayitSonuc
    {
        public bool Basarili { get; set; }
        public int? HastaneIhaleID { get; set; }
        public List<string> Hatalar { get; set; } = new();
        public int YazilanSutPuani { get; set; }
        /// <summary>SGK SUT kodu yazılan / değişen test sayısı.</summary>
        public int GuncellenenTestKodu { get; set; }
        /// <summary>SGK SUT kodu kaldırılan test sayısı (kalemden çıkarılanlar).</summary>
        public int KaldirilanTestKodu { get; set; }
        public bool OncekiPasifeAlindi { get; set; }
    }

    // ── Aylık takip ekranı ─────────────────────────────────────────

    public class IhaleTakipDetayVm
    {
        public int HastaneIhaleID { get; set; }
        public int HospitalID { get; set; }
        public string HastaneAdi { get; set; } = "";
        public string? IhaleNo { get; set; }
        public DateTime BaslangicAyi { get; set; }
        public DateTime? BitisAyi { get; set; }
        public int IhaleSutYili { get; set; }
        public bool Aktif { get; set; }
        public string? Aciklama { get; set; }

        public DateTime SeciliAy { get; set; }
        /// <summary>Ay seçicideki ilk ve son ay.</summary>
        public DateTime IlkAy { get; set; }
        public DateTime SonAy { get; set; }
        /// <summary>Seçili ay için istatistik girilmiş mi (hastanede herhangi bir test).</summary>
        public bool SeciliAyVeriVar { get; set; }

        public List<IhaleTakipKalemSatirVm> Satirlar { get; set; } = new();
        public List<IhaleTakipAySatirVm> Aylar { get; set; } = new();

        // Toplamlar (seçili ay)
        public int ToplamIhaleTest => Satirlar.Sum(x => x.IhaleTestSayisi);
        public int ToplamCalisilan => Satirlar.Sum(x => x.Calisilan);
        public int ToplamKumulatif => Satirlar.Sum(x => x.Kumulatif);
        public int ToplamKalan => Satirlar.Sum(x => x.Kalan);
        public decimal ToplamCalisilanSut => Satirlar.Sum(x => x.CalisilanToplamSut);
        public decimal ToplamCalisilanGuncelSut => Satirlar.Sum(x => x.CalisilanGuncelSut);
        public decimal ToplamSutFarki => Satirlar.Sum(x => x.SutFarki);
        public decimal ToplamIhalePuan => Satirlar.Sum(x => x.IhaleToplamPuan);
        public decimal ToplamKullanilanPuan => Satirlar.Sum(x => x.KumulatifPuan);
        public decimal ToplamKalanPuan => Satirlar.Sum(x => x.KalanPuan);

        public decimal GerceklesmeOrani => ToplamIhalePuan > 0 ? ToplamKullanilanPuan / ToplamIhalePuan : 0m;
        /// <summary>Seçili ay sonunda ihale süresinin geçen kısmı; bitiş yoksa null.</summary>
        public decimal? SureOrani { get; set; }
        public int? ToplamAy { get; set; }
        public int GecenAy { get; set; }

        public int GuncelSutYili => SeciliAy.Year;
        public int GuncelSutEksik => Satirlar.Count(x => !x.GuncelSutTanimli && x.Durum != IhaleKalemDurum.Eslesmedi);
        public int Asilan => Satirlar.Count(x => x.Durum == IhaleKalemDurum.Asildi);
        public int Tukenecek => Satirlar.Count(x => x.Durum == IhaleKalemDurum.BitistenOnceTukenir);
        public int Yaklasan => Satirlar.Count(x => x.Durum == IhaleKalemDurum.Yaklasiyor);
        public int Eslesmeyen => Satirlar.Count(x => x.Durum == IhaleKalemDurum.Eslesmedi);
    }

    public class IhaleTakipKalemSatirVm
    {
        public int Sira { get; set; }
        public string SutKodu { get; set; } = "";
        public string TestAdi { get; set; } = "";
        public decimal IhaleSutPuani { get; set; }
        public int IhaleTestSayisi { get; set; }

        /// <summary>Seçili ayda çalışılan.</summary>
        public int Calisilan { get; set; }
        /// <summary>İhale başından seçili ayın öncesine kadar çalışılan.</summary>
        public int OncekiKumulatif { get; set; }
        public int Kumulatif => OncekiKumulatif + Calisilan;

        public decimal GuncelSutPuani { get; set; }
        /// <summary>Seçili ayın yılı (ya da öncesi) için SUT tablosunda puan var mı.</summary>
        public bool GuncelSutTanimli { get; set; }
        public int? GuncelSutKaynakYil { get; set; }

        public decimal CalisilanToplamSut => IhaleSutPuani * Calisilan;
        public decimal CalisilanGuncelSut => GuncelSutPuani * Calisilan;
        public decimal SutFarki => CalisilanGuncelSut - CalisilanToplamSut;
        public int Kalan => IhaleTestSayisi - Kumulatif;
        public decimal IhaleToplamPuan => IhaleSutPuani * IhaleTestSayisi;
        public decimal KumulatifPuan => IhaleSutPuani * Kumulatif;
        public decimal KalanPuan => IhaleSutPuani * Kalan;
        public decimal KullanimOrani => IhaleTestSayisi > 0 ? (decimal)Kumulatif / IhaleTestSayisi : 0m;

        /// <summary>Son (en çok) 3 veri ayının aylık ortalaması.</summary>
        public decimal? AylikOrtalama { get; set; }
        /// <summary>Bu hızla kalan testin kaç ay yeteceği.</summary>
        public decimal? TukenmeAy { get; set; }

        public int EslesenTestSayisi { get; set; }
        public List<string> BagliTestler { get; set; } = new();
        public IhaleKalemDurum Durum { get; set; }
    }

    public class IhaleTakipAySatirVm
    {
        public DateTime Ay { get; set; }
        public bool VeriVar { get; set; }
        public int Calisilan { get; set; }
        public decimal CalisilanSut { get; set; }
        public decimal CalisilanGuncelSut { get; set; }
        public decimal SutFarki => CalisilanGuncelSut - CalisilanSut;
        /// <summary>Ay sonunda kalan.</summary>
        public int KalanTest { get; set; }
        public decimal KalanPuan { get; set; }
        /// <summary>Ay sonuna kadar kullanılan puan / ihale puanı.</summary>
        public decimal GerceklesmeOrani { get; set; }
    }

    /// <summary>İstatistik giriş ekranında satır yanında gösterilen ihale bilgisi (TestID başına).</summary>
    public class IhaleGirisBilgi
    {
        /// <summary>Kalemin anahtarı — aynı kaleme bağlı testler kalanı paylaşır.</summary>
        public string KalemAnahtar { get; set; } = "";
        public string KalemAdi { get; set; } = "";
        public int IhaleTestSayisi { get; set; }
        /// <summary>Bu ayın kayıtlı istatistikleri dahil kalan.</summary>
        public int Kalan { get; set; }
        /// <summary>Aynı kaleme bağlı test sayısı (kalan bu testlerin ortak kalanı).</summary>
        public int OrtakTestSayisi { get; set; }
    }
}
