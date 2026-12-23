using CRMOzem.Core.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CRMOzem.Core.ViewModels
{
    public class HospitalTestSetRowVm
    {
        public int TestID { get; set; }
        public string TestName { get; set; } = "";
        public string? SutCode { get; set; }
        // ── YENİ ──
        public string? Kategori { get; set; }
        public string? Platform { get; set; }
        public TestGirisTipi GirisTipi { get; set; }
        public int? KutuBasinaAdet { get; set; }

        public bool IsActive { get; set; }
        public bool IsLinked { get; set; }

        /// <summary>"grup" (test grubu), "grupsuz" (gruba alınmamış reaktif) ya da "diger" (sarf, kalibratör, kontrol).</summary>
        public string Tur { get; set; } = "grupsuz";
        /// <summary>Gruptaki ürünlerin referansları (grupsuz reaktifte kendi kodu).</summary>
        public List<string> Referanslar { get; set; } = new();
        public List<string> Platformlar { get; set; } = new();
        /// <summary>Bu hastanede bu teste girilen son istatistik ayı.</summary>
        public DateTime? SonIstatistik { get; set; }
    }
}
