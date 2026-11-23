using CRMOzem.Core.Inventory;
using CRMOzem.Core.Models;
using CRMOzem.Core.ViewModels;
using CRMOzem.Web.Egitim;

namespace CRMOzem.Web.Models
{
    /// <summary>Çalışan ana sayfası.</summary>
    public class AnaSayfaVm
    {
        public string Ad { get; set; } = "";
        public string? Unvan { get; set; }

        // Hangi bölümler gösterilsin (kişinin yetkisine göre)
        public bool IzinAcik { get; set; }
        public bool MasrafAcik { get; set; }
        public bool EgitimAcik { get; set; }

        public List<BekleyenIsVm> BekleyenIsler { get; set; } = new();

        // İzin
        public LeaveBalanceVm? Bakiye { get; set; }
        public List<LeaveRequest> YaklasanIzinlerim { get; set; } = new();
        public List<(string Ad, DateTime Bas, DateTime Bit, string Tur)> EkiptenIzinliler { get; set; } = new();

        // Masraf
        public decimal BuAyMasraf { get; set; }
        public int BuAyKalem { get; set; }
        public decimal GecenAyMasraf { get; set; }
        public int? BuAyRaporId { get; set; }
        public List<ExpenseDetail> SonMasraflar { get; set; } = new();

        // Zimmet
        public List<(Asset Cihaz, DateTime VerilisUtc)> Zimmetlerim { get; set; } = new();

        // Duyurular
        public List<Duyuru> Duyurular { get; set; } = new();
    }

    public class BekleyenIsVm
    {
        public string Ikon { get; set; } = "fe-circle";
        public string Metin { get; set; } = "";
        public string? Alt { get; set; }
        public string Adres { get; set; } = "#";
        /// <summary>0 normal, 1 yaklaşıyor, 2 acil / gecikti</summary>
        public int Oncelik { get; set; }
    }
}
