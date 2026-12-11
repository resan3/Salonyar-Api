using System;
using ApiSalonyar.Models;

namespace ApiSalonyar.Models.Corporate
{
    /// <summary>
    /// اتصال یک رزرو به اعتبار سازمانی.
    /// PENDING = رزرو شده، CONSUMED = مصرف شده، CANCELLED = آزاد شده
    /// </summary>
    public class ReservationCredit
    {
        public int ReservationCreditId { get; set; }
        public int ReservationId { get; set; }
        public int MemberId { get; set; }
        public int ContractId { get; set; }

        public string CreditKind { get; set; } = null!;   // SERVICE | AMOUNT
        public long? ServiceCreditId { get; set; }
        public int? AmountCreditId { get; set; }
        public decimal? Amount { get; set; }              // فقط برای AMOUNT
        public int? TreatmentId { get; set; }

        public string Status { get; set; } = "PENDING";   // PENDING | CONSUMED | CANCELLED
        public DateTime? ConsumedAt { get; set; }
        public DateTime? CancelledAt { get; set; }
        public DateTime CreatedAt { get; set; }
        public int? CreatedByUserId { get; set; }
        public byte[] RowVersion { get; set; } = null!;

        public virtual RoomReservation? Reservation { get; set; }
        public virtual Member? Member { get; set; }
        public virtual Contract? Contract { get; set; }
        public virtual ServiceCredit? ServiceCredit { get; set; }
        public virtual AmountCredit? AmountCredit { get; set; }
        public virtual Treatment? Treatment { get; set; }
        public virtual User? CreatedByUser { get; set; }
    }
}