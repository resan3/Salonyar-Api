using System;

namespace ApiSalonyar.Models
{
    // مدت واقعی ماساژ — یک ردیف برای هر رزرو
    // ماسور گزارش می‌دهد (PENDING)، مدیر تأیید یا اصلاح می‌کند (APPROVED)
    public partial class ReservationActualDuration
    {
        public int Id { get; set; }
        public int ReservationId { get; set; }
        public int StaffId { get; set; }

        // گزارش ماسور
        public int ReportedMinutes { get; set; }
        public string? ReportedNote { get; set; }
        public DateTime ReportedAt { get; set; }

        // وضعیت: PENDING | APPROVED
        public string Status { get; set; } = "PENDING";

        // تأیید/اصلاح مدیر
        public int? ApprovedMinutes { get; set; }
        public string? AdminNote { get; set; }
        public int? ReviewedByUserId { get; set; }
        public DateTime? ReviewedAt { get; set; }

        public DateTime UpdatedAt { get; set; }
    }
}
