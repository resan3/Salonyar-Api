using System;
using System.Collections.Generic;
using ApiSalonyar.Models;

namespace ApiSalonyar.Models.Corporate
{
    public class Contract
    {
        public int ContractId { get; set; }
        public int CompanyId { get; set; }
        public int BranchId { get; set; }
        public string ContractNumber { get; set; } = null!;
        public string? Title { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal DiscountPercent { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal FinalAmount { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal RemainingAmount { get; set; }
        public string Status { get; set; } = "ACTIVE";
        public string? Notes { get; set; }
        public DateTime CreatedAt { get; set; }
        public int? CreatedByUserId { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public bool IsDeleted { get; set; }
        public byte[] RowVersion { get; set; } = null!;

        public virtual Company? Company { get; set; }
        public virtual Branch? Branch { get; set; }
        public virtual User? CreatedByUser { get; set; }
        public virtual ICollection<ContractItem> Items { get; set; } = new HashSet<ContractItem>();
        public virtual ICollection<ContractPayment> Payments { get; set; } = new HashSet<ContractPayment>();
    }
}