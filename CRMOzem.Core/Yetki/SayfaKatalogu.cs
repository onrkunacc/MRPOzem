using System;
using System.Collections.Generic;
using System.Linq;

namespace CRMOzem.Core.Yetki
{

    /// <summary>Menüde görünen bir bağlantı.</summary>
    public sealed record SayfaBaglantisi(string Baslik, string Area, string Controller, string Action);

    /// <summary>Sayfanın kapsadığı controller (Actions boşsa tüm action'lar).</summary>
    public sealed record SayfaKapsami(string Area, string Controller, params string[] Actions);

    public sealed class Modul
    {
        public string Anahtar { get; init; } = "";
        public string Baslik { get; init; } = "";
        /// <summary>Feather ikon adı (fe-…)</summary>
        public string Ikon { get; init; } = "fe-grid";
    }

    public sealed class SayfaTanimi
    {
        public string Anahtar { get; init; } = "";
        public string Modul { get; init; } = "";
        public string Baslik { get; init; } = "";
        public string? Aciklama { get; init; }
        public string Ikon { get; init; } = "fe-circle";

        public IReadOnlyList<SayfaKapsami> Kapsam { get; init; } = Array.Empty<SayfaKapsami>();
        public IReadOnlyList<SayfaBaglantisi> Baglantilar { get; init; } = Array.Empty<SayfaBaglantisi>();

        /// <summary>İlk kurulumda bu sayfayı görecek roller.</summary>
        public IReadOnlyList<string> VarsayilanRoller { get; init; } = Array.Empty<string>();

        /// <summary>
        /// Menüde yalnızca astı olan kullanıcıya gösterilir (Ekip İzinleri).
        /// Yetki yine rolden gelir; bu yalnızca menü süzgecidir.
        /// </summary>
        public bool YalnizSupervizor { get; init; }

        /// <summary>
        /// Menüde gösterilmez (sayfa ve verisi durur, adresle açılabilir).
        /// Gönderim ekranları bu şekilde kapatıldı: stok hesabı sayım − kullanım.
        /// </summary>
        public bool Gizli { get; init; }

        public SayfaBaglantisi? AnaBaglanti => Baglantilar.Count > 0 ? Baglantilar[0] : null;
    }

    public static class SayfaKatalogu
    {
        public const string YoneticiRolu = "Yönetici";

        /// <summary>
        /// Yönetici rolünden hiçbir zaman kaldırılamayan sayfalar: kullanıcı ve
        /// yetki yönetimi. Böylece kimse sistemi kilitleyemez. Yönetici rolünün
        /// diğer sayfaları artık diğer roller gibi işaretlenir.
        /// </summary>
        public static readonly IReadOnlyList<string> YoneticiKilitliSayfalar = new[] { "yonetim.kullanicilar", "yonetim.roller" };

        /// <summary>Genel Bakış (yönetici ana ekranı) — açık olan kişi girişte buraya gelir.</summary>
        public const string GenelBakisSayfasi = "yonetim.genelbakis";

        /// <summary>Yönetici dışındaki bütün roller (RoleSeeder ile aynı).</summary>
        private static readonly string[] Herkes =
        {
            "Kullanıcı", "İnsan Kaynakları", "Finans", "İhale", "Muhasebe", "Evrak",
            "İstatistik", "IT", "Aplikasyon", "Lojistik", "İstatistikGiris", "KotaTakip", "Birim"
        };

        private static string[] R(params string[] roller) => roller;

        public static readonly IReadOnlyList<Modul> Moduller = new List<Modul>
        {
            new() { Anahtar = "yonetim",    Baslik = "Yönetim",             Ikon = "fe-shield" },
            new() { Anahtar = "kisisel",    Baslik = "Benim İşlerim",       Ikon = "fe-user" },
            new() { Anahtar = "lojistik",   Baslik = "Lojistik",            Ikon = "fe-truck" },
            new() { Anahtar = "istatistik", Baslik = "İstatistik",          Ikon = "fe-bar-chart-2" },
            new() { Anahtar = "kota",       Baslik = "Kota Takip",          Ikon = "fe-pie-chart" },
            new() { Anahtar = "cihaz",      Baslik = "Cihaz Takip",         Ikon = "fe-cpu" },
            new() { Anahtar = "fiyat",      Baslik = "Birim Fiyat",         Ikon = "fe-percent" },
            new() { Anahtar = "ihale",      Baslik = "İhale",               Ikon = "fe-briefcase" },
            new() { Anahtar = "muhasebe",   Baslik = "Muhasebe",            Ikon = "fe-credit-card" },
            new() { Anahtar = "evrak",      Baslik = "Evrak",               Ikon = "fe-folder" },
            new() { Anahtar = "ik",         Baslik = "İnsan Kaynakları",    Ikon = "fe-users" },
            new() { Anahtar = "it",         Baslik = "IT",                  Ikon = "fe-monitor" },
        };

