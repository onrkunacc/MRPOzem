using CRMOzem.Core.ViewModels;

namespace CRMOzem.Business.Interfaces
{
    public interface IKotaRaporService
    {
        Task<KotaRaporVm> BuildAsync(KotaRaporFiltre filtre, CancellationToken ct = default);
    }
}
