using System;
using System.Collections.Generic;

namespace ApiSalonyar.Models
{
    public partial class GiftCard
    {
        public int GiftCardId { get; set; }
        public int BranchId { get; set; } = 1;
        public string Code { get; set; } = null!;
        public int? SenderPatientId { get; set; }
        public string SenderName { get; set; } = null!;
        public string? SenderMobile { get; set; }
        public int? RecipientPatientId { get; set; }
        public string RecipientName { get; set; } = null!;
        public string? RecipientMobile { get; set; }
        public string CardType { get; set; } = "SERVICE";     // SERVICE | CREDIT
        public string? Title { get; set; }                    // عنوان کارت هدیه (مثلاً: روز مرد مبارک)
        public string? Subtitle { get; set; }                 // زیرعنوان (مثلاً: علی جان روزت مبارک)
        public string? Message { get; set; }
        public string? MusicUrl { get; set; }                 // آدرس موسیقی کارت (خالی = پیش‌فرض، none = بدون موسیقی)
        public string? CustomTexts { get; set; }              // JSON متن‌های قابل ویرایش داخل کارت
        public decimal? Amount { get; set; }
        public decimal? RemainingAmount { get; set; }
        public string UsageMode { get; set; } = "SINGLE";     // SINGLE | MULTI
        public DateTime? ExpiresAt { get; set; }
        public DateTime? SentAt { get; set; }
        public DateTime? ViewedAt { get; set; }
        public int ViewCount { get; set; }
        public DateTime? UsedAt { get; set; }
        public int UsedCount { get; set; }
        public int? CreatedByUserId { get; set; }
        public string? Notes { get; set; }
        public DateTime CreatedAt { get; set; }
        public bool IsDeleted { get; set; }

        public virtual Patient? SenderPatient { get; set; }
        public virtual Patient? RecipientPatient { get; set; }
        public virtual ICollection<GiftCardItem> Items { get; set; } = new List<GiftCardItem>();
        public virtual ICollection<GiftCardUsage> Usages { get; set; } = new List<GiftCardUsage>();
    }
}
