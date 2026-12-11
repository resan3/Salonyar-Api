using System;
using System.Collections.Generic;
using ApiSalonyar.Models;

namespace ApiSalonyar.Models.Corporate
{
    public class Member
    {
        public int MemberId { get; set; }
        public int CompanyId { get; set; }
        public string FirstName { get; set; } = null!;
        public string LastName { get; set; } = null!;
        public string Mobile { get; set; } = null!;
        public string AccessCode { get; set; } = null!;
        public int? PatientId { get; set; }
        public bool IsActive { get; set; } = true;
        public string? Notes { get; set; }
        public bool IsDeleted { get; set; }
        public DateTime CreatedAt { get; set; }
        public int? CreatedByUserId { get; set; }
        public byte[] RowVersion { get; set; } = null!;

        public virtual Company? Company { get; set; }
        public virtual Patient? Patient { get; set; }
        public virtual User? CreatedByUser { get; set; }
        public virtual ICollection<ServiceCredit> ServiceCredits { get; set; } = new HashSet<ServiceCredit>();
        public virtual ICollection<AmountCredit> AmountCredits { get; set; } = new HashSet<AmountCredit>();
    }
}