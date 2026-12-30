using System;

namespace ApiSalonyar.Models
{
    public partial class GiftCardItem
    {
        public int GiftCardItemId { get; set; }
        public int GiftCardId { get; set; }
        public int? TreatmentId { get; set; }
        public string Title { get; set; } = null!;
        public int Quantity { get; set; } = 1;
        public decimal? UnitPrice { get; set; }
        public bool IsUsed { get; set; }
        public DateTime? UsedAt { get; set; }

        public virtual GiftCard? GiftCard { get; set; }
    }
}
