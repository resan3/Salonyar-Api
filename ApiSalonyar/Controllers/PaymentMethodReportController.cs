using ApiSalonyar.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApiSalonyar.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class PaymentMethodReportController : ControllerBase
    {
        private readonly ClinicDbContext _context;
        public PaymentMethodReportController(ClinicDbContext context) => _context = context;

        [HttpGet]
        public async Task<ActionResult> GetReport(
            [FromQuery] DateTime? from,
            [FromQuery] DateTime? to)
        {
            var query = _context.Payments
                .Include(p => p.PaymentMethod)
                .Include(p => p.Invoice)
                    .ThenInclude(i => i.Patient)
                .Include(p => p.Invoice)
                    .ThenInclude(i => i.InvoiceItems)
                        .ThenInclude(ii => ii.Treatment)
                .Where(p => !p.IsDeleted);

            if (from.HasValue)
                query = query.Where(p => p.PaidAt >= from.Value.Date);
            if (to.HasValue)
                query = query.Where(p => p.PaidAt < to.Value.Date.AddDays(1));

            var payments = await query
                .OrderByDescending(p => p.PaidAt)
                .Select(p => new
                {
                    p.PaymentId,
                    p.Amount,
                    p.PaidAt,
                    p.Notes,
                    p.InvoiceId,
                    p.ConfirmationCode,
                    p.ReferenceNumber,
                    PaymentMethod = p.PaymentMethod == null ? null : new
                    {
                        p.PaymentMethod.PaymentMethodId,
                        p.PaymentMethod.Title,
                        FeePercent = p.PaymentMethod.CommissionRate
                    },
                    Patient = p.Invoice == null || p.Invoice.Patient == null ? null : new
                    {
                        p.Invoice.Patient.PatientId,
                        p.Invoice.Patient.FirstName,
                        p.Invoice.Patient.LastName,
                        p.Invoice.Patient.Mobile
                    },
                    Services = p.Invoice == null ? new List<string>() :
                        p.Invoice.InvoiceItems
                            .Where(ii => ii.Treatment != null)
                            .Select(ii => ii.Treatment!.Title)
                            .Distinct()
                            .ToList()
                })
                .ToListAsync();

            var methodIds = payments
                .Select(p => p.PaymentMethod?.PaymentMethodId ?? 0)
                .Where(id => id > 0).Distinct().ToList();

            var histories = await _context.PaymentMethodCommissionHistories
                .Where(h => methodIds.Contains(h.PaymentMethodId))
                .OrderBy(h => h.PaymentMethodId).ThenBy(h => h.EffectiveFrom)
                .ToListAsync();

            decimal GetRate(int methodId, DateTime? paidAt)
            {
                var date = (paidAt ?? DateTime.Today).Date;
                var h = histories.FirstOrDefault(x =>
                    x.PaymentMethodId == methodId &&
                    x.EffectiveFrom.Date <= date &&
                    (x.EffectiveTo == null || x.EffectiveTo.Value.Date >= date));
                return h?.CommissionRate ?? 0m;
            }

            var grouped = payments
                .GroupBy(p => new
                {
                    MethodId = p.PaymentMethod?.PaymentMethodId ?? 0,
                    Title = p.PaymentMethod?.Title ?? "نامشخص",
                    FeePercent = p.PaymentMethod == null ? 0m : p.PaymentMethod.FeePercent
                })
                .Select(g =>
                {
                    var txs = g.OrderByDescending(x => x.PaidAt).Select(x =>
                    {
                        var rate = GetRate(g.Key.MethodId, x.PaidAt);
                        return new
                        {
                            x.PaymentId,
                            x.Amount,
                            x.PaidAt,
                            x.Notes,
                            x.InvoiceId,
                            x.ConfirmationCode,
                            x.ReferenceNumber,
                            x.Patient,
                            x.Services,
                            FeePercent = rate,
                            FeeAmount = x.Amount * rate / 100m,
                            NetAmount = x.Amount * (1 - rate / 100m),
                        };
                    }).ToList();

                    var rateHistory = histories
                        .Where(h => h.PaymentMethodId == g.Key.MethodId)
                        .OrderBy(h => h.EffectiveFrom)
                        .Select(h => new
                        {
                            h.CommissionRate,
                            EffectiveFrom = h.EffectiveFrom.ToString("yyyy-MM-dd"),
                            EffectiveTo = h.EffectiveTo.HasValue
                                ? h.EffectiveTo.Value.ToString("yyyy-MM-dd")
                                : (string?)null,
                            h.Notes
                        }).ToList();

                    return new
                    {
                        PaymentMethodId = g.Key.MethodId,
                        Title = g.Key.Title,
                        FeePercent = g.Key.FeePercent,
                        TotalAmount = g.Sum(x => x.Amount),
                        CompanyShare = txs.Sum(x => x.FeeAmount),
                        NetAmount = txs.Sum(x => x.NetAmount),
                        TransactionCount = g.Count(),
                        RateHistory = rateHistory,
                        Transactions = txs
                    };
                })
                .OrderByDescending(g => g.TotalAmount)
                .ToList();

            return Ok(new
            {
                from,
                to,
                summary = new
                {
                    TotalReceived = payments.Sum(p => p.Amount),
                    TotalCompanyShare = grouped.Sum(g => g.CompanyShare),
                    TotalNet = grouped.Sum(g => g.NetAmount),
                    TransactionCount = payments.Count
                },
                byMethod = grouped
            });
        }
    }
}
