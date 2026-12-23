using System;
using System.Collections.Generic;
using System.Linq;

namespace CRMOzem.Core.ViewModels
{
    /// <summary>İstatistik › Raporlama: girilen istatistikten aylık kullanım raporu.</summary>
    public class KullanimRaporVm
    {
        public int? HastaneID { get; set; }
        public int? TestID { get; set; }
        public DateTime Baslangic { get; set; }
        public DateTime Bitis { get; set; }
        /// <summary>"test": satırlar test; "hastane": satırlar hastane.</summary>
        public string Gorunum { get; set; } = "test";

        public string? HastaneAdi { get; set; }
        public string? TestAdi { get; set; }

        public List<KrSecenek> Hastaneler { get; set; } = new();
        public List<KrSecenek> Testler { get; set; } = new();

        public List<DateTime> Aylar { get; set; } = new();
        public List<KrSatir> Satirlar { get; set; } = new();
        public int[] AyToplamlari { get; set; } = Array.Empty<int>();

        public int Toplam => Satirlar.Sum(s => s.Toplam);
        public int VeriOlanAy => AyToplamlari.Count(x => x > 0);
        public double AylikOrtalama => VeriOlanAy == 0 ? 0 : (double)Toplam / VeriOlanAy;
        public int HastaneSayisi { get; set; }
        public bool Kirpildi { get; set; }
    }

    public class KrSecenek
    {
        public int Id { get; set; }
        public string Ad { get; set; } = "";
    }

    public class KrSatir
    {
        public int Id { get; set; }
        public string Ad { get; set; } = "";
        public string? Alt { get; set; }
        public int[] Aylik { get; set; } = Array.Empty<int>();
        public int Toplam => Aylik.Sum();
        public int VeriOlanAy => Aylik.Count(x => x > 0);
        public double Ortalama => VeriOlanAy == 0 ? 0 : (double)Toplam / VeriOlanAy;
        /// <summary>Son ayın, önceki aya göre % değişimi (ikisi de girilmişse).</summary>
        public int? SonDegisim
        {
            get
            {
                if (Aylik.Length < 2) return null;
                var son = Aylik[^1]; var once = Aylik[^2];
                if (son == 0 || once == 0) return null;
                return (int)Math.Round((son - once) * 100.0 / once);
            }
        }
    }
}
