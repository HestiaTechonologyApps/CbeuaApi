using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Cbeua.Domain.DTO
{
    public class AccountsDTO
    {
        public long AccountId { get; set; }
        public int CircleId { get; set; }
        public int BranchId { get; set; }
        public int MemeberId { get; set; }
        public int MonthCode { get; set; }
        public int YearOf { get; set; }
        public decimal Amount { get; set; }
        public int TransMode { get; set; }
        public string Reference { get; set; } = "";
        public string Remark { get; set; } = "";
        public List<AuditLogDTO> AuditLogs { get; set; } = new List<AuditLogDTO>();
    }
    namespace Cbeua.Domain.DTO
    {
        //new code
        public class ApprovalCheckDto
        {
            public int Parked { get; set; }
            public int NewMembers { get; set; }
            public int WrongBranch { get; set; }
            public int WrongCircle { get; set; }
            public bool HasDiscrepancies => Parked + NewMembers + WrongBranch + WrongCircle > 0;
            public int TotalRows { get; set; }
            public decimal TotalAmount { get; set; }
            public int PostedRows { get; set; }
            public decimal PostedAmount { get; set; }
            public List<AccountReadyDto> ReadyRows { get; set; } = new();
        }
        public class AccountReadyDto
        {
            public long ContributionDetailId { get; set; }
            public long ContributionMasterId { get; set; }
            public int MemberId { get; set; }
            public int BranchId { get; set; }
            public int CircleId { get; set; }
            public int MonthCode { get; set; }
            public int YearOf { get; set; }
            public decimal Amount { get; set; }
        }
    }
}