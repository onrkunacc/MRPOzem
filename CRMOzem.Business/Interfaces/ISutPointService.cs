using CRMOzem.Core.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CRMOzem.Business.Interfaces
{
    public interface ISutPointService
    {
        Task<SutPointVm> GetAsync(int year);
        /// <param name="sgkKodlari">TestID → SGK SUT kodu (boş = kodu kaldır). null ise kodlara dokunulmaz.</param>
        Task SaveAsync(int year, Dictionary<int, decimal?> pointsByTestId, Dictionary<int, string?>? sgkKodlari = null);
        Task CopyFromYearAsync(int fromYear, int toYear, bool overwrite);
    }
}
