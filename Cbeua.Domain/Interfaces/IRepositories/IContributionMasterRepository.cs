using Cbeua.Domain.DTO;
using Cbeua.Domain.DTO.Cbeua.Domain.DTO;
using Cbeua.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Cbeua.Domain.Interfaces.IRepositories
{
    public interface IContributionMasterRepository
    {

        Task<List<ContributionMasterListDTO>> GetAllContributionMasters();
        Task<ContributionMaster?> GetById(long masterId);
        Task<ContributionMasterDTO?> GetByIdAsync(long masterId);
        Task AddAsync(ContributionMaster master);
        void Update(ContributionMaster master);
        void Delete(ContributionMaster master);
        //Task<List<AccountReadyDto>> GetDetailsWithLookupsAsync(long masterId);
        //new code
        Task<ApprovalCheckDto> CheckForApprovalAsync(long masterId);
        Task<List<ParkedDetailDto>> GetParkedDetailsAsync(long masterId);
        Task AddAccountsRangeAsync(List<Accounts> accounts);
        Task AddReadyRowsAsync(IEnumerable<AccountReadyDto> rows);
        // Hold this while checking and saving, so the same row cannot be posted twice.
        Task<IDisposable> LockPostingAsync();
        // Automatic posting of fixed rows in months that are already approved.
        Task<int> PostFixedDetailAsync(long masterId, long detailId);
        Task<int> PostFixedMemberAsync(int staffNo);
        Task<int> PostFixedBranchAsync(int dpCode);
        Task<int> PostFixedCircleAsync(int circleCode);
        Task<bool> ContributionExistsForMonthYearAsync(string month, string year);
        Task SaveChangesAsync();
    }
}