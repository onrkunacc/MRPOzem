namespace CRMOzem.Web.Areas.Istatistik.Models
{
    /// <summary>
    /// İstatistik Dashboard — tek ay odaklı sade özet: toplam kullanım, veri girişi durumu,
    /// son 12 ay, hastaneler ve en çok kullanılan testler. Yalnızca kullanım (istatistik);
    /// gönderim gösterilmez.
    /// </summary>
    public class IstatistikOzet
    {
        public DateTime Ay { get; set; }
        public int? HastaneID { get; set; }
        public string? HastaneAdi { get; set; }
        public List<(int Id, string Ad)> Hastaneler { get; set; } = new();
        public DateTime IlkAy { get; set; }

        public int BuAy { get; set; }
        public int OncekiAy { get; set; }
        /// <summary>Seçili ay hariç önceki 12 ayın, verisi olan aylar üzerinden ortalaması.</summary>
        public int Ortalama { get; set; }
        public int TestSayisi { get; set; }

        /// <summary>Test seti tanımlı aktif hastaneler: o ay istatistik bekleniyor.</summary>
        public int Beklenen { get; set; }
        public int Girilen { get; set; }
        public List<OzetHastane> Eksikler { get; set; } = new();

        public List<OzetAy> Aylar { get; set; } = new();
        public List<OzetHastane> HastaneSatirlari { get; set; } = new();
        public List<OzetTest> Testler { get; set; } = new();

        public decimal? Degisim(int simdi, int once) =>
            once > 0 ? Math.Round((simdi - once) * 100m / once, 0) : null;
    }

    public class OzetAy
    {
        public DateTime Ay { get; set; }
        public int Toplam { get; set; }
        public int HastaneSayisi { get; set; }
    }

    public class OzetHastane
    {
        public int Id { get; set; }
        public string Ad { get; set; } = "";
        public int BuAy { get; set; }
        public int OncekiAy { get; set; }
        public int Ortalama { get; set; }
        public bool Girildi { get; set; }
        public DateTime? SonGirilenAy { get; set; }
    }

    public class OzetTest
    {
        public string Ad { get; set; } = "";
        public int BuAy { get; set; }
        public int OncekiAy { get; set; }
        public int Ortalama { get; set; }
    }
}
