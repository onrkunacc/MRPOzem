using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CRMOzem.Core.ViewModels
{
    public class HospitalListVm
    {
        public List<HospitalRowVm> Hospitals { get; set; } = new();
        public HospitalListSummaryVm Summary { get; set; } = new();
    }

    public class HospitalRowVm
    {
        public int HospitalID { get; set; }
        public string HospitalName { get; set; } = "";
        public string? Address { get; set; }
        public string? Phone { get; set; }

        public int AktifBirimSayisi { get; set; }
        public int ToplamBirimKaydi { get; set; }
        public List<string> AktifBirimAdlari { get; set; } = new();

        public int TestTemplateSayisi { get; set; }
        /// <summary>Girilen son aylık istatistiğin ayı.</summary>
        public DateTime? SonVeriTarihi { get; set; }

        public bool Aktif { get; set; } = true;
        public DateTime? IhaleTarihi { get; set; }
        public string? IhaleNumarasi { get; set; }
        /// <summary>Son 12 ayda girilen toplam kullanım.</summary>
        public int Son12AyKullanim { get; set; }
    }

    public class HospitalListSummaryVm
    {
        public int ToplamHastane { get; set; }
        public int AktifBirimToplam { get; set; }
        public int VerisiOlanHastane { get; set; }
        public int TestTanimliHastane { get; set; }
    }
}