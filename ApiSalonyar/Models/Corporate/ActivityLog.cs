using System;
using ApiSalonyar.Models;

namespace ApiSalonyar.Models.Corporate
{
    public class ActivityLog
    {
        public long LogId { get; set; }
        public string Action { get; set; } = null!;
        public int? ContractId { get; set; }
        public int? MemberId { get; set; }
        public long? ServiceCreditId { get; set; }
        public int? AmountCreditId { get; set; }
        public string? Reason { get; set; }
        public string? DataJson { get; set; }
        public int? UserId { get; set; }
        public DateTime CreatedAt { get; set; }

        public virtual User? User { get; set; }
    }
}