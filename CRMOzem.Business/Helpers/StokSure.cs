using System;

namespace CRMOzem.Business.Helpers
{
    /// <summary>
    /// "Kaç ay yeter" değerini okunur metne çevirir: 0,3 ay → "1 hafta",
    /// 1,5 ay → "1 ay 2 hafta", 2 ay → "2 ay". Hesap yine ay cinsinden
    /// yapılır; bu yalnızca gösterim içindir.
    /// </summary>
    public static class StokSure
    {
        private const decimal AydakiHafta = 4.345m; // 365 / 12 / 7

        public static string Metin(decimal? ay)
        {
            if (!ay.HasValue) return "—";
            if (ay.Value <= 0m) return "tükendi";
            if (ay.Value * 30.4m < 7m) return "1 haftadan az";

            var tamAy = (int)Math.Floor(ay.Value);
            var hafta = (int)Math.Round((ay.Value - tamAy) * AydakiHafta, MidpointRounding.AwayFromZero);
            if (hafta >= 4) { tamAy++; hafta = 0; }

            if (tamAy == 0) return $"{hafta} hafta";
            if (hafta == 0) return $"{tamAy} ay";
            return $"{tamAy} ay {hafta} hafta";
        }
    }
}
