using System;
namespace ApiSalonyar.Models
{
    // ورودی ویرایش پکیج مراجعه‌کننده
    // برای پکیج جلسه‌ای: TotalSessions لازم است، CreditAmount نادیده گرفته می‌شود
    // برای پکیج اعتباری: CreditAmount لازم است، TotalSessions نادیده گرفته می‌شود
    public class PatientPackageUpdateDto
    {
        public string? Title { get; set; }
        public string? Notes { get; set; }        // یادداشت پکیج (اختیاری)
        public DateTime ExpiryDate { get; set; }
        public int? TotalSessions { get; set; }
        public decimal? CreditAmount { get; set; }
        public decimal PaidAmount { get; set; }   // قیمت پکیج = مبلغ فاکتور
    }
}