        public static readonly IReadOnlyList<SayfaTanimi> Sayfalar = new List<SayfaTanimi>
        {
            // ── Yönetim ──────────────────────────────────────────
            new() {
                Anahtar = "yonetim.genelbakis", Modul = "yonetim", Baslik = "Genel Bakış (yönetici ekranı)", Ikon = "fe-home",
                Aciklama = "Patron / koordinatör ekranı. Ekrandaki kutular kişinin açık sayfalarına göre süzülür.",
                Kapsam = new[] { new SayfaKapsami("Admin", "Admin") },
                Baglantilar = new[] { new SayfaBaglantisi("Genel Bakış", "Admin", "Admin", "Index") },
                VarsayilanRoller = R(YoneticiRolu) },
            new() {
                Anahtar = "yonetim.kullanicilar", Modul = "yonetim", Baslik = "Kullanıcılar", Ikon = "fe-users",
                Aciklama = "Kullanıcı ekle / düzenle, onay, şifre güvenliği",
                Kapsam = new[] { new SayfaKapsami("Admin", "AdminUser") },
                Baglantilar = new[] { new SayfaBaglantisi("Kullanıcılar", "Admin", "AdminUser", "Index") },
                VarsayilanRoller = R(YoneticiRolu) },
            new() {
                Anahtar = "yonetim.roller", Modul = "yonetim", Baslik = "Roller ve Yetkiler", Ikon = "fe-lock",
                Aciklama = "Kim hangi sayfayı görür",
                Kapsam = new[] { new SayfaKapsami("Admin", "AdminRole") },
                Baglantilar = new[] { new SayfaBaglantisi("Roller ve Yetkiler", "Admin", "AdminRole", "Index") },
                VarsayilanRoller = R(YoneticiRolu) },

            // ── Benim İşlerim ────────────────────────────────────
            new() {
                Anahtar = "kisisel.anasayfa", Modul = "kisisel", Baslik = "Ana Sayfa", Ikon = "fe-home",
                Kapsam = new[] { new SayfaKapsami("", "Home") },
                Baglantilar = new[] { new SayfaBaglantisi("Ana Sayfa", "", "Home", "Index") },
                VarsayilanRoller = R("Kullanıcı") },
            new() {
                Anahtar = "kisisel.masraf", Modul = "kisisel", Baslik = "Masraf Raporlarım", Ikon = "fe-file-text",
                Aciklama = "Kişinin kendi masraf raporları",
                Kapsam = new[] { new SayfaKapsami("", "ExpenseReport"), new SayfaKapsami("", "ExpenseDetail") },
                Baglantilar = new[] { new SayfaBaglantisi("Masraf Raporlarım", "", "ExpenseReport", "MonthlyReports") },
                VarsayilanRoller = R("Kullanıcı", "Muhasebe") },
            new() {
                Anahtar = "kisisel.izin", Modul = "kisisel", Baslik = "İzinlerim", Ikon = "fe-calendar",
                Kapsam = new[] { new SayfaKapsami("", "LeaveRequest") },
                Baglantilar = new[] { new SayfaBaglantisi("İzinlerim", "", "LeaveRequest", "MyLeaves") },
                VarsayilanRoller = Herkes },
            new() {
                Anahtar = "kisisel.ekipizin", Modul = "kisisel", Baslik = "Ekip İzinleri", Ikon = "fe-users",
                Aciklama = "Menüde yalnızca astı olan kişilere görünür",
                Kapsam = new[] { new SayfaKapsami("", "EkipIzin") },
                Baglantilar = new[] { new SayfaBaglantisi("Ekip İzinleri", "", "EkipIzin", "Index") },
                VarsayilanRoller = Herkes, YalnizSupervizor = true },
            new() {
                Anahtar = "kisisel.egitim", Modul = "kisisel", Baslik = "Eğitimlerim", Ikon = "fe-book-open",
                Kapsam = new[] { new SayfaKapsami("", "Education") },
                Baglantilar = new[] { new SayfaBaglantisi("Eğitimlerim", "", "Education", "Index") },
                VarsayilanRoller = Herkes },

            // ── Lojistik ─────────────────────────────────────────
            new() {
                Anahtar = "lojistik.dashboard", Modul = "lojistik", Baslik = "Lojistik Dashboard", Ikon = "fe-activity",
                Kapsam = new[] { new SayfaKapsami("Lojistik", "Dashboard") },
                Baglantilar = new[] { new SayfaBaglantisi("Dashboard", "Lojistik", "Dashboard", "Index"),
                                      new SayfaBaglantisi("Veri Kontrol", "Lojistik", "Dashboard", "SaglikRaporu") },
                VarsayilanRoller = R("Lojistik", "KotaTakip") },
            new() {
                Anahtar = "lojistik.dogrulama", Modul = "lojistik", Baslik = "Sipariş Doğrulama", Ikon = "fe-check-square",
                Kapsam = new[] { new SayfaKapsami("Lojistik", "Dogrulama") },
                Baglantilar = new[] { new SayfaBaglantisi("Sipariş Doğrulama", "Lojistik", "Dogrulama", "Index") },
                VarsayilanRoller = R("Lojistik", "KotaTakip") },
            new() {
                Anahtar = "lojistik.stokoneri", Modul = "lojistik", Baslik = "Stok Öneri", Ikon = "fe-trending-up",
                Kapsam = new[] { new SayfaKapsami("Lojistik", "StokOneri") },
                Baglantilar = new[] { new SayfaBaglantisi("Stok Öneri", "Lojistik", "StokOneri", "Index") },
                VarsayilanRoller = R("Lojistik", "KotaTakip") },
            new() {
                Anahtar = "lojistik.rapor", Modul = "lojistik", Baslik = "Stok Raporu", Ikon = "fe-file",
                Kapsam = new[] { new SayfaKapsami("Lojistik", "Rapor") },
                Baglantilar = new[] { new SayfaBaglantisi("Stok Raporu", "Lojistik", "Rapor", "Index") },
                VarsayilanRoller = R("Lojistik", "KotaTakip") },
            new() {
                Anahtar = "lojistik.eslesme", Modul = "lojistik", Baslik = "Hastane Eşleştirme", Ikon = "fe-link",
                Kapsam = new[] { new SayfaKapsami("Lojistik", "HospitalEslesmesi") },
                Baglantilar = new[] { new SayfaBaglantisi("Hastane Eşleştirme", "Lojistik", "HospitalEslesmesi", "Index") },
                VarsayilanRoller = R("Lojistik", "KotaTakip") },

            // ── İstatistik ───────────────────────────────────────
            new() {
                Anahtar = "istatistik.dashboard", Modul = "istatistik", Baslik = "İstatistik Dashboard", Ikon = "fe-activity",
                Kapsam = new[] { new SayfaKapsami("Istatistik", "Dashboard") },
                Baglantilar = new[] { new SayfaBaglantisi("Dashboard", "Istatistik", "Dashboard", "Index") },
                VarsayilanRoller = R("İstatistik") },
            new() {
                Anahtar = "istatistik.takip", Modul = "istatistik", Baslik = "Hastane Takip", Ikon = "fe-eye",
                Kapsam = new[] { new SayfaKapsami("Istatistik", "HospitalTakip"), new SayfaKapsami("Istatistik", "IstatistikTakip") },
                Baglantilar = new[] { new SayfaBaglantisi("Hastane Takip", "Istatistik", "HospitalTakip", "Index") },
                VarsayilanRoller = R("İstatistik") },
            new() {
                Anahtar = "istatistik.kullanim", Modul = "istatistik", Baslik = "İstatistik Girişi ve Listesi", Ikon = "fe-edit-3",
                Kapsam = new[] { new SayfaKapsami("Istatistik", "Usage") },
                Baglantilar = new[] { new SayfaBaglantisi("İstatistik Listesi", "Istatistik", "Usage", "Index"),
                                      new SayfaBaglantisi("İstatistik Giriş", "Istatistik", "Usage", "Create") },
                VarsayilanRoller = R("İstatistik", "İstatistikGiris", "Aplikasyon") },
            new() {
                Anahtar = "istatistik.kullanimtoplu", Modul = "istatistik", Baslik = "Toplu İstatistik Girişi", Ikon = "fe-upload",
                Kapsam = new[] { new SayfaKapsami("Istatistik", "Upload") },
                Baglantilar = new[] { new SayfaBaglantisi("Toplu İstatistik Giriş", "Istatistik", "Upload", "Index") },
                VarsayilanRoller = R("İstatistik") },
            new() {
                Anahtar = "istatistik.gonderim", Modul = "istatistik", Baslik = "Depo Gönderimleri", Ikon = "fe-send",
                Kapsam = new[] { new SayfaKapsami("Istatistik", "Shipment") },
                Baglantilar = new[] { new SayfaBaglantisi("Giden Listesi", "Istatistik", "Shipment", "Index"),
                                      new SayfaBaglantisi("Hastane Test Gönder", "Istatistik", "Shipment", "Create") },
                Gizli = true, VarsayilanRoller = R("İstatistik", "Lojistik", "Aplikasyon") },
            new() {
                Anahtar = "istatistik.gonderimtoplu", Modul = "istatistik", Baslik = "Toplu Test Gönderimi", Ikon = "fe-upload-cloud",
                Kapsam = new[] { new SayfaKapsami("Istatistik", "ShipmentUpload") },
                Baglantilar = new[] { new SayfaBaglantisi("Toplu Test Gönder", "Istatistik", "ShipmentUpload", "Index") },
                Gizli = true, VarsayilanRoller = R("İstatistik") },
            new() {
                Anahtar = "istatistik.test", Modul = "istatistik", Baslik = "Testler", Ikon = "fe-droplet",
                Kapsam = new[] { new SayfaKapsami("Istatistik", "Test") },
                Baglantilar = new[] { new SayfaBaglantisi("Test Listesi", "Istatistik", "Test", "Index") },
                VarsayilanRoller = R("İstatistik", "Lojistik") },
            new() {
                Anahtar = "istatistik.testgrup", Modul = "istatistik", Baslik = "Test Grupları", Ikon = "fe-layers",
                Aciklama = "İstatistik testi (ör. TSH) altında ürünler/referanslar: platform ve kutu farkı istatistikte görünmez",
                Kapsam = new[] { new SayfaKapsami("Istatistik", "TestGrup") },
                Baglantilar = new[] { new SayfaBaglantisi("Test Grupları", "Istatistik", "TestGrup", "Index") },
                VarsayilanRoller = R("İstatistik", "Lojistik") },
            new() {
                Anahtar = "istatistik.hastane", Modul = "istatistik", Baslik = "Hastaneler", Ikon = "fe-plus-square",
                Kapsam = new[] { new SayfaKapsami("Istatistik", "Hospital") },
                Baglantilar = new[] { new SayfaBaglantisi("Hastane Listesi", "Istatistik", "Hospital", "Index") },
                VarsayilanRoller = R("İstatistik", "Aplikasyon", "Lojistik") },
            new() {
                Anahtar = "istatistik.birim", Modul = "istatistik", Baslik = "Hastane Birimleri", Ikon = "fe-layers",
                Kapsam = new[] { new SayfaKapsami("Istatistik", "HospitalBirim") },
                Baglantilar = new[] { new SayfaBaglantisi("Hastane Birimleri", "Istatistik", "HospitalBirim", "Index") },
                VarsayilanRoller = R("İstatistik", "Aplikasyon", "Lojistik", "İstatistikGiris") },
            new() {
                Anahtar = "istatistik.testset", Modul = "istatistik", Baslik = "Hastane Test Seti", Ikon = "fe-list",
                Kapsam = new[] { new SayfaKapsami("Istatistik", "HospitalTestSet") },
                Baglantilar = new[] { new SayfaBaglantisi("Hastane Test Seti", "Istatistik", "HospitalTestSet", "Index") },
                VarsayilanRoller = R("İstatistik", "Aplikasyon") },
            new() {
                Anahtar = "istatistik.rapor", Modul = "istatistik", Baslik = "İstatistik Raporlama", Ikon = "fe-printer",
                Kapsam = new[] { new SayfaKapsami("Istatistik", "Report") },
                Baglantilar = new[] { new SayfaBaglantisi("Raporlama", "Istatistik", "Report", "Index") },
                VarsayilanRoller = R("İstatistik", "Aplikasyon", "Lojistik", "İstatistikGiris") },
            new() {
                Anahtar = "istatistik.ihaletakip", Modul = "istatistik", Baslik = "İhale Takip", Ikon = "fe-target",
                Kapsam = new[] { new SayfaKapsami("Istatistik", "IhaleTakip") },
                Baglantilar = new[] { new SayfaBaglantisi("İhale Takip", "Istatistik", "IhaleTakip", "Index") },
                VarsayilanRoller = R("İstatistik") },
            new() {
                Anahtar = "istatistik.sutpuan", Modul = "istatistik", Baslik = "SUT Puanları", Ikon = "fe-award",
                Kapsam = new[] { new SayfaKapsami("Istatistik", "SutPoint") },
                Baglantilar = new[] { new SayfaBaglantisi("SUT Puanları", "Istatistik", "SutPoint", "Index") },
                VarsayilanRoller = R("İstatistik") },

            // ── Kota Takip ───────────────────────────────────────
            new() {
                Anahtar = "kota.dashboard", Modul = "kota", Baslik = "Kota Dashboard", Ikon = "fe-pie-chart",
                Kapsam = new[] { new SayfaKapsami("Finans", "KotaDashboard") },
                Baglantilar = new[] { new SayfaBaglantisi("Kota Dashboard", "Finans", "KotaDashboard", "Index") },
                VarsayilanRoller = R("KotaTakip") },
            new() {
                Anahtar = "kota.kota", Modul = "kota", Baslik = "Kotalar", Ikon = "fe-sliders",
                Kapsam = new[] { new SayfaKapsami("Finans", "Kota"), new SayfaKapsami("Finans", "KotaHareket") },
                Baglantilar = new[] { new SayfaBaglantisi("Kotalar", "Finans", "Kota", "Index"),
                                      new SayfaBaglantisi("Kota Oluştur", "Finans", "Kota", "Create") },
                VarsayilanRoller = R("KotaTakip") },
            new() {
                Anahtar = "kota.gider", Modul = "kota", Baslik = "Gider Hesaplama", Ikon = "fe-layers",
                Kapsam = new[] { new SayfaKapsami("Finans", "KotaGider") },
                Baglantilar = new[] { new SayfaBaglantisi("Gider Hesaplama", "Finans", "KotaGider", "Index") },
                VarsayilanRoller = R("KotaTakip") },
            new() {
                Anahtar = "kota.rapor", Modul = "kota", Baslik = "Kota Raporlama", Ikon = "fe-trending-up",
                Kapsam = new[] { new SayfaKapsami("Finans", "KotaRapor") },
                Baglantilar = new[] { new SayfaBaglantisi("Raporlama", "Finans", "KotaRapor", "Index") },
                VarsayilanRoller = R("KotaTakip") },
            new() {
                Anahtar = "kota.tedarikci", Modul = "kota", Baslik = "Tedarikçiler", Ikon = "fe-package",
                Kapsam = new[] { new SayfaKapsami("Finans", "Tedarikci") },
                Baglantilar = new[] { new SayfaBaglantisi("Tedarikçiler", "Finans", "Tedarikci", "Index") },
                VarsayilanRoller = R("KotaTakip") },

            // ── Cihaz Takip ──────────────────────────────────────
            new() {
                Anahtar = "cihaz.dosya", Modul = "cihaz", Baslik = "Takip Dosyaları", Ikon = "fe-folder",
                Aciklama = "Tedarikçi cihaz dosyaları, kurumlar, sözleşmeler ve faturalama planı kalemleri",
                Kapsam = new[] { new SayfaKapsami("CihazTakip", "Dosya"), new SayfaKapsami("CihazTakip", "Sozlesme") },
                Baglantilar = new[] { new SayfaBaglantisi("Takip Dosyaları", "CihazTakip", "Dosya", "Index") },
                VarsayilanRoller = R("KotaTakip") },
            new() {
                Anahtar = "cihaz.cihaz", Modul = "cihaz", Baslik = "Cihazlar", Ikon = "fe-cpu",
                Aciklama = "Seri numaralı cihazlar ve kurum yerleşimleri",
                Kapsam = new[] { new SayfaKapsami("CihazTakip", "Cihaz") },
                Baglantilar = new[] { new SayfaBaglantisi("Cihazlar", "CihazTakip", "Cihaz", "Index") },
                VarsayilanRoller = R("KotaTakip") },
            new() {
                Anahtar = "cihaz.fatura", Modul = "cihaz", Baslik = "Fatura Kontrol", Ikon = "fe-check-square",
                Aciklama = "Tedarikçi faturalarını yükleme, faturadan tanım çıkarma, aylık kontrol ve ay kapanışı",
                Kapsam = new[] { new SayfaKapsami("CihazTakip", "Fatura"), new SayfaKapsami("CihazTakip", "Oneri") },
                Baglantilar = new[] {
                    new SayfaBaglantisi("Fatura Kontrol", "CihazTakip", "Fatura", "Index"),
                    new SayfaBaglantisi("Tanım Önerileri", "CihazTakip", "Oneri", "Index") },
                VarsayilanRoller = R("KotaTakip") },
            new() {
                Anahtar = "cihaz.plan", Modul = "cihaz", Baslik = "Faturalama Planı", Ikon = "fe-calendar",
                Aciklama = "Ay ay beklenen tedarikçi faturaları",
                Kapsam = new[] { new SayfaKapsami("CihazTakip", "Plan") },
                Baglantilar = new[] { new SayfaBaglantisi("Faturalama Planı", "CihazTakip", "Plan", "Index") },
                VarsayilanRoller = R("KotaTakip") },
            new() {
                Anahtar = "cihaz.musterino", Modul = "cihaz", Baslik = "Müşteri No Eşleşmeleri", Ikon = "fe-link",
                Aciklama = "Tedarikçi müşteri numarası (Abbott Ship-to) ↔ hastane",
                Kapsam = new[] { new SayfaKapsami("CihazTakip", "MusteriNo") },
                Baglantilar = new[] { new SayfaBaglantisi("Müşteri No (Ship-to)", "CihazTakip", "MusteriNo", "Index") },
                VarsayilanRoller = R("KotaTakip") },
            new() {
                Anahtar = "fiyat.birimfiyat", Modul = "fiyat", Baslik = "Birim Fiyat Karşılaştırma", Ikon = "fe-percent",
                Kapsam = new[] { new SayfaKapsami("BirimFiyat", "Karsilastirma") },
                Baglantilar = new[] { new SayfaBaglantisi("Birim Fiyat", "BirimFiyat", "Karsilastirma", "Index") },
                VarsayilanRoller = R("Muhasebe", "KotaTakip", "İhale", "Birim") },

            // ── İhale ────────────────────────────────────────────
            new() {
                Anahtar = "ihale.ihale", Modul = "ihale", Baslik = "İhaleler", Ikon = "fe-briefcase",
                Kapsam = new[] { new SayfaKapsami("Ihale", "Ihale") },
                Baglantilar = new[] { new SayfaBaglantisi("İhale Listesi", "Ihale", "Ihale", "Index"),
                                      new SayfaBaglantisi("Yeni İhale", "Ihale", "Ihale", "Create") },
                VarsayilanRoller = R("İhale") },

            // ── Muhasebe ─────────────────────────────────────────
            new() {
                Anahtar = "muhasebe.cari", Modul = "muhasebe", Baslik = "Cari Hesaplar", Ikon = "fe-book",
                Kapsam = new[] { new SayfaKapsami("Muhasebe", "Cari") },
                Baglantilar = new[] { new SayfaBaglantisi("Cari Listesi", "Muhasebe", "Cari", "Index"),
                                      new SayfaBaglantisi("Cari Ekle", "Muhasebe", "Cari", "Create") },
                VarsayilanRoller = R("Muhasebe") },
            new() {
                Anahtar = "muhasebe.fatura", Modul = "muhasebe", Baslik = "Fatura Takip", Ikon = "fe-file-text",
                Kapsam = new[] { new SayfaKapsami("Muhasebe", "Invoice") },
                Baglantilar = new[] { new SayfaBaglantisi("Fatura Listesi", "Muhasebe", "Invoice", "Index"),
                                      new SayfaBaglantisi("Fatura Ekle", "Muhasebe", "Invoice", "AddInvoice"),
                                      new SayfaBaglantisi("Fatura Analiz", "Muhasebe", "Invoice", "AnalizPaneli"),
                                      new SayfaBaglantisi("Raporlama", "Muhasebe", "Invoice", "ExportToExcelView") },
                VarsayilanRoller = R("Muhasebe") },
            new() {
                Anahtar = "muhasebe.masraf", Modul = "muhasebe", Baslik = "Personel Masraf Raporları", Ikon = "fe-dollar-sign",
                Aciklama = "Tüm personelin masraf raporları ve hesap kesim dönemleri",
                Kapsam = new[] { new SayfaKapsami("Admin", "AdminExpenseReport"), new SayfaKapsami("Admin", "AdminBillingCycle") },
                Baglantilar = new[] { new SayfaBaglantisi("Masraf Raporları", "Admin", "AdminExpenseReport", "Index"),
                                      new SayfaBaglantisi("Masraf Grafikleri", "Admin", "AdminExpenseReport", "Charts"),
                                      new SayfaBaglantisi("Masraf Kategorileri", "Admin", "AdminExpenseReport", "Kategoriler"),
                                      new SayfaBaglantisi("Kart Kullanıcıları", "Admin", "AdminExpenseReport", "Kartlar") },
                VarsayilanRoller = R("Muhasebe", "Finans") },

            // ── Evrak ────────────────────────────────────────────
            new() {
                Anahtar = "evrak.evrak", Modul = "evrak", Baslik = "Evraklar", Ikon = "fe-folder",
                Kapsam = new[] { new SayfaKapsami("Evrak", "Document") },
                Baglantilar = new[] { new SayfaBaglantisi("Evrak Listesi", "Evrak", "Document", "Index"),
                                      new SayfaBaglantisi("Evrak Ekle", "Evrak", "Document", "AddDocument") },
                VarsayilanRoller = R("Evrak", "Muhasebe", "Finans") },

            // ── İnsan Kaynakları ─────────────────────────────────
            new() {
                Anahtar = "ik.izin", Modul = "ik", Baslik = "İzin İşlemleri", Ikon = "fe-calendar",
                Kapsam = new[] { new SayfaKapsami("InsanKaynaklari", "Leave") },
                Baglantilar = new[] { new SayfaBaglantisi("İzin İşlemleri", "InsanKaynaklari", "Leave", "Index"),
                                      new SayfaBaglantisi("Organizasyon Şeması", "InsanKaynaklari", "Leave", "Organizasyon") },
                VarsayilanRoller = R("İnsan Kaynakları") },
            new() {
                Anahtar = "ik.egitim", Modul = "ik", Baslik = "Eğitim Yönetimi", Ikon = "fe-award",
                Aciklama = "Online / doküman / yüz yüze eğitim oluşturma, atama, yoklama",
                Kapsam = new[] { new SayfaKapsami("InsanKaynaklari", "Training") },
                Baglantilar = new[] { new SayfaBaglantisi("Eğitimler", "InsanKaynaklari", "Training", "List"),
                                      new SayfaBaglantisi("Yeni Eğitim", "InsanKaynaklari", "Training", "Create") },
                VarsayilanRoller = R("İnsan Kaynakları") },
            new() {
                Anahtar = "ik.duyuru", Modul = "ik", Baslik = "Duyurular", Ikon = "fe-volume-2",
                Aciklama = "Çalışanların ana sayfasında görünen şirket duyuruları",
                Kapsam = new[] { new SayfaKapsami("InsanKaynaklari", "Duyuru") },
                Baglantilar = new[] { new SayfaBaglantisi("Duyurular", "InsanKaynaklari", "Duyuru", "Index") },
                VarsayilanRoller = R("İnsan Kaynakları") },

            // ── IT ───────────────────────────────────────────────
            new() {
                Anahtar = "it.panel", Modul = "it", Baslik = "IT Genel Bakış", Ikon = "fe-grid",
                Kapsam = new[] { new SayfaKapsami("IT", "Panel") },
                Baglantilar = new[] { new SayfaBaglantisi("Genel Bakış", "IT", "Panel", "Index") },
                VarsayilanRoller = R("IT") },
            new() {
                Anahtar = "it.envanter", Modul = "it", Baslik = "Cihazlar", Ikon = "fe-monitor",
                Kapsam = new[] { new SayfaKapsami("IT", "Inventory") },
                Baglantilar = new[] { new SayfaBaglantisi("Cihazlar", "IT", "Inventory", "Index") },
                VarsayilanRoller = R("IT") },
            new() {
                Anahtar = "it.zimmet", Modul = "it", Baslik = "Zimmetler", Ikon = "fe-users",
                Aciklama = "Kimde ne var, zimmet ver / iade al, tutanak, Excel",
                Kapsam = new[] { new SayfaKapsami("IT", "Zimmet"), new SayfaKapsami("IT", "Assignments") },
                Baglantilar = new[] { new SayfaBaglantisi("Zimmetler", "IT", "Zimmet", "Index"),
                                      new SayfaBaglantisi("Zimmet Ver", "IT", "Zimmet", "Ver") },
                VarsayilanRoller = R("IT") },
            new() {
                Anahtar = "it.yenileme", Modul = "it", Baslik = "Lisans ve Yenilemeler", Ikon = "fe-refresh-cw",
                Aciklama = "Lisans, alan adı, SSL, abonelik bitiş takibi",
                Kapsam = new[] { new SayfaKapsami("IT", "Yenileme") },
                Baglantilar = new[] { new SayfaBaglantisi("Lisans ve Yenilemeler", "IT", "Yenileme", "Index") },
                VarsayilanRoller = R("IT") },
            new() {
                Anahtar = "it.kasa", Modul = "it", Baslik = "Şifre Kasası", Ikon = "fe-lock",
                Aciklama = "Herkes yalnızca kendi kayıtlarını görür (Yönetici dahil)",
                Kapsam = new[] { new SayfaKapsami("IT", "Kasa") },
                Baglantilar = new[] { new SayfaBaglantisi("Şifre Kasası", "IT", "Kasa", "Index") },
                VarsayilanRoller = R("IT") },
        };

