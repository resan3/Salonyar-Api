using System;
using System.Linq;
using System.Threading.Tasks;
using ApiSalonyar.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApiSalonyar.Controllers
{
    // مدت واقعی ماساژ: ثبت توسط ماسور، تأیید/اصلاح توسط مدیر
    [Route("api/[controller]")]
    [ApiController]
    public class ReservationDurationsController : ControllerBase
    {
        private readonly ClinicDbContext _context;
        public ReservationDurationsController(ClinicDbContext context) => _context = context;

        public class ReportDto
        {
            public int StaffId { get; set; }
            public int ActualMinutes { get; set; }
            public string? Note { get; set; }
        }

        public class ApproveDto
        {
            public int ApprovedMinutes { get; set; }
            public string? AdminNote { get; set; }
            public int ReviewedByUserId { get; set; }
        }

        // ماسور: ثبت یا اصلاح گزارش مدت (تا قبل از تأیید مدیر)
        [HttpPost("{reservationId}/report")]
        public async Task<IActionResult> Report(int reservationId, [FromBody] ReportDto? dto)
        {
            if (dto == null) return BadRequest("بدنه‌ی درخواست خالی است یا JSON معتبر نیست.");
            if (dto.ActualMinutes <= 0 || dto.ActualMinutes > 600)
                return BadRequest("مدت ماساژ باید بین ۱ تا ۶۰۰ دقیقه باشد.");

            var res = await _context.RoomReservations
                .FirstOrDefaultAsync(r => r.ReservationId == reservationId && !r.IsDeleted);
            if (res == null) return NotFound("رزرو پیدا نشد.");
            if (res.StaffId != dto.StaffId)
                return BadRequest("این رزرو به شما تعلق ندارد.");

            var row = await _context.ReservationActualDurations
                .FirstOrDefaultAsync(x => x.ReservationId == reservationId);

            if (row != null && row.Status == "APPROVED")
                return BadRequest("این گزارش قبلاً توسط مدیر تأیید شده و قابل تغییر توسط ماسور نیست.");

            var now = DateTime.Now;
            if (row == null)
            {
                row = new ReservationActualDuration
                {
                    ReservationId = reservationId,
                    StaffId = dto.StaffId,
                    ReportedAt = now,
                };
                _context.ReservationActualDurations.Add(row);
            }
            row.ReportedMinutes = dto.ActualMinutes;
            row.ReportedNote = dto.Note?.Trim();
            row.ReportedAt = now;
            row.Status = "PENDING";
            row.UpdatedAt = now;

            await _context.SaveChangesAsync();
            return Ok(ToDto(row, res));
        }

        // مدیر: لیست گزارش‌ها (فیلتر وضعیت و بازه تاریخ)
        [HttpGet]
        public async Task<IActionResult> List([FromQuery] string? status, [FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] int? staffId)
        {
            var q = _context.ReservationActualDurations
                .Join(_context.RoomReservations.Include(r => r.Staff).Include(r => r.Patient).Include(r => r.Treatment),
                      d => d.ReservationId, r => r.ReservationId,
                      (d, r) => new { d, r })
                .Where(x => !x.r.IsDeleted);

            if (!string.IsNullOrEmpty(status)) q = q.Where(x => x.d.Status == status);
            if (staffId.HasValue) q = q.Where(x => x.d.StaffId == staffId.Value);
            if (from.HasValue) q = q.Where(x => x.r.ReservationDate >= from.Value.Date);
            if (to.HasValue) q = q.Where(x => x.r.ReservationDate < to.Value.Date.AddDays(1));

            var list = await q.OrderByDescending(x => x.r.ReservationDate).ThenByDescending(x => x.r.StartTime).ToListAsync();
            return Ok(list.Select(x => new
            {
                x.d.Id,
                x.d.ReservationId,
                date = x.r.ReservationDate.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                startTime = x.r.StartTime.ToString(@"hh\:mm"),
                endTime = x.r.EndTime.ToString(@"hh\:mm"),
                reservedMinutes = ReservedMinutes(x.r),
                staffId = x.d.StaffId,
                staffName = x.r.Staff?.FullName,
                patientName = x.r.Patient == null ? null : $"{x.r.Patient.FirstName} {x.r.Patient.LastName}",
                treatment = x.r.Treatment?.Title,
                x.d.Status,
                x.d.ReportedMinutes,
                x.d.ReportedNote,
                x.d.ApprovedMinutes,
                x.d.AdminNote,
                x.d.ReviewedAt,
                completion = Completion(ReservedMinutes(x.r), x.d.ReportedMinutes),
            }));
        }

        // مدیر: تأیید یا اصلاح و تأیید مدت
        [HttpPut("{reservationId}/approve")]
        public async Task<IActionResult> Approve(int reservationId, [FromBody] ApproveDto? dto)
        {
            if (dto == null) return BadRequest("بدنه‌ی درخواست خالی است یا JSON معتبر نیست.");
            if (dto.ApprovedMinutes <= 0 || dto.ApprovedMinutes > 600)
                return BadRequest("مدت تأییدشده باید بین ۱ تا ۶۰۰ دقیقه باشد.");

            var row = await _context.ReservationActualDurations
                .FirstOrDefaultAsync(x => x.ReservationId == reservationId);
            if (row == null) return NotFound("برای این رزرو گزارشی ثبت نشده است.");

            var now = DateTime.Now;
            row.ApprovedMinutes = dto.ApprovedMinutes;
            row.AdminNote = dto.AdminNote?.Trim();
            row.ReviewedByUserId = dto.ReviewedByUserId;
            row.ReviewedAt = now;
            row.Status = "APPROVED";
            row.UpdatedAt = now;

            await _context.SaveChangesAsync();
            var res = await _context.RoomReservations.FirstAsync(r => r.ReservationId == reservationId);
            return Ok(ToDto(row, res));
        }

        // ── helpers ──────────────────────────────────────────────────
        // مدت رزرو (مبنا برای مقایسه)
        public static int ReservedMinutes(RoomReservation r)
        {
            if (r.EndTime <= r.StartTime) return 0;
            return (int)(r.EndTime - r.StartTime).TotalMinutes;
        }

        // کامل / کمتر / بیشتر از رزرو — با تلرانس ۰ (هر اختلافی ثبت می‌شود)
        public static string Completion(int reserved, int actual)
        {
            if (actual == reserved) return "FULL";
            return actual < reserved ? "LESS" : "MORE";
        }

        private static object ToDto(ReservationActualDuration d, RoomReservation r) => new
        {
            d.Id,
            d.ReservationId,
            d.Status,
            d.ReportedMinutes,
            d.ApprovedMinutes,
            reservedMinutes = ReservedMinutes(r),
            completion = Completion(ReservedMinutes(r), d.ReportedMinutes),
        };
    }
}
