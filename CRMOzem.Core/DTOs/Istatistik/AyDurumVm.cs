using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CRMOzem.Core.DTOs.Istatistik
{
    public class AyDurumVm
    {
        public int Ay { get; set; }          // 1-12
        public bool GeldiMi { get; set; }
        public string? Not { get; set; }
        public string? UpdatedAtText { get; set; } // opsiyonel: UI’da göstermek istersen
        /// <summary>O ay için girilen istatistik toplamı (MonthlyStatistics); 0 = girilmemiş.</summary>
        public int Girilen { get; set; }
        /// <summary>O ay girilen test çeşidi.</summary>
        public int GirilenTest { get; set; }
        /// <summary>Ay henüz bitmedi (bu ay ya da sonrası).</summary>
        public bool Ileride { get; set; }
    }
}
