using Cbeua.Domain.DTO;
using Cbeua.Domain.DTO.Cbeua.Domain.DTO;
using Cbeua.Domain.Entities;
using Cbeua.Domain.Interfaces.IRepositories;
using Cbeua.InfraCore.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Cbeua.Core.Repositories
{
    public class ContributionMasterRepository : IContributionMasterRepository
    {
        private readonly AppDbContext _context;
        private readonly IMemoryCache _cache;

        public ContributionMasterRepository(AppDbContext context, IMemoryCache cache)
        {
            _context = context;
            _cache = cache;
        }


        public async Task<List<ContributionMasterListDTO>> GetAllContributionMasters()
        {
            return await (
                from cm in _context.ContributionMasters
                join month in _context.Months
                    on cm.Month equals month.MonthCode.ToString()
                where cm.ContributionStatus.Trim().ToUpper() == "FORWARDED" ||
                      cm.ContributionStatus.Trim().ToUpper() == "APPROVED"
                orderby cm.ContributionMasterId descending
                select new ContributionMasterListDTO
                {
                    ContributionMasterId = cm.ContributionMasterId,
                    FileName = cm.FileName,
                    FileLocation = cm.FileLocation,
                    FileType = cm.FileType,
                    FileExtension = cm.FileExtension,
                    FileSize = cm.FileSize,
                    Month = cm.Month,
                    MonthName = month.MonthName,
                    Year = cm.Year,
                    Circle = cm.Circle,
                    TotalAmount = cm.totalamount,
                    TotalEntry = cm.totalentry,
                    ContributionStatus = cm.ContributionStatus,
                    NewMemberCount = cm.NewMemberCount,
                    ApprovedBy = cm.ApprovedBy,
                    ApprovedDate = cm.ApprovedDate,
                    IsApproved = cm.isApproved
                }
            ).AsNoTracking().ToListAsync();
        }
        public async Task<ContributionMaster?> GetById(long masterId)
        {
            return await _context.ContributionMasters
                .FirstOrDefaultAsync(m => m.ContributionMasterId == masterId);
        }

        public async Task<ContributionMasterDTO?> GetByIdAsync(long masterId)
        {
            return await (
                from master in _context.ContributionMasters
                join year in _context.YearMasters
                    on master.Year equals year.YearName.ToString()
                join month in _context.Months
              on master.Month equals month.MonthCode.ToString()
                where master.ContributionMasterId == masterId
                select new ContributionMasterDTO
                {
                    ContributionMasterId = master.ContributionMasterId,
                    FileName = master.FileName,
                    FileLocation = master.FileLocation,
                    FileType = master.FileType,
                    FileExtension = master.FileExtension,
                    FileSize = master.FileSize,
                    Month = master.Month,
                    Year = master.Year,
                    Circle = master.Circle,
                    totalamount = master.totalamount,
                    totalentry = master.totalentry,
                    NewMemberCount = master.NewMemberCount,
                    ContributionStatus = master.ContributionStatus,
                    isApproved = master.isApproved,
                    ApprovedBy = master.ApprovedBy,
                    ApprovedDate = master.ApprovedDate,
                    YearOf = year.YearOf,
                    MonthName = month.MonthName,
                }
            ).FirstOrDefaultAsync();
        }

        public async Task AddAsync(ContributionMaster master)
        {
            await _context.ContributionMasters.AddAsync(master);
        }

        public void Update(ContributionMaster master)
        {
            _context.ContributionMasters.Update(master);
        }

        public void Delete(ContributionMaster master)
        {
            _context.ContributionMasters.Remove(master);
        }

        //public async Task<List<AccountReadyDto>> GetDetailsWithLookupsAsync(long masterId)
        //{
        //    var rawDetails = await (
        //        from detail in _context.ContributionDetails
        //        where detail.ContributionMasterId == masterId && !detail.isParked
        //        select new
        //        {
        //            detail.ContributionDetailId,
        //            detail.ContributionMasterId,
        //            MemberId = _context.Members
        //                .Where(m => m.StaffNo.ToString() == detail.StaffNo && !m.IsDeleted)
        //                .Select(m => (int?)m.MemberId)
        //                .FirstOrDefault(),
        //            BranchId = _context.Branches
        //                .Where(b => b.DpCode.ToString() == detail.DpCode && !b.IsDeleted)
        //                .Select(b => (int?)b.BranchId)
        //                .FirstOrDefault(),
        //            CircleId = detail.Circle == null
        //                ? (int?)null
        //                : _context.Circles
        //                    .Where(c => c.CircleCode == detail.Circle && !c.IsDeleted)
        //                    .Select(c => (int?)c.CircleId)
        //                    .FirstOrDefault(),
        //            detail.Month,
        //            detail.Year,
        //            detail.Amount
        //        }
        //    ).ToListAsync();

        //    // Guard: skip rows that couldn't resolve a valid Member/Branch —
        //    // these would otherwise insert an Accounts row with a null/invalid FK.
        //    var invalidRows = rawDetails.Where(d => d.MemberId == null || d.BranchId == null).ToList();
        //    if (invalidRows.Any())
        //    {
        //        // TODO: decide how you want to surface these — log, park, or throw.
        //        // For now they're filtered out silently below.
        //    }

        //    return rawDetails
        //        .Where(d => d.MemberId != null && d.BranchId != null)
        //        .Select(d => new AccountReadyDto
        //        {
        //            ContributionDetailId = d.ContributionDetailId,
        //            ContributionMasterId = d.ContributionMasterId,
        //            MemberId = d.MemberId.Value,
        //            BranchId = d.BranchId.Value,
        //            CircleId = d.CircleId ?? 0, // adjust default/handling if CircleId is required downstream
        //            MonthCode = int.Parse(d.Month),
        //            YearOf = int.Parse(d.Year),
        //            Amount = d.Amount
        //        }).ToList();
        //}
        //new code
        public async Task<ApprovalCheckDto> CheckForApprovalAsync(long masterId)
        {
            var rows = await _context.ContributionDetails.AsNoTracking()
                .Where(d => d.ContributionMasterId == masterId)
                .ToListAsync();

            var members = (await _context.Members.AsNoTracking()
                    .Where(m => !m.IsDeleted)
                    .Select(m => new { m.StaffNo, m.MemberId })
                    .ToListAsync())
                .GroupBy(m => m.StaffNo)
                .ToDictionary(g => g.Key, g => g.First().MemberId);

            var branches = (await _context.Branches.AsNoTracking()
                    .Where(b => !b.IsDeleted)
                    .Select(b => new { b.DpCode, b.BranchId })
                    .ToListAsync())
                .GroupBy(b => b.DpCode)
                .ToDictionary(g => g.Key, g => g.First().BranchId);

            var circles = (await _context.Circles.AsNoTracking()
                    .Where(c => !c.IsDeleted && c.CircleCode != null)
                    .Select(c => new { Code = c.CircleCode!.Value, c.CircleId })
                    .ToListAsync())
                .GroupBy(c => c.Code)
                .ToDictionary(g => g.Key, g => g.First().CircleId);

            // Rows already in Accounts (posted by the old Unpark). Do not post them twice.
            var prefix = $"{masterId}/";
            var posted = (await _context.Accounts.AsNoTracking()
                    .Where(a => a.Remark.StartsWith(prefix))
                    .Select(a => a.Remark)
                    .ToListAsync())
                .ToHashSet();

            // Members already paid for this month by something other than this contribution's
            // own rows (older approvals saved the remark "Monthly Contribution", and a
            // re-uploaded month has a new master id). Do not post them again.
            var postedElsewhere = new HashSet<int>();
            if (rows.Count > 0)
            {
                int month = int.Parse(rows[0].Month);
                int year = int.Parse(rows[0].Year);

                var paidMemberIds = await _context.Accounts.AsNoTracking()
                    .Where(a => a.TransMode == 8 && a.MonthCode == month && a.YearOf == year
                             && (a.Remark == null || !a.Remark.StartsWith(prefix)))
                    .Select(a => a.MemeberId)
                    .ToListAsync();

                if (paidMemberIds.Count > 0)
                {
                    // Include deleted members: a member may have been deleted and added again.
                    var staffNoById = await _context.Members.AsNoTracking()
                        .Select(m => new { m.MemberId, m.StaffNo })
                        .ToDictionaryAsync(m => m.MemberId, m => m.StaffNo);

                    foreach (var id in paidMemberIds)
                        if (staffNoById.TryGetValue(id, out var paidStaffNo))
                            postedElsewhere.Add(paidStaffNo);
                }
            }

            var result = new ApprovalCheckDto { TotalRows = rows.Count };

            foreach (var d in rows)
            {
                int memberId = 0, branchId = 0;

                bool isMember = int.TryParse(d.StaffNo?.Trim(), out var staffNo)
                                && members.TryGetValue(staffNo, out memberId);
                bool hasBranch = int.TryParse(d.DpCode?.Trim(), out var dpCode)
                                 && branches.TryGetValue(dpCode, out branchId);
                bool hasCircle = circles.TryGetValue(d.Circle, out var circleId);

                if (d.isParked) result.Parked++;
                if (!isMember) result.NewMembers++;
                if (!hasBranch) result.WrongBranch++;
                if (!hasCircle) result.WrongCircle++;

                result.TotalAmount += d.Amount;

                var remark = $"{masterId}/{d.ContributionDetailId}";
                if (posted.Contains(remark) || (isMember && postedElsewhere.Contains(staffNo)))
                {
                    result.PostedRows++;
                    result.PostedAmount += d.Amount;
                    continue;
                }

                if (d.isParked || !isMember || !hasBranch || !hasCircle) continue;

                result.ReadyRows.Add(new AccountReadyDto
                {
                    ContributionDetailId = d.ContributionDetailId,
                    ContributionMasterId = d.ContributionMasterId,
                    MemberId = memberId,
                    BranchId = branchId,
                    CircleId = circleId,
                    MonthCode = int.Parse(d.Month),
                    YearOf = int.Parse(d.Year),
                    Amount = d.Amount
                });
            }

            return result;
        }
        public async Task AddAccountsRangeAsync(List<Accounts> accounts)
        {
            await _context.Accounts.AddRangeAsync(accounts);
        }

        public async Task AddReadyRowsAsync(IEnumerable<AccountReadyDto> rows)
        {
            await _context.Accounts.AddRangeAsync(rows.Select(d => new Accounts
            {
                CircleId = d.CircleId,
                BranchId = d.BranchId,
                MemeberId = d.MemberId,
                MonthCode = d.MonthCode,
                YearOf = d.YearOf,
                Amount = d.Amount,
                Reference = "Bank File",
                Remark = $"{d.ContributionMasterId}/{d.ContributionDetailId}",
                TransMode = 8,
            }));
        }

        // One posting at a time within this API instance.
        private static readonly SemaphoreSlim PostingGate = new(1, 1);

        public async Task<IDisposable> LockPostingAsync()
        {
            await PostingGate.WaitAsync();
            return new Releaser();
        }

        private sealed class Releaser : IDisposable
        {
            public void Dispose() => PostingGate.Release();
        }

        public Task<int> PostFixedDetailAsync(long masterId, long detailId) =>
            PostFixedRowsAsync(_context.ContributionDetails
                .Where(d => d.ContributionMasterId == masterId && d.ContributionDetailId == detailId));

        public Task<int> PostFixedMemberAsync(int staffNo)
        {
            var text = staffNo.ToString();
            return PostFixedRowsAsync(_context.ContributionDetails.Where(d => d.StaffNo == text));
        }

        public Task<int> PostFixedBranchAsync(int dpCode)
        {
            var text = dpCode.ToString();
            return PostFixedRowsAsync(_context.ContributionDetails.Where(d => d.DpCode == text));
        }

        public Task<int> PostFixedCircleAsync(int circleCode) =>
            PostFixedRowsAsync(_context.ContributionDetails.Where(d => d.Circle == circleCode));

        // After a member, branch or circle is saved, the discrepancy lists and the
        // "New Members" count on the contribution must not keep showing the old data.
        private async Task RefreshDiscrepancyScreensAsync(IQueryable<ContributionDetail> fixedRows)
        {
            _cache.Remove("lookup:staffnos");
            _cache.Remove("lookup:dpcodes");
            _cache.Remove("lookup:circles");

            var masterIds = await fixedRows.Select(d => d.ContributionMasterId).Distinct().ToListAsync();
            if (masterIds.Count == 0) return;

            var staffNos = (await _context.Members.AsNoTracking()
                .Where(m => !m.IsDeleted).Select(m => m.StaffNo).ToListAsync()).ToHashSet();

            foreach (var masterId in masterIds)
            {
                _cache.Remove($"ids:NEWMEMBERS:{masterId}");
                _cache.Remove($"ids:WRONGBRANCH:{masterId}");

                var master = await _context.ContributionMasters
                    .FirstOrDefaultAsync(m => m.ContributionMasterId == masterId);
                if (master == null) continue;

                var rowStaffNos = await _context.ContributionDetails.AsNoTracking()
                    .Where(d => d.ContributionMasterId == masterId)
                    .Select(d => d.StaffNo)
                    .ToListAsync();

                master.NewMemberCount = rowStaffNos
                    .Count(n => !int.TryParse(n?.Trim(), out var staffNo) || !staffNos.Contains(staffNo))
                    .ToString();
            }

            await _context.SaveChangesAsync();
        }

        // Posts only the given rows, only for approved contributions, and only when
        // nothing is wrong with them any more.
        private async Task<int> PostFixedRowsAsync(IQueryable<ContributionDetail> fixedRows)
        {
            using var gate = await LockPostingAsync();

            await RefreshDiscrepancyScreensAsync(fixedRows);

            var candidates = await (
                from d in fixedRows
                join m in _context.ContributionMasters
                    on d.ContributionMasterId equals m.ContributionMasterId
                where !d.isParked && m.ContributionStatus.Trim().ToUpper() == "APPROVED"
                select new { d.ContributionMasterId, d.ContributionDetailId })
                .AsNoTracking()
                .ToListAsync();

            int count = 0;

            foreach (var group in candidates.GroupBy(c => c.ContributionMasterId))
            {
                var ids = group.Select(c => c.ContributionDetailId).ToHashSet();
                var check = await CheckForApprovalAsync(group.Key);
                var ready = check.ReadyRows.Where(r => ids.Contains(r.ContributionDetailId)).ToList();
                if (ready.Count == 0) continue;

                await AddReadyRowsAsync(ready);
                await _context.SaveChangesAsync();
                count += ready.Count;
            }

            return count;
        }

        public async Task<bool> ContributionExistsForMonthYearAsync(string month, string year)
        {
            return await _context.ContributionMasters
                .AnyAsync(m => m.Month == month && m.Year == year);
        }

        public async Task SaveChangesAsync()
        {
            await _context.SaveChangesAsync();
        }
        public async Task<List<ParkedDetailDto>> GetParkedDetailsAsync(long masterId)
        {
            return await _context.ContributionDetails
                .Where(d => d.ContributionMasterId == masterId && d.isParked)
                .Select(d => new ParkedDetailDto
                {
                    ContributionDetailId = d.ContributionDetailId,
                    ContributionMasterId = d.ContributionMasterId,
                    FullString = d.FullString,
                    Circle = d.Circle,
                    Month = d.Month,
                    Year = d.Year,
                    DpCode = d.DpCode,
                    StaffNo = d.StaffNo,
                    Name = d.Name,
                    Designation = d.Designation,
                    Amount = d.Amount,
                    Total = d.Total,
                    ParkReason = d.ParkReason
                })
                .OrderBy(d => d.StaffNo)
                .ToListAsync();
        }
    }
}