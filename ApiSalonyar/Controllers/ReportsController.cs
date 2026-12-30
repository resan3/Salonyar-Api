using ApiSalonyar.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApiSalonyar.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ReportsController : ControllerBase
    {
        private readonly ClinicDbContext _context;
        public ReportsController(ClinicDbContext context) => _context = context;

        // ══════════════════════════════════════════════════════════════
        // GET /api/reports/staff?from=&to=&staffId=
        // گزارش عملکرد همکارها
        // ══════════════════════════════════════════════════════════════
        [HttpGet("staff")]
        public async Task<ActionResult> GetStaffReport(
            [FromQuery] DateTime? from,
            [FromQuery] DateTime? to,
            [FromQuery] int? staffId)
        {
            var query = _context.RoomReservations
                .Include(x => x.Staff)
                .Where(x => !x.IsDeleted && x.StaffId > 0);

            if (from.HasValue)
                query = query.Where(x => x.ReservationDate >= from.Value.Date);
            if (to.HasValue)
                query = query.Where(x => x.ReservationDate < to.Value.Date.AddDays(1));
            if (staffId.HasValue)
                query = query.Where(x => x.StaffId == staffId.Value);

            var reservations = await query.ToListAsync();

            var resIds = reservations.Select(x => x.ReservationId).ToList();
            // مدت تأییدشده توسط مدیر (اولویت اول در محاسبه کارکرد)
            var approvedMap = await _context.ReservationActualDurations
                .Where(x => x.Status == "APPROVED" && resIds.Contains(x.ReservationId))
                .ToDictionaryAsync(x => x.ReservationId, x => x.ApprovedMinutes ?? 0);
            var invoicePaidMap = await _context.Invoices
                .Where(x => !x.IsDeleted
                         && x.ReservationId.HasValue
                         && resIds.Contains(x.ReservationId!.Value))
                .ToDictionaryAsync(
                    x => x.ReservationId!.Value,
                    x => x.PaidAmount);

            var grouped = reservations
                .GroupBy(x => x.StaffId)
                .Select(g =>
                {
                    var sessions  = g.ToList();
                    var staffInfo = g.First().Staff;
                    return new
                    {
                        staffId        = g.Key,
                        staffName      = staffInfo != null ? staffInfo.FullName : "نامشخص",
                        sessionCount   = sessions.Count(),
                        // کارکرد واقعی: فقط مدت تأییدشده مدیر حساب می‌شود (جلسه‌های تأیید‌نشده صفر)
                        totalMinutes   = sessions.Sum(r => approvedMap.TryGetValue(r.ReservationId, out var am)
                                                            ? am
                                                            : 0),
                        // مدت رزرو شده (مرجع، برای مقایسه با کارکرد تأییدشده)
                        reservedMinutes = sessions.Sum(r => CalcMinutes(r.StartTime, r.EndTime)),
                        approvedCount  = sessions.Count(r => approvedMap.ContainsKey(r.ReservationId)),
                        unverifiedCount = sessions.Count(r => !approvedMap.ContainsKey(r.ReservationId)),
                        totalAmount    = sessions
                                            .Where(r => invoicePaidMap.ContainsKey(r.ReservationId))
                                            .Sum(r => invoicePaidMap[r.ReservationId]),
                        attendanceDays = sessions
                                            .Select(r => r.ReservationDate.Date)
                                            .Distinct()
                                            .Count()
                    };
                })
                .OrderBy(x => x.staffName)
                .ToList();

            return Ok(grouped);
        }

        // ══════════════════════════════════════════════════════════════
        // GET /api/reports/ledger?from=&to=&patientId=
        // دفتر حساب — بدهکار / بستانکار / باقیمانده
        // منطق: فاکتور صادر شد → بستانکار (مشتری بدهکار ما میشه)
        //        پرداخت رسید     → بدهکار  (تسویه میشه)
        // ══════════════════════════════════════════════════════════════
        [HttpGet("ledger")]
        public async Task<ActionResult> GetLedger(
            [FromQuery] DateTime? from,
            [FromQuery] DateTime? to,
            [FromQuery] int? patientId)
        {
            // ── فاکتورها (مراجعه‌کننده یا شرکت) ─────────────────────────────
            var invQuery = _context.Invoices
                .Include(x => x.Patient)
                .Include(x => x.Contract).ThenInclude(c => c.Company)
                .Include(x => x.InvoiceItems).ThenInclude(ii => ii.Treatment)
                .Include(x => x.Reservation).ThenInclude(r => r.Staff)
                .Where(x => !x.IsDeleted && x.Status != "CANCELLED");

            if (from.HasValue) invQuery = invQuery.Where(x => x.InvoiceDate >= from.Value.Date);
            if (to.HasValue) invQuery = invQuery.Where(x => x.InvoiceDate < to.Value.Date.AddDays(1));
            if (patientId.HasValue) invQuery = invQuery.Where(x => x.PatientId == patientId.Value);

            var invoices = await invQuery.OrderBy(x => x.InvoiceDate).ToListAsync();

            // ── پرداخت‌ها ────────────────────────────────────────────
            var invoiceIds = invoices.Select(x => x.InvoiceId).ToList();
            var payments = await _context.Payments
                .Include(x => x.Invoice).ThenInclude(x => x.Patient)
                .Include(x => x.Invoice).ThenInclude(x => x.Contract).ThenInclude(c => c.Company)
                .Include(x => x.PaymentMethod)
                .Where(x => !x.IsDeleted && invoiceIds.Contains(x.InvoiceId))
                .OrderBy(x => x.PaidAt)
                .ToListAsync();

            var rows = new List<LedgerRow>();

            // ── ردیف فاکتور (بدهکار مشتری = بستانکار ما) ─────────────
            foreach (var inv in invoices)
            {
                var pName = inv.ContractId != null
                    ? (inv.Contract?.Company?.Name ?? "شرکت")
                    : (inv.Patient != null ? $"{inv.Patient.FirstName} {inv.Patient.LastName}" : "نامشخص");

                var kind = inv.ContractId != null ? "سازمانی" : "فروش";

                var services = inv.InvoiceItems?
                    .Where(ii => ii.Treatment != null && !ii.Description.Contains("(همراه)"))
                    .Select(ii => ii.Treatment!.Title)
                    .Distinct()
                    .ToList() ?? new List<string>();

                rows.Add(new LedgerRow
                {
                    SortKey = inv.InvoiceDate,
                    EntryDate = inv.InvoiceDate.ToString("yyyy-MM-dd"),
                    EntryTime = inv.InvoiceDate.ToString("HH:mm"),
                    DocumentNumber = inv.InvoiceNumber,
                    Description = $"فاکتور {kind} شماره {inv.InvoiceNumber} — {pName}",
                    Debit = 0,
                    Credit = inv.FinalAmount,
                    PatientId = inv.PatientId,
                    PatientName = pName,
                    Type = "invoice",
                    RefId = inv.InvoiceId,
                    Services = services,
                    StaffName = inv.Reservation?.Staff?.FullName ?? "",
                });
            }

            // ── ردیف پرداخت (بدهکار = تسویه) ─────────────────────────
            foreach (var pay in payments)
            {
                var pName = pay.Invoice?.ContractId != null
                    ? (pay.Invoice.Contract?.Company?.Name ?? "شرکت")
                    : (pay.Invoice?.Patient != null
                        ? $"{pay.Invoice.Patient.FirstName} {pay.Invoice.Patient.LastName}"
                        : "نامشخص");

                var pmTitle = pay.PaymentMethod?.Title ?? "";
                var codeStr = !string.IsNullOrEmpty(pay.ConfirmationCode)
                    ? $" — کد: {pay.ConfirmationCode}" : "";

                rows.Add(new LedgerRow
                {
                    SortKey = pay.PaidAt,
                    EntryDate = pay.PaidAt.ToString("yyyy-MM-dd"),
                    EntryTime = pay.PaidAt.ToString("HH:mm"),
                    DocumentNumber = $"REC-{pay.PaymentId}",
                    Description = $"دریافت بابت فاکتور {pay.Invoice?.InvoiceNumber} — {pmTitle}{codeStr}",
                    Debit = pay.Amount,
                    Credit = 0,
                    PatientId = pay.Invoice?.PatientId,
                    PatientName = pName,
                    Type = "payment",
                    RefId = pay.PaymentId,
                });
            }

            // ── مرتب‌سازی و باقیمانده ────────────────────────────────
            var sorted = rows.OrderBy(r => r.SortKey).ToList();
            decimal bal = 0;
            int idx = 1;

            foreach (var row in sorted)
            {
                bal += row.Credit - row.Debit;
                row.Balance = bal;
                row.Status = bal > 0 ? "بستانکار" : "تسویه";
                row.RowIndex = idx++;
            }

            var summary = new
            {
                totalCredit = sorted.Sum(r => r.Credit),
                totalDebit = sorted.Sum(r => r.Debit),
                finalBalance = bal,
                rowCount = sorted.Count,
            };

            return Ok(new { summary, rows = sorted });
        }

        // ══════════════════════════════════════════════════════════════
        // GET /api/reports/staff-card?from=&to=&staffId=
        // کارت خلاصه هر همکار: روز کاری، مرخصی، ماساژ به تفکیک خدمت،
        // درآمد، حقوق پرداختی (هزینه‌های «حقوق - نام»)، انعام
        // ══════════════════════════════════════════════════════════════
        [HttpGet("staff-card")]
        public async Task<ActionResult> GetStaffCard(
            [FromQuery] DateTime? from,
            [FromQuery] DateTime? to,
            [FromQuery] int? staffId)
        {
            var fromDate = from?.Date;
            var toDateExcl = to.HasValue ? to.Value.Date.AddDays(1) : (DateTime?)null;

            var staffQuery = _context.staff.AsQueryable();
            if (staffId.HasValue)
                staffQuery = staffQuery.Where(s => s.StaffId == staffId.Value);
            var staffList = await staffQuery
                .Select(s => new { s.StaffId, s.FullName })
                .ToListAsync();

            // ── ماساژها (لغو شده‌ها حذف) ─────────────────────────────
            var resQuery = _context.RoomReservations
                .Include(x => x.Treatment)
                .Where(x => !x.IsDeleted && x.StaffId > 0 && x.ReservationStatusId != 4);
            if (fromDate.HasValue) resQuery = resQuery.Where(x => x.ReservationDate >= fromDate.Value);
            if (toDateExcl.HasValue) resQuery = resQuery.Where(x => x.ReservationDate < toDateExcl.Value);
            if (staffId.HasValue) resQuery = resQuery.Where(x => x.StaffId == staffId.Value);
            var reservations = await resQuery.ToListAsync();

            var resIds = reservations.Select(x => x.ReservationId).ToList();
            var approvedMap = await _context.ReservationActualDurations
                .Where(x => x.Status == "APPROVED" && resIds.Contains(x.ReservationId))
                .ToDictionaryAsync(x => x.ReservationId, x => x.ApprovedMinutes ?? 0);

            // ── فاکتورها: درآمد (مبلغ پرداختی) و انعام ─────────────
            var invQuery = _context.Invoices
                .Where(x => !x.IsDeleted && x.Status != "CANCELLED");
            if (fromDate.HasValue) invQuery = invQuery.Where(x => x.InvoiceDate >= fromDate.Value);
            if (toDateExcl.HasValue) invQuery = invQuery.Where(x => x.InvoiceDate < toDateExcl.Value);
            var invoices = await invQuery
                .Select(x => new { x.InvoiceId, x.ReservationId, x.PaidAmount, x.TipAmount, x.TipStaffId })
                .ToListAsync();

            var resStaffMap = reservations.ToDictionary(r => r.ReservationId, r => r.StaffId);
            var invoicePaidMap = invoices
                .Where(i => i.ReservationId.HasValue && resStaffMap.ContainsKey(i.ReservationId!.Value))
                .GroupBy(i => i.ReservationId!.Value)
                .ToDictionary(g => g.Key, g => g.Sum(i => i.PaidAmount));

            // ── مرخصی: روزهای کاری=false در بازه ─────────────────────
            var schedQuery = _context.StaffSchedules
                .Where(x => !x.IsDeleted && !x.IsWorkDay);
            if (fromDate.HasValue) schedQuery = schedQuery.Where(x => x.ScheduleDate >= fromDate.Value);
            if (toDateExcl.HasValue) schedQuery = schedQuery.Where(x => x.ScheduleDate < toDateExcl.Value);
            if (staffId.HasValue) schedQuery = schedQuery.Where(x => x.StaffId == staffId.Value);
            var offDays = await schedQuery
                .Select(x => new { x.StaffId, x.ScheduleDate })
                .ToListAsync();

            // ── حقوق: هزینه‌های دسته «حقوق/دستمزد» با عنوان «حقوق - نام» ──
            var expQuery = _context.Expenses
                .Include(x => x.Category)
                .Where(x => !x.IsDeleted);
            if (fromDate.HasValue) expQuery = expQuery.Where(x => x.ExpenseDate >= fromDate.Value);
            if (toDateExcl.HasValue) expQuery = expQuery.Where(x => x.ExpenseDate < toDateExcl.Value);
            var payrollExps = (await expQuery.ToListAsync())
                .Where(e => (e.Category != null && (e.Category.Title.Contains("حقوق") || e.Category.Title.Contains("دستمزد")))
                         || e.CategoryId == 2)
                .ToList();

            var result = staffList.Select(s =>
            {
                var mine = reservations.Where(r => r.StaffId == s.StaffId).ToList();
                var myIds = mine.Select(r => r.ReservationId).ToHashSet();

                var totalMinutes = mine.Sum(r => approvedMap.TryGetValue(r.ReservationId, out var am) ? am : 0);

                var massages = mine
                    .GroupBy(r => r.Treatment != null ? r.Treatment.Title : "بدون خدمت")
                    .Select(g => new { treatment = g.Key, count = g.Count() })
                    .OrderByDescending(x => x.count)
                    .ToList();

                var income = mine
                    .Where(r => invoicePaidMap.ContainsKey(r.ReservationId))
                    .Sum(r => invoicePaidMap[r.ReservationId]);

                var tips = invoices
                    .Where(i => i.TipStaffId == s.StaffId)
                    .Sum(i => i.TipAmount);

                var salary = payrollExps
                    .Where(e =>
                    {
                        var t = e.Title ?? "";
                        var name = System.Text.RegularExpressions.Regex
                            .Replace(t, @"^(حقوق|دستمزد)\s*[-–—]?\s*", "").Trim();
                        return name == s.FullName.Trim();
                    })
                    .Sum(e => e.Amount);

                return new
                {
                    staffId = s.StaffId,
                    staffName = s.FullName,
                    workDays = mine.Select(r => r.ReservationDate.Date).Distinct().Count(),
                    leaveDays = offDays.Count(o => o.StaffId == s.StaffId),
                    massageCount = mine.Count,
                    massages,
                    totalMinutes,
                    approvedCount = mine.Count(r => approvedMap.ContainsKey(r.ReservationId)),
                    unverifiedCount = mine.Count(r => !approvedMap.ContainsKey(r.ReservationId)),
                    income,
                    salary,
                    tips,
                };
            })
            .OrderBy(x => x.staffName)
            .ToList();

            return Ok(result);
        }

        // ── helpers ──────────────────────────────────────────────────
        private static int CalcMinutes(TimeSpan start, TimeSpan end)
        {
            if (end <= start) return 0;
            return (int)(end - start).TotalMinutes;
        }

        private class LedgerRow
        {
            public DateTime SortKey { get; set; }
            public int RowIndex { get; set; }
            public string EntryDate { get; set; } = "";
            public string EntryTime { get; set; } = "";
            public string DocumentNumber { get; set; } = "";
            public string Description { get; set; } = "";
            public decimal Debit { get; set; }
            public decimal Credit { get; set; }
            public decimal Balance { get; set; }
            public string Status { get; set; } = "";
            public int? PatientId { get; set; }   // null برای فاکتور سازمانی
            public string PatientName { get; set; } = "";
            public string Type { get; set; } = "";
            public int RefId { get; set; }
            public List<string> Services { get; set; } = new();
            public string StaffName { get; set; } = "";
        }
    }
}
