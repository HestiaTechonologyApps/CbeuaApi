using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static System.Net.Mime.MediaTypeNames;

namespace Cbeua.Domain.Entities
{
    public class Member
    {





        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]

        public int MemberId { get; set; }

         public int StaffNo { get; set; }

        public int? OldStaffNo { get; set; }


        public int? DesignationId { get; set; }
        public int? CategoryId { get; set; }
        public int? BranchId { get; set; }



        public string Name { get; set; } = "";
        public int GenderId { get; set; }
      
        public DateTime? Dob { get; set; }

        public DateTime? Doj { get; set; }

        public DateTime? DojtoScheme { get; set; }
        public int StatusId { get; set; }
        public bool IsRegCompleted { get; set; }
        public int CreatedByUserId { get; set; }
        public DateTime? CreatedDate { get; set; }
        public int ModifiedByUserId { get; set; }
        public DateTime? ModifiedDate { get; set; }

         public string Nominee { get; set; } = "";
        public string ProfileImageSrc { get; set; } = "";

        public string NomineeRelation { get; set; } = "";

        public string NomineeIDentity { get; set; } = "";

        public bool IsDeleted { get; set; } = false;
        public string UnionMember { get; set; } = "";

        public string TotalRefund { get; set; } = "";
    }
}


