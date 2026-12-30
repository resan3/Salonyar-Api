using System;

namespace ApiSalonyar.Models
{
    public partial class GiftCardUsage
    {
        public int GiftCardUsageId { get; set; }
        public int GiftCardId { get; set; }
        public int? GiftCardItemId { get; set; }
        public decimal? Amount { get; set; }
        public int? ReservationId { get; set; }
        public int? VisitId { get; set; }
        public int? PatientId { get; set; }
        public string? Note { get; set; }
        public DateTime CreatedAt { get; set; }

        public virtual GiftCard? GiftCard { get; set; }
    }
}
