using System;
using ApiSalonyar.Models;

namespace ApiSalonyar.Models.Corporate
{
    public class ServiceCredit
    {
        public long ServiceCreditId { get; set; }
        public int MemberId { get; set; }
        public int ContractItemId { get; set; }
        public int ContractId { get; set; }
        public int TreatmentId { get; set; }
        public string Status { get; set; } = "UNUSED";   // UNUSED | USED | EXPIRED | VOID
        public DateTime ExpiryDate { get; set; }
        public DateTime? UsedAt { get; set; }
        public int? UsedByUserId { get; set; }
        public int? UsedReservationId { get; set; }
        public DateTime? VoidedAt { get; set; }
        public string? VoidReason { get; set; }
        public DateTime CreatedAt { get; set; }
        public int? CreatedByUserId { get; set; }
        public byte[] RowVersion { get; set; } = null!;

        public virtual Member? Member { get; set; }
        public virtual ContractItem? ContractItem { get; set; }
        public virtual Contract? Contract { get; set; }
        public virtual Treatment? Treatment { get; set; }
        public virtual User? UsedByUser { get; set; }
        public virtual User? CreatedByUser { get; set; }
        public virtual RoomReservation? UsedReservation { get; set; }
    }
}