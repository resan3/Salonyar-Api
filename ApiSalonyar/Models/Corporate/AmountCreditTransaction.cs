using System;
using ApiSalonyar.Models;

namespace ApiSalonyar.Models.Corporate
{
    public class AmountCreditTransaction
    {
        public long TransactionId { get; set; }
        public int AmountCreditId { get; set; }
        public string TxType { get; set; } = null!;   // USE | REVERT
        public decimal Amount { get; set; }
        public int? TreatmentId { get; set; }
        public int? ReservationId { get; set; }
        public long? RevertsTxId { get; set; }
        public string? Reason { get; set; }
        public DateTime CreatedAt { get; set; }
        public int? CreatedByUserId { get; set; }

        public virtual AmountCredit? AmountCredit { get; set; }
        public virtual Treatment? Treatment { get; set; }
        public virtual RoomReservation? Reservation { get; set; }
        public virtual AmountCreditTransaction? RevertsTransaction { get; set; }
        public virtual User? CreatedByUser { get; set; }
    }
}