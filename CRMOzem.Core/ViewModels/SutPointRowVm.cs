using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CRMOzem.Core.ViewModels
{
    public class SutPointRowVm
    {
        public int TestID { get; set; }
        public string TestName { get; set; }
        /// <summary>Referans/stok kodu (Test.SutCode) — yalnızca gösterim.</summary>
        public string? SutCode { get; set; }
        /// <summary>SGK SUT kodu (Test.SgkSutKodu) — ihale takibi eşleşmesi.</summary>
        public string? SgkSutKodu { get; set; }
        public decimal? Point { get; set; } // null olabilir
        /// <summary>Test grubu mu (altında ürün olan ya da "İstatistik testi" kategorisindeki ana test)?</summary>
        public bool Grup { get; set; }
        /// <summary>Gruptaki ürünlerin referans kodları (grupsuz reaktifte kendi kodu).</summary>
        public List<string> Referanslar { get; set; } = new();
        public string? Platform { get; set; }
    }
}
