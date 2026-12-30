namespace ApiSalonyar.Models
{
    // ورودی ثبت پکیج؛ اگر IsPaid باشد، فاکتور و پرداخت در همان تراکنش ثبت می‌شوند
    public class PatientPackageCreateDto
    {
        public int BranchId { get; set; }
        public int PatientId { get; set; }
        public int PackageTemplateId { get; set; }
        public decimal PaidAmount { get; set; }
        public string? Notes { get; set; }
        public string? Title { get; set; }
        public string? GiftCode { get; set; }
        public string? GiftRecipientName { get; set; }
        public string? GiftRecipientMobile { get; set; }
        public bool IsGiftUsed { get; set; }
        public int? GiftUsedByPatientId { get; set; }
        public int? CreatedByUserId { get; set; }

        // پرداخت هم‌زمان با ثبت پکیج (اختیاری — برای سازگاری با نسخه‌های قدیمی)
        public bool IsPaid { get; set; }
        public int? PaymentMethodId { get; set; }
        public string? PaymentCode { get; set; }
    }
}
