using ApiSalonyar.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApiSalonyar.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class CommissionRateController : ControllerBase
    {
        private readonly ClinicDbContext _context;
        public CommissionRateController(ClinicDbContext context) => _context = context;

        // GET: api/CommissionRate
        // همه روش‌های پرداخت + تاریخچه کارمزدشان
        [HttpGet]
        public async Task<ActionResult> GetAll()
        {
            var methods = await _context.PaymentMethods
                .Where(m => !m.IsDeleted)
                .OrderBy(m => m.Title)
                .ToListAsync();

            var histories = await _context.PaymentMethodCommissionHistories
                .OrderBy(h => h.PaymentMethodId)
                .ThenBy(h => h.EffectiveFrom)
                .ToListAsync();

            var result = methods.Select(m => new
            {
                m.PaymentMethodId,
                m.Title,
                m.Code,
                CurrentRate = m.CommissionRate,
                History = histories
                    .Where(h => h.PaymentMethodId == m.PaymentMethodId)
                    .Select(h => new
                    {
                        h.HistoryId,
                        h.CommissionRate,
                        EffectiveFrom = h.EffectiveFrom.ToString("yyyy-MM-dd"),
                        EffectiveTo = h.EffectiveTo.HasValue
                            ? h.EffectiveTo.Value.ToString("yyyy-MM-dd")
                            : (string?)null,
                        h.Notes,
                        IsActive = h.EffectiveTo == null
                    })
                    .ToList()
            });

            return Ok(result);
        }

        // POST: api/CommissionRate/{methodId}
        // افزودن نرخ جدید (بستن نرخ قبلی + ایجاد نرخ جدید)
        [HttpPost("{methodId}")]
        public async Task<ActionResult> AddRate(int methodId, [FromBody] AddRateRequest req)
        {
            var method = await _context.PaymentMethods.FindAsync(methodId);
            if (method == null) return NotFound("روش پرداخت یافت نشد");

            var newFrom = req.EffectiveFrom.Date;

            // بستن هر نرخ باز قبلی که با بازه جدید تداخل دارد
            var openRates = await _context.PaymentMethodCommissionHistories
                .Where(h => h.PaymentMethodId == methodId && h.EffectiveTo == null)
                .ToListAsync();

            foreach (var r in openRates)
            {
                if (r.EffectiveFrom.Date < newFrom)
                    r.EffectiveTo = newFrom.AddDays(-1);
                else
                    _context.PaymentMethodCommissionHistories.Remove(r);
            }

            // ایجاد نرخ جدید
            var newRate = new PaymentMethodCommissionHistory
            {
                PaymentMethodId = methodId,
                CommissionRate = req.CommissionRate,
                EffectiveFrom = newFrom,
                EffectiveTo = null,
                Notes = req.Notes
            };
            _context.PaymentMethodCommissionHistories.Add(newRate);

            // بروزرسانی نرخ فعلی روی جدول PaymentMethod
            method.CommissionRate = req.CommissionRate;

            await _context.SaveChangesAsync();
            return Ok(new { message = "نرخ جدید ثبت شد", historyId = newRate.HistoryId });
        }

        // PUT: api/CommissionRate/{historyId}
        // ویرایش یک رکورد تاریخچه
        [HttpPut("{historyId}")]
        public async Task<ActionResult> UpdateRate(int historyId, [FromBody] UpdateRateRequest req)
        {
            var h = await _context.PaymentMethodCommissionHistories.FindAsync(historyId);
            if (h == null) return NotFound();

            h.CommissionRate = req.CommissionRate;
            h.EffectiveFrom = req.EffectiveFrom.Date;
            h.EffectiveTo = req.EffectiveTo?.Date;
            h.Notes = req.Notes;

            // اگه نرخ فعال بود (EffectiveTo == null) نرخ فعلی PaymentMethod رو هم بروز کن
            if (h.EffectiveTo == null)
            {
                var method = await _context.PaymentMethods.FindAsync(h.PaymentMethodId);
                if (method != null) method.CommissionRate = req.CommissionRate;
            }

            await _context.SaveChangesAsync();
            return Ok();
        }

        // DELETE: api/CommissionRate/{historyId}
        [HttpDelete("{historyId}")]
        public async Task<ActionResult> DeleteRate(int historyId)
        {
            var h = await _context.PaymentMethodCommissionHistories.FindAsync(historyId);
            if (h == null) return NotFound();
            _context.PaymentMethodCommissionHistories.Remove(h);
            await _context.SaveChangesAsync();
            return Ok();
        }
    }

    public class AddRateRequest
    {
        public decimal CommissionRate { get; set; }
        public DateTime EffectiveFrom { get; set; }
        public string? Notes { get; set; }
    }

    public class UpdateRateRequest
    {
        public decimal CommissionRate { get; set; }
        public DateTime EffectiveFrom { get; set; }
        public DateTime? EffectiveTo { get; set; }
        public string? Notes { get; set; }
    }
}