        /// <summary>
        /// Girişte açılacak sayfa: kullanıcının rollerine bu sırayla bakılır,
        /// rolün giriş sayfası açıksa oraya gider. Hiçbiri tutmazsa ilk açık sayfa.
        /// </summary>
        public static readonly IReadOnlyList<(string Rol, string Sayfa)> GirisSirasi = new List<(string, string)>
        {
            ("Muhasebe", "muhasebe.cari"),
            ("IT", "it.panel"),
            ("Lojistik", "lojistik.dashboard"),
            ("KotaTakip", "kota.kota"),
            ("İstatistik", "istatistik.dashboard"),
            ("İstatistikGiris", "istatistik.kullanim"),
            ("İhale", "ihale.ihale"),
            ("Evrak", "evrak.evrak"),
            ("İnsan Kaynakları", "ik.izin"),
            ("Aplikasyon", "istatistik.rapor"),
            ("Birim", "fiyat.birimfiyat"),
            ("Kullanıcı", "kisisel.anasayfa"),
        };

        // ── Arama ────────────────────────────────────────────────

        private static readonly Dictionary<string, SayfaTanimi> _anahtar =
            Sayfalar.ToDictionary(s => s.Anahtar, StringComparer.OrdinalIgnoreCase);

        // "area|controller|action" → sayfa ; "area|controller|" → sayfa
        private static readonly Dictionary<string, SayfaTanimi> _rota = RotaTablosu();

        private static Dictionary<string, SayfaTanimi> RotaTablosu()
        {
            var d = new Dictionary<string, SayfaTanimi>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in Sayfalar)
                foreach (var k in s.Kapsam)
                {
                    if (k.Actions.Length == 0) d.TryAdd($"{k.Area}|{k.Controller}|", s);
                    else foreach (var a in k.Actions) d.TryAdd($"{k.Area}|{k.Controller}|{a}", s);
                }
            return d;
        }

        public static SayfaTanimi? Bul(string anahtar) =>
            _anahtar.TryGetValue(anahtar ?? "", out var s) ? s : null;

        /// <summary>İstek hangi katalog sayfasına düşüyor? Katalogda değilse null.</summary>
        public static SayfaTanimi? RotadanBul(string? area, string? controller, string? action)
        {
            area ??= ""; controller ??= ""; action ??= "";
            if (_rota.TryGetValue($"{area}|{controller}|{action}", out var s)) return s;
            return _rota.TryGetValue($"{area}|{controller}|", out s) ? s : null;
        }

        public static string ModulBasligi(string modul) =>
            Moduller.FirstOrDefault(m => m.Anahtar == modul)?.Baslik ?? modul;
    }
}
