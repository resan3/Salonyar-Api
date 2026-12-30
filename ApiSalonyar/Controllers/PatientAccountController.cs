using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using ApiSalonyar.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApiSalonyar.Controllers
{
    // طرف حساب مراجعه‌کننده: مراجعات (بر اساس رزرو) + دفتر حساب
    [Route("api/[controller]")]
    [ApiController]
    public class PatientAccountController : ControllerBase
    {
        private readonly ClinicDbContext _context;
        public PatientAccountController(ClinicDbContext context) => _context = context;

        private static readonly Regex MainResRegex = new(@"\[mainResId:(\d+)\]", RegexOptions.Compiled);

        // سه مراجعه آخر — سبک، برای نمایش در صفحه رزرو
        [HttpGet("{patientId}/recent")]
        public async Task<ActionResult> GetRecent(int patientId, [FromQuery] int take = 3)
        {
            if (take < 1) take = 3;
            if (take > 20) take = 20;
            var visits = await BuildVisits(patientId, take, null, null);
            return Ok(visits);
        }

        // طرف حساب کامل
        [HttpGet("{patientId}")]
        public async Task<ActionResult> GetAccount(int patientId, [FromQuery] DateTime? from, [FromQuery] DateTime? to)
        {
            var patient = await _context.Patients
                .Where(p => p.PatientId == patientId && !p.IsDeleted)
                .Select(p => new { p.PatientId, p.FirstName, p.LastName, p.Mobile, p.NationalCode })
                .FirstOrDefaultAsync();
            if (patient == null) return NotFound();

            var visits = await BuildVisits(patientId, int.MaxValue, from, to);
            var ledger = await BuildLedger(patientId, from, to);
            var packages = await BuildPackages(patientId);

            var totalInvoiced = ledger.Where(x => x.Type == "invoice").Sum(x => x.Credit);
            var totalPaid     = ledger.Where(x => x.Type == "payment").Sum(x => x.Debit);

            return Ok(new
            {
                patient,
                summary = new
                {
                    totalVisits   = visits.Count,
                    totalInvoiced,
                    totalPaid,
                    balance       = totalInvoiced - totalPaid,   // مانده بدهی مراجعه‌کننده
                },
                visits,
                ledger,
                packages,
            });
        }

        // ── پکیج‌های مراجعه‌کننده (همه، بدون فیلتر بازه) ───────────────
        private async Task<List<object>> BuildPackages(int patientId)
        {
            var list = await _context.PatientPackages
                .Include(pk => pk.PackageTemplate)
                .Where(pk => pk.PatientId == patientId && !pk.IsDeleted)
                .OrderByDescending(pk => pk.PurchaseDate)
                .ToListAsync();

            return list.Select(pk => (object)new
            {
                patientPackageId = pk.PatientPackageId,
                title            = !string.IsNullOrWhiteSpace(pk.Title) ? pk.Title : (pk.PackageTemplate?.Title ?? "پکیج"),
                purchaseDate     = pk.PurchaseDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                expiryDate       = pk.ExpiryDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                status           = pk.Status,
                totalSessions    = pk.TotalSessions,
                usedSessions     = pk.UsedSessions,
                creditAmount     = pk.CreditAmount,
                usedCredit       = pk.UsedCredit,
                paidAmount       = pk.PaidAmount,
                giftCode         = pk.GiftCode,
                notes            = pk.Notes,
            }).ToList();
        }

        // ── مراجعات از روی رزرو ───────────────────────────────────────
        private async Task<List<object>> BuildVisits(int patientId, int take, DateTime? from, DateTime? to)
        {
            var q = _context.RoomReservations
                .Include(r => r.Treatment)
                .Include(r => r.Staff)
                .Include(r => r.Room)
                .Include(r => r.ReservationStatus)
                .Where(r => r.PatientId == patientId && !r.IsDeleted);

            if (from.HasValue) q = q.Where(r => r.ReservationDate >= from.Value.Date);
            if (to.HasValue)   q = q.Where(r => r.ReservationDate < to.Value.Date.AddDays(1));

            var reservations = await q
                .OrderByDescending(r => r.ReservationDate)
                .ThenByDescending(r => r.StartTime)
                .Take(take)
                .ToListAsync();

            // رزروهای همراه، فاکتورِ رزرو اصلی را دارند
            var mainIdOf = new Dictionary<int, int>();
            foreach (var r in reservations)
            {
                var m = MainResRegex.Match(r.Notes ?? "");
                if (m.Success && int.TryParse(m.Groups[1].Value, out var mainId))
                    mainIdOf[r.ReservationId] = mainId;
            }

            var neededIds = reservations.Select(r => r.ReservationId)
                .Concat(mainIdOf.Values).Distinct().ToList();

            var invoices = await _context.Invoices
                .Include(i => i.InvoiceItems).ThenInclude(ii => ii.Treatment)
                .Include(i => i.Payments).ThenInclude(p => p.PaymentMethod)
                .Where(i => !i.IsDeleted && i.ReservationId != null && neededIds.Contains(i.ReservationId.Value))
                .ToListAsync();

            var invByRes = invoices
                .GroupBy(i => i.ReservationId!.Value)
                .ToDictionary(g => g.Key, g => g.OrderBy(i => i.InvoiceId).First());

            var result = new List<object>();
            foreach (var r in reservations)
            {
                bool isCompanion = mainIdOf.TryGetValue(r.ReservationId, out var mainId);
                var invKey = isCompanion ? mainId : r.ReservationId;
                invByRes.TryGetValue(invKey, out var inv);

                var items = inv?.InvoiceItems?.ToList() ?? new List<InvoiceItem>();
                var mainItems = items.Where(ii => !(ii.Description ?? "").Contains("(همراه)")).ToList();
                var compItems = items.Where(ii => (ii.Description ?? "").Contains("(همراه)")).ToList();

                List<InvoiceItem> myItems;
                if (!isCompanion)
                {
                    myItems = mainItems;
                }
                else
                {
                    // همراه: آیتم‌های «همراه» با همان درمان این رزرو
                    var title = r.Treatment?.Title;
                    myItems = compItems.Where(ii => ii.Treatment != null && ii.Treatment.Title == title).ToList();
                }

                var services = myItems.Select(ii => ii.Treatment?.Title ?? ii.Description ?? "").Where(s => s != "").Distinct().ToList();
                var payments = (inv?.Payments ?? new List<Payment>()).Where(p => !p.IsDeleted).ToList();
                // عدم حضور بدون پرداخت: بدهی صفر
                bool noShowUnpaid = r.ReservationStatusId == 5 && payments.Count == 0;
                var amount   = noShowUnpaid ? 0 : myItems.Sum(ii => ii.TotalPrice);
                var methods  = payments.Select(p => p.PaymentMethod?.Title ?? "").Where(s => s != "").Distinct().ToList();

                result.Add(new
                {
                    reservationId = r.ReservationId,
                    date          = r.ReservationDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    startTime     = r.StartTime.ToString(@"hh\:mm"),
                    endTime       = r.EndTime.ToString(@"hh\:mm"),
                    room          = r.Room?.Title,
                    staff         = r.Staff?.FullName,
                    status        = r.ReservationStatus?.Title,
                    isCompanion,
                    services,
                    amount,
                    // برای همراه، پرداخت در فاکتور رزرو اصلی ثبت می‌شود
                    paid          = isCompanion ? (decimal?)null : inv?.PaidAmount,
                    remaining     = isCompanion ? (decimal?)null : (noShowUnpaid ? 0 : inv?.RemainingAmount),
                    invoiceNumber = inv?.InvoiceNumber,
                    paymentMethods = methods,
                });
            }
            return result.ToList();
        }

        // ── دفتر حساب (همان منطق گزارش ledger) ─────────────────────────
        // فاکتور → بستانکار (مبلغ بدهی مراجعه‌کننده)، پرداخت → بدهکار (تسویه)
        private async Task<List<LedgerLine>> BuildLedger(int patientId, DateTime? from, DateTime? to)
        {
            var q = _context.Invoices
                .Include(i => i.Payments).ThenInclude(p => p.PaymentMethod)
                .Where(i => !i.IsDeleted && i.Status != "CANCELLED" && i.PatientId == patientId);

            if (from.HasValue) q = q.Where(i => i.InvoiceDate >= from.Value.Date);
            if (to.HasValue)   q = q.Where(i => i.InvoiceDate < to.Value.Date.AddDays(1));

            var invoices = await q.OrderBy(i => i.InvoiceDate).ToListAsync();

            // رزروهای «عدم حضور» که پرداختی ندارند، بدهی ایجاد نمی‌کنند
            var noShowIds = (await _context.RoomReservations
                .Where(r => r.PatientId == patientId && !r.IsDeleted && r.ReservationStatusId == 5)
                .Select(r => r.ReservationId)
                .ToListAsync()).ToHashSet();

            var lines = new List<LedgerLine>();
            foreach (var inv in invoices)
            {
                if (inv.ReservationId.HasValue && noShowIds.Contains(inv.ReservationId.Value)
                    && !(inv.Payments ?? new List<Payment>()).Any(p => !p.IsDeleted))
                    continue;

                lines.Add(new LedgerLine
                {
                    SortKey = inv.InvoiceDate,
                    Date = inv.InvoiceDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    Time = inv.InvoiceDate.ToString("HH:mm", CultureInfo.InvariantCulture),
                    Type = "invoice",
                    Document = inv.InvoiceNumber,
                    Description = $"فاکتور شماره {inv.InvoiceNumber}",
                    Debit = 0,
                    Credit = inv.FinalAmount,
                });

                foreach (var pay in (inv.Payments ?? new List<Payment>()).Where(p => !p.IsDeleted))
                {
                    var code = string.IsNullOrEmpty(pay.ConfirmationCode) ? "" : $" — کد: {pay.ConfirmationCode}";
                    lines.Add(new LedgerLine
                    {
                        SortKey = pay.PaidAt,
                        Date = pay.PaidAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        Time = pay.PaidAt.ToString("HH:mm", CultureInfo.InvariantCulture),
                        Type = "payment",
                        Document = $"REC-{pay.PaymentId}",
                        Description = $"دریافت بابت فاکتور {inv.InvoiceNumber} — {pay.PaymentMethod?.Title ?? ""}{code}",
                        Debit = pay.Amount,
                        Credit = 0,
                    });
                }
            }

            // سطر اطلاعاتی «عدم حضور» (بدون مبلغ) تا در دفتر حساب دیده شود
            var noShowQ = _context.RoomReservations
                .Where(r => r.PatientId == patientId && !r.IsDeleted && r.ReservationStatusId == 5);
            if (from.HasValue) noShowQ = noShowQ.Where(r => r.ReservationDate >= from.Value.Date);
            if (to.HasValue)   noShowQ = noShowQ.Where(r => r.ReservationDate < to.Value.Date.AddDays(1));
            foreach (var ns in await noShowQ.ToListAsync())
            {
                lines.Add(new LedgerLine
                {
                    SortKey = ns.ReservationDate.Date.Add(ns.StartTime),
                    Date = ns.ReservationDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    Time = ns.StartTime.ToString(@"hh\:mm"),
                    Type = "no_show",
                    Document = $"RES-{ns.ReservationId}",
                    Description = "عدم حضور مراجعه‌کننده — بدون بدهی",
                    Debit = 0,
                    Credit = 0,
                });
            }

            lines = lines.OrderBy(l => l.SortKey).ToList();
            decimal running = 0;
            foreach (var l in lines)
            {
                running += l.Credit - l.Debit;
                l.Balance = running;
            }
            return lines;
        }

        private class LedgerLine
        {
            public DateTime SortKey { get; set; }
            public string Date { get; set; } = "";
            public string Time { get; set; } = "";
            public string Type { get; set; } = "";
            public string Document { get; set; } = "";
            public string Description { get; set; } = "";
            public decimal Debit { get; set; }
            public decimal Credit { get; set; }
            public decimal Balance { get; set; }
        }
    }
}
