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
    public class ContributionDetailService : IContributionDetailService
    {
        private readonly IContributionDetailRepository _repo;

        // Used to recount the totals and new member count on the master record.
        private readonly IMonthlyContributionRepository _monthlyRepo;

        // Used to post an unparked row when its month is already approved.
        private readonly IContributionMasterRepository _masterRepo;

        public ContributionDetailService(IContributionDetailRepository repo, IMonthlyContributionRepository monthlyRepo,
            IContributionMasterRepository masterRepo)
        {
            _repo = repo;
            _monthlyRepo = monthlyRepo;
            _masterRepo = masterRepo;
        }

        // Call AFTER the row change has been saved.
        private async Task RefreshMasterNumbersAsync(long masterId, bool updateNewMemberCount)
        {
            var master = await _monthlyRepo.GetContributionMasterByIdAsync(masterId);
            if (master == null) return;

            if (updateNewMemberCount)
            {
                _monthlyRepo.InvalidateMemberLookup();
                _monthlyRepo.InvalidateReportCache(masterId);

                var liveNewMembers = await _monthlyRepo.GetNewMemberCountAsync(masterId);
                master.NewMemberCount = liveNewMembers.ToString();
                await _monthlyRepo.UpdateContributionMasterAsync(master);
            }

            // Totals = only the rows that are NOT parked.
            await _monthlyRepo.RecalculateMasterTotalsAsync(masterId);
            await _monthlyRepo.SaveChangesAsync();
        }

        private async Task<bool> IsMasterApprovedAsync(long masterId)
        {
            var master = await _monthlyRepo.GetContributionMasterByIdAsync(masterId);
            return master?.ContributionStatus?.Trim().ToUpper() == "APPROVED";
        }

        public async Task<CustomApiResponse> GetByIdAsync(long detailId)
        {
            try
            {
                var detail = await _repo.GetByIdAsync(detailId);
                if (detail == null)
                    return Fail("Contribution detail not found", 404);

                return new CustomApiResponse { IsSucess = true, StatusCode = 200, Value = detail };
            }
            catch (Exception ex)
            {
                return Fail($"Exception: {ex.Message}", 500);
            }
        }

        public async Task<CustomApiResponse> ParkItemAsync(long detailId, string parkReason)
        {
            try
            {
                var detail = await _repo.GetByIdAsync(detailId);
                if (detail == null)
                    return Fail("Contribution detail not found", 404);

                if (detail.isParked)
                    return Fail("Item is already parked", 400);

                if (await IsMasterApprovedAsync(detail.ContributionMasterId))
                    return Fail("This contribution is already approved. Items cannot be parked.", 400);

                detail.isParked = true;
                detail.ParkReason = parkReason;
                detail.Parkedon = DateTime.Now;

                _repo.Update(detail);
                await _repo.SaveChangesAsync();

                string parkNote = "Item parked successfully";
                try
                {
                    await RefreshMasterNumbersAsync(detail.ContributionMasterId, updateNewMemberCount: false);
                }
                catch (Exception)
                {
                    parkNote = "Item parked successfully (header totals could not be refreshed)";
                }

                return new CustomApiResponse { IsSucess = true, StatusCode = 200, Value = parkNote };
            }
            catch (Exception ex)
            {
                return Fail($"Exception: {ex.Message}", 500);
            }
        }

        public async Task<CustomApiResponse> ParkItemsAsync(long masterId, List<long> detailIds, string parkReason)
        {
            try
            {
                if (detailIds == null || detailIds.Count == 0)
                    return Fail("Select at least one item to park.", 400);
                if (string.IsNullOrWhiteSpace(parkReason))
                    return Fail("Please provide a reason for parking.", 400);

                var notOpen = await EnsureOpenForParkingAsync(masterId);
                if (notOpen != null) return notOpen;

                int requested = detailIds.Distinct().Count();
                int parked = await _repo.ParkDetailsAsync(masterId, detailIds, parkReason.Trim());
                await RefreshMasterNumbersAsync(masterId, updateNewMemberCount: false);

                return new CustomApiResponse
                {
                    IsSucess = true,
                    StatusCode = 200,
                    Value = new { Requested = requested, Parked = parked, Skipped = requested - parked }
                };
            }
            catch (Exception ex)
            {
                return Fail($"Exception: {ex.Message} | Inner: {ex.InnerException?.Message}", 500);
            }
        }

        public async Task<CustomApiResponse> ParkDiscrepanciesAsync(long masterId, string reportType, string parkReason)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(parkReason))
                    return Fail("Please provide a reason for parking.", 400);

                var type = (reportType ?? "ALL").Trim().ToUpper();
                var allowed = new[] { "NEWMEMBERS", "WRONGBRANCH", "WRONGCIRCLE", "ALL" };
                if (!allowed.Contains(type))
                    return Fail($"Unknown report type: {reportType}.", 400);

                var notOpen = await EnsureOpenForParkingAsync(masterId);
                if (notOpen != null) return notOpen;

                var discrepancies = await _repo.GetUnparkedDiscrepancyIdsAsync(masterId);
                var ids = type == "ALL"
                    ? discrepancies.Values.SelectMany(v => v).Distinct().ToList()
                    : discrepancies[type];

                int parked = ids.Count == 0
                    ? 0
                    : await _repo.ParkDetailsAsync(masterId, ids, parkReason.Trim());
                await RefreshMasterNumbersAsync(masterId, updateNewMemberCount: false);

                return new CustomApiResponse
                {
                    IsSucess = true,
                    StatusCode = 200,
                    Value = new { ReportType = type, Parked = parked }
                };
            }
            catch (Exception ex)
            {
                return Fail($"Exception: {ex.Message} | Inner: {ex.InnerException?.Message}", 500);
            }
        }

        // If the month is already approved, the unparked row is posted to Accounts straight away.
        // Otherwise it waits for the first approval.
        public async Task<CustomApiResponse> UnParkItemAsync(long detailId, int currentUserId)
        {
            try
            {
                var detail = await _repo.GetByIdAsync(detailId);
                if (detail == null)
                    return Fail("Contribution detail not found", 404);

                if (!detail.isParked)
                    return Fail("Item is not parked", 400);

                if (!int.TryParse(detail.StaffNo, out int staffNo) ||
                    !int.TryParse(detail.DpCode, out int dpCode))
                    return Fail("Invalid data in contribution detail record", 400);

                if (await _repo.GetMemberIdByStaffNoAsync(staffNo) == null)
                    return Fail($"Member not found for StaffNo {staffNo}", 400);

                if (await _repo.GetBranchIdByDpCodeAsync(dpCode) == null)
                    return Fail($"Branch not found for DpCode {dpCode}", 400);

                if (await _repo.GetCircleIdByCircleCodeAsync(detail.Circle) == null)
                    return Fail($"Circle not found for circle code {detail.Circle}", 400);

                detail.isParked = false;
                detail.UnParkedon = DateTime.Now;

                _repo.Update(detail);
                await _repo.SaveChangesAsync();

                string unparkNote;
                try
                {
                    int postedCount = await _masterRepo.PostFixedDetailAsync(
                        detail.ContributionMasterId, detail.ContributionDetailId);

                    unparkNote = postedCount > 0
                        ? "Item unparked and posted to accounts"
                        : "Item unparked successfully. It will go to accounts on approval if not already posted";
                }
                catch (Exception)
                {
                    unparkNote = "Item unparked, but posting to accounts failed. Use Approve pending rows";
                }
                try
                {
                    await RefreshMasterNumbersAsync(detail.ContributionMasterId, updateNewMemberCount: true);
                }
                catch (Exception)
                {
                    unparkNote += " (header totals could not be refreshed)";
                }

                return new CustomApiResponse { IsSucess = true, StatusCode = 200, Value = unparkNote };
            }
            catch (Exception ex)
            {
                return Fail($"Exception: {ex.Message} | Inner: {ex.InnerException?.Message}", 500);
            }
        }

        // Bulk parking is allowed only while the contribution is "Uploaded".
        private async Task<CustomApiResponse?> EnsureOpenForParkingAsync(long masterId)
        {
            var master = await _monthlyRepo.GetContributionMasterByIdAsync(masterId);
            if (master == null)
                return Fail("Contribution master not found", 404);
            if (master.ContributionStatus?.Trim().ToUpper() != "UPLOADED")
                return Fail("Items can only be parked while the contribution is in 'Uploaded' status.", 400);
            return null;
        }

        private static CustomApiResponse Fail(string error, int statusCode) =>
            new CustomApiResponse { IsSucess = false, Error = error, StatusCode = statusCode };
    }
}