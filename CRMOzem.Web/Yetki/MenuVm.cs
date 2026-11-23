namespace CRMOzem.Web.Yetki
{
    public sealed class MenuVm
    {
        public List<MenuGrupVm> Gruplar { get; } = new();
        public int BaglantiSayisi => Gruplar.Sum(g => g.Baglantilar.Count);
    }

    public sealed class MenuGrupVm
    {
        public string Anahtar { get; init; } = "";
        public string Baslik { get; init; } = "";
        public string Ikon { get; init; } = "fe-grid";
        public bool Aktif { get; set; }
        public List<MenuBaglantiVm> Baglantilar { get; } = new();
    }

    public sealed class MenuBaglantiVm
    {
        public string Baslik { get; init; } = "";
        public string Ikon { get; init; } = "fe-circle";
        public string Area { get; init; } = "";
        public string Controller { get; init; } = "";
        public string Action { get; init; } = "";
        public bool Aktif { get; set; }
        /// <summary>Sağda küçük sayı rozeti (ör. onay bekleyen kullanıcı).</summary>
        public int? Rozet { get; init; }
    }
}
