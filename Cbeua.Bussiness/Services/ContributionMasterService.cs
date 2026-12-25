using Cbeua.Domain.DTO;
using Cbeua.Domain.Entities;
using Cbeua.Domain.Interfaces.IRepositories;
using Cbeua.Domain.Interfaces.IServices;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Cbeua.Bussiness.Services
{
    public class ContributionMasterService : IContributionMasterService
    {
        private readonly IContributionMasterRepository _repo;

        public ContributionMasterService(IContributionMasterRepository repo)
        {
            _repo = repo;
        }

        public async Task<CustomApiResponse> GetAllContributionMastersAsync()
        {
            try
            {
                var masters = await _repo.GetAllContributionMasters();
                return new CustomApiResponse
                {
                    IsSucess = true,
                    StatusCode = 200,
                    Value = masters
                };
            }
            catch (Exception ex)
            {
                return new CustomApiResponse
                {
                    IsSucess = false,
                    Error = $"Exception: {ex.Message} | Inner: {ex.InnerException?.Message}",
                    StatusCode = 500
                };
            }
        }

        public async Task<CustomApiResponse> GetByIdAsync(long masterId)
        {
            try
            {
                var master = await _repo.GetByIdAsync(masterId);
                if (master == null)
                    return new CustomApiResponse
                    {
                        IsSucess = false,
                        Error = "Contribution master not found",
                        StatusCode = 404
                    };

                return new CustomApiResponse
                {
                    IsSucess = true,
                    StatusCode = 200,
                    Value = master
                };
            }
            catch (Exception ex)
            {
                return new CustomApiResponse
                {
                    IsSucess = false,
                    Error = $"Exception: {ex.Message}",
                    StatusCode = 500
                };
            }
        }

        public async Task<CustomApiResponse> DeleteAsync(long masterId)
        {
            try
            {
                var master = await _repo.GetById(masterId);
                if (master == null)
                    return new CustomApiResponse
                    {
                        IsSucess = false,
                        Error = "Contribution master not found",
                        StatusCode = 404
                    };

                if (master.ContributionStatus?.Trim().ToUpper() == "APPROVED")
                    return new CustomApiResponse
                    {
                        IsSucess = false,
                        Error = "Approved contributions cannot be deleted",
                        StatusCode = 400
                    };

                _repo.Delete(master);
                await _repo.SaveChangesAsync();

                return new CustomApiResponse
                {
                    IsSucess = true,
                    StatusCode = 200,
                    Value = "Contribution deleted successfully"
                };
            }
            catch (Exception ex)
            {
                return new CustomApiResponse
                {
                    IsSucess = false,
                    Error = $"Exception: {ex.Message} | Inner: {ex.InnerException?.Message}",
                    StatusCode = 500
                };
            }
        }

        public async Task<CustomApiResponse> ForwardAsync(long masterId)
        {
            try
            {
                var master = await _repo.GetById(masterId);
                if (master == null)
                    return new CustomApiResponse
                    {
                        IsSucess = false,
                        Error = "Contribution master not found",
                        StatusCode = 404
                    };

                if (master.ContributionStatus?.Trim().ToLower() != "uploaded")
                    return new CustomApiResponse
                    {
                        IsSucess = false,
                        Error = "Only Uploaded contributions can be forwarded for approval",
                        StatusCode = 400
                    };

                master.ContributionStatus = "Forwarded";

                _repo.Update(master);
                await _repo.SaveChangesAsync();

                return new CustomApiResponse
                {
                    IsSucess = true,
                    StatusCode = 200,
                    Value = "Contribution forwarded for approval successfully"
                };
            }
            catch (Exception ex)
            {
                return new CustomApiResponse
                {
                    IsSucess = false,
                    Error = $"Exception: {ex.Message} | Inner: {ex.InnerException?.Message}",
                    StatusCode = 500
                };
            }
        }

        // Read-only: what pressing Approve would post now, and what would stay pending.
        public async Task<CustomApiResponse> GetApprovalPreviewAsync(long masterId)
        {
            try
            {
                if (await _repo.GetById(masterId) == null)
                    return new CustomApiResponse
                    {
                        IsSucess = false,
                        Error = "Contribution master not found",
                        StatusCode = 404
                    };

                var check = await _repo.CheckForApprovalAsync(masterId);
                var readyAmount = check.ReadyRows.Sum(r => r.Amount);

                return new CustomApiResponse
                {
                    IsSucess = true,
                    StatusCode = 200,
                    Value = new
                    {
                        TotalEntries = check.TotalRows,
                        check.TotalAmount,
                        ReadyEntries = check.ReadyRows.Count,
                        ReadyAmount = readyAmount,
                        PendingEntries = check.TotalRows - check.PostedRows - check.ReadyRows.Count,
                        PendingAmount = check.TotalAmount - check.PostedAmount - readyAmount,
                        PostedEntries = check.PostedRows,
                        check.PostedAmount,
                        // One row can have more than one problem.
                        ParkedCount = check.Parked,
                        NewMemberCount = check.NewMembers,
                        WrongBranchCount = check.WrongBranch,
                        WrongCircleCount = check.WrongCircle
                    }
                };
            }
            catch (Exception ex)
            {
                return new CustomApiResponse
                {
                    IsSucess = false,
                    Error = $"Exception: {ex.Message} | Inner: {ex.InnerException?.Message}",
                    StatusCode = 500
                };
            }
        }

        public async Task<CustomApiResponse> ApproveAsync(long masterId, int currentUserId, bool approve)
        {
            try
            {
                using var gate = await _repo.LockPostingAsync();

                var master = await _repo.GetById(masterId);
                if (master == null)
                    return new CustomApiResponse
                    {
                        IsSucess = false,
                        Error = "Contribution master not found",
                        StatusCode = 404
                    };

                var status = master.ContributionStatus?.Trim().ToLower();
                bool secondApproval = status == "approved";

                // An approved contribution can be approved again (pending rows), but not rejected.
                if (status != "forwarded" && !(secondApproval && approve))
                    return new CustomApiResponse
                    {
                        IsSucess = false,
                        Error = "Only forwarded contributions can be approved or rejected",
                        StatusCode = 400
                    };

                int approvedCount = 0;

                if (approve)
                {
                    var check = await _repo.CheckForApprovalAsync(masterId);

                    // ReadyRows = clean rows that are not yet in Accounts.
                    // Parked, new member, wrong branch and wrong circle rows stay pending.
                    if (check.ReadyRows.Count == 0)
                        return new CustomApiResponse
                        {
                            IsSucess = false,
                            Error = "No clean pending rows to approve.",
                            StatusCode = 400
                        };

                    approvedCount = check.ReadyRows.Count;
                    await _repo.AddReadyRowsAsync(check.ReadyRows);

                    master.isApproved = true;
                    master.ContributionStatus = "Approved";
                    master.ApprovedDate = DateTime.UtcNow.ToString("o");
                    master.ApprovedBy = currentUserId.ToString();
                }
                else
                {
                    master.isApproved = false;
                    master.ContributionStatus = "Rejected";
                    master.ApprovedDate = DateTime.UtcNow.ToString("o");
                    master.ApprovedBy = currentUserId.ToString();
                }

                _repo.Update(master);
                await _repo.SaveChangesAsync();

                return new CustomApiResponse
                {
                    IsSucess = true,
                    StatusCode = 200,
                    Value = approve
                        ? new { Message = "Contribution approved and posted to accounts successfully", ApprovedCount = approvedCount }
                        : new { Message = "Contribution rejected successfully" }
                };
            }
            catch (Exception ex)
            {
                return new CustomApiResponse
                {
                    IsSucess = false,
                    Error = $"Exception: {ex.Message} | Inner: {ex.InnerException?.Message}",
                    StatusCode = 500
                };
            }
        }

        public async Task<CustomApiResponse> GetParkedDetailsAsync(long masterId, int pageNumber, int pageSize)
        {
            try
            {
                var master = await _repo.GetByIdAsync(masterId);
                if (master == null)
                    return new CustomApiResponse
                    {
                        IsSucess = false,
                        Error = "Contribution master not found",
                        StatusCode = 404
                    };

                var parked = await _repo.GetParkedDetailsAsync(masterId);

                var totalCount = parked.Count;
                var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);

                var paged = parked
                    .Skip((pageNumber - 1) * pageSize)
                    .Take(pageSize)
                    .ToList();

                return new CustomApiResponse
                {
                    IsSucess = true,
                    StatusCode = 200,
                    Value = new
                    {
                        MasterId = masterId,
                        TotalCount = totalCount,
                        TotalPages = totalPages,
                        PageNumber = pageNumber,
                        PageSize = pageSize,
                        Items = paged
                    }
                };
            }
            catch (Exception ex)
            {
                return new CustomApiResponse
                {
                    IsSucess = false,
                    Error = $"Exception: {ex.Message} | Inner: {ex.InnerException?.Message}",
                    StatusCode = 500
                };
            }
        }
    }
}