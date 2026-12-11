using System;
using System.Collections.Generic;
using ApiSalonyar.Models;

namespace ApiSalonyar.Models.Corporate
{
    public class AmountCredit
    {
        public int AmountCreditId { get; set; }
        public int MemberId { get; set; }
        public int ContractItemId { get; set; }
        public int ContractId { get; set; }
        public decimal Amount { get; set; }
        public decimal UsedAmount { get; set; }
        public decimal ReservedAmount { get; set; }

        public string Status { get; set; } = "ACTIVE";   // ACTIVE | DEPLETED | EXPIRED | VOID
        public DateTime ExpiryDate { get; set; }
        public DateTime? VoidedAt { get; set; }
        public string? VoidReason { get; set; }
        public DateTime CreatedAt { get; set; }
        public int? CreatedByUserId { get; set; }
        public byte[] RowVersion { get; set; } = null!;

        public virtual Member? Member { get; set; }
        public virtual ContractItem? ContractItem { get; set; }
        public virtual Contract? Contract { get; set; }
        public virtual User? CreatedByUser { get; set; }
        public virtual ICollection<AmountCreditTransaction> Transactions { get; set; } = new HashSet<AmountCreditTransaction>();
    }
}