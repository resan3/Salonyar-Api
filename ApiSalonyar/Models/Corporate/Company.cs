using System;
using System.Collections.Generic;
using ApiSalonyar.Models;

namespace ApiSalonyar.Models.Corporate
{
    public class Company
    {
        public int CompanyId { get; set; }
        public int BranchId { get; set; }
        public string Name { get; set; } = null!;
        public string? Phone { get; set; }
        public string? Address { get; set; }
        public string? ContactPersonName { get; set; }
        public string? ContactPersonMobile { get; set; }
        public string? Notes { get; set; }
        public bool IsActive { get; set; } = true;
        public bool IsDeleted { get; set; }
        public DateTime CreatedAt { get; set; }
        public int? CreatedByUserId { get; set; }

        public virtual Branch? Branch { get; set; }
        public virtual User? CreatedByUser { get; set; }
        public virtual ICollection<Contract> Contracts { get; set; } = new HashSet<Contract>();
        public virtual ICollection<Member> Members { get; set; } = new HashSet<Member>();
    }
}