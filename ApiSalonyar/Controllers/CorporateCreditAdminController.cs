using System.Text.Json;
using ApiSalonyar.Models;
using ApiSalonyar.Models.Corporate;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApiSalonyar.Controllers
{
    [Route("api/corporate")]
    [ApiController]
    public class CorporateCreditAdminController : ControllerBase
    {
        private readonly ClinicDbContext _context;
        public CorporateCreditAdminController(ClinicDbContext context) => _context = context;

        public class VoidRequest
        {
            public string Reason { get; set; } = null!;
            public int? UserId { get; set; }
        }

        public class ExtendRequest
        {
            public DateTime NewExpiryDate { get; set; }
            public string Reason { get; set; } = null!;
            public int? UserId { get; set; }
        }

        // ══════════════════════════════════════════════════════════
        // ابطال اعتبار خدمت (فقط UNUSED)
        // ══════════════════════════════════════════════════════════

        // POST: api/corporate/credits/service/5/void
        [HttpPost("credits/service/{id}/void")]
        public async Task<ActionResult> VoidService(long id, [FromBody] VoidRequest req)
        {
            if (string.IsNullOrWhiteSpace(req.Reason))
                return BadRequest("دلیل ابطال الزامی است.");

            await using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                var credit = await _context.CorporateServiceCredits
                    .FirstOrDefaultAsync(x => x.ServiceCreditId == id);
                if (credit == null) return NotFound("اعتبار یافت نشد.");

                var now = DateTime.Now;
                var reason = req.Reason.Trim();

                var affected = await _context.Database.ExecuteSqlInterpolatedAsync($@"
                    UPDATE Corporate.ServiceCredit
                    SET Status = {CorpStatus.ServiceVoid},
                        VoidedAt = {now},
                        VoidReason = {reason}
                    WHERE ServiceCreditId = {id}
                      AND Status = {CorpStatus.ServiceUnused}");

                if (affected == 0)
                {
                    await tx.RollbackAsync();
                    return BadRequest("فقط اعتبار استفاده‌نشده قابل ابطال است.");
                }

                // بازگرداندن ظرفیت به آیتم قرارداد
                var capacity = await _context.Database.ExecuteSqlInterpolatedAsync($@"
                    UPDATE Corporate.ContractItem
                    SET AllocatedQuantity = AllocatedQuantity - 1
                    WHERE ContractItemId = {credit.ContractItemId}
                      AND AllocatedQuantity > 0");

                if (capacity == 0)
                {
                    await tx.RollbackAsync();
                    return StatusCode(500, "ظرفیت آیتم قرارداد با داده‌های اعتبار همخوانی ندارد.");
                }

                _context.CorporateActivityLogs.Add(new ActivityLog
                {
                    Action = CorpAction.CreditVoided,
                    ContractId = credit.ContractId,
                    MemberId = credit.MemberId,
                    ServiceCreditId = id,
                    Reason = reason,
                    DataJson = JsonSerializer.Serialize(new { Type = "SERVICE", credit.ContractItemId }),
                    UserId = req.UserId,
                    CreatedAt = now
                });

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                return Ok(new { serviceCreditId = id, status = CorpStatus.ServiceVoid });
            }
            catch (DbUpdateConcurrencyException)
            {
                await tx.RollbackAsync();
                return Conflict("ابطال هم‌زمان انجام شد. لطفاً دوباره تلاش کنید.");
            }
        }

        // ══════════════════════════════════════════════════════════
        // ابطال اعتبار مبلغی (باقیمانده برمی‌گردد، مصرف‌شده دست نمی‌خورد)
        // ══════════════════════════════════════════════════════════

        // POST: api/corporate/credits/amount/5/void
        [HttpPost("credits/amount/{id}/void")]
        public async Task<ActionResult> VoidAmount(int id, [FromBody] VoidRequest req)
        {
            if (string.IsNullOrWhiteSpace(req.Reason))
                return BadRequest("دلیل ابطال الزامی است.");

            await using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                var credit = await _context.CorporateAmountCredits
                    .FirstOrDefaultAsync(x => x.AmountCreditId == id);
                if (credit == null) return NotFound("اعتبار یافت نشد.");

                var remaining = credit.Amount - credit.UsedAmount;
                var now = DateTime.Now;
                var reason = req.Reason.Trim();

                var affected = await _context.Database.ExecuteSqlInterpolatedAsync($@"
                    UPDATE Corporate.AmountCredit
                    SET Status = {CorpStatus.AmountVoid},
                        VoidedAt = {now},
                        VoidReason = {reason}
                    WHERE AmountCreditId = {id}
                      AND Status = {CorpStatus.AmountActive}");

                if (affected == 0)
                {
                    await tx.RollbackAsync();
                    return BadRequest("فقط اعتبار فعال قابل ابطال است.");
                }

                // فقط باقیمانده به ظرفیت برمی‌گردد
                var capacity = await _context.Database.ExecuteSqlInterpolatedAsync($@"
                    UPDATE Corporate.ContractItem
                    SET AllocatedAmount = AllocatedAmount - {remaining}
                    WHERE ContractItemId = {credit.ContractItemId}
                      AND AllocatedAmount >= {remaining}");

                if (capacity == 0)
                {
                    await tx.RollbackAsync();
                    return StatusCode(500, "ظرفیت آیتم قرارداد با داده‌های اعتبار همخوانی ندارد.");
                }

                _context.CorporateActivityLogs.Add(new ActivityLog
                {
                    Action = CorpAction.CreditVoided,
                    ContractId = credit.ContractId,
                    MemberId = credit.MemberId,
                    AmountCreditId = id,
                    Reason = reason,
                    DataJson = JsonSerializer.Serialize(new
                    {
                        Type = "AMOUNT",
                        ReleasedAmount = remaining,
                        credit.UsedAmount,
                        credit.ContractItemId
                    }),
                    UserId = req.UserId,
                    CreatedAt = now
                });

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                return Ok(new { amountCreditId = id, status = CorpStatus.AmountVoid, releasedAmount = remaining });
            }
            catch (DbUpdateConcurrencyException)
            {
                await tx.RollbackAsync();
                return Conflict("ابطال هم‌زمان انجام شد. لطفاً دوباره تلاش کنید.");
            }
        }

        // ══════════════════════════════════════════════════════════
        // تمدید اعتبار خدمت (UNUSED یا EXPIRED)
        // ══════════════════════════════════════════════════════════

        // POST: api/corporate/credits/service/5/extend
        [HttpPost("credits/service/{id}/extend")]
        public async Task<ActionResult> ExtendService(long id, [FromBody] ExtendRequest req)
        {
            if (string.IsNullOrWhiteSpace(req.Reason))
                return BadRequest("دلیل تمدید الزامی است.");

            await using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                var credit = await _context.CorporateServiceCredits
                    .FirstOrDefaultAsync(x => x.ServiceCreditId == id);
                if (credit == null) return NotFound("اعتبار یافت نشد.");
                if (credit.Status != CorpStatus.ServiceUnused && credit.Status != CorpStatus.ServiceExpired)
                    return BadRequest("فقط اعتبار استفاده‌نشده یا منقضی قابل تمدید است.");

                var newDate = req.NewExpiryDate.Date;
                if (newDate <= credit.ExpiryDate.Date)
                    return BadRequest("تاریخ جدید باید بعد از تاریخ فعلی باشد.");

                var oldDate = credit.ExpiryDate;
                var now = DateTime.Now;
                var reason = req.Reason.Trim();

                var affected = await _context.Database.ExecuteSqlInterpolatedAsync($@"
                    UPDATE Corporate.ServiceCredit
                    SET ExpiryDate = {newDate},
                        Status = CASE WHEN Status = {CorpStatus.ServiceExpired}
                                      THEN {CorpStatus.ServiceUnused}
                                      ELSE Status END
                    WHERE ServiceCreditId = {id}
                      AND Status IN ({CorpStatus.ServiceUnused}, {CorpStatus.ServiceExpired})");

                if (affected == 0)
                {
                    await tx.RollbackAsync();
                    return Conflict("وضعیت اعتبار تغییر کرده است. دوباره تلاش کنید.");
                }

                _context.CorporateActivityLogs.Add(new ActivityLog
                {
                    Action = CorpAction.CreditExtended,
                    ContractId = credit.ContractId,
                    MemberId = credit.MemberId,
                    ServiceCreditId = id,
                    Reason = reason,
                    DataJson = JsonSerializer.Serialize(new
                    {
                        Type = "SERVICE",
                        OldExpiry = oldDate.ToString("yyyy-MM-dd"),
                        NewExpiry = newDate.ToString("yyyy-MM-dd")
                    }),
                    UserId = req.UserId,
                    CreatedAt = now
                });

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                return Ok(new { serviceCreditId = id, expiryDate = newDate, status = CorpStatus.ServiceUnused });
            }
            catch (DbUpdateConcurrencyException)
            {
                await tx.RollbackAsync();
                return Conflict("تمدید هم‌زمان انجام شد. لطفاً دوباره تلاش کنید.");
            }
        }

        // ══════════════════════════════════════════════════════════
        // تمدید اعتبار مبلغی (ACTIVE یا EXPIRED)
        // ══════════════════════════════════════════════════════════

        // POST: api/corporate/credits/amount/5/extend
        [HttpPost("credits/amount/{id}/extend")]
        public async Task<ActionResult> ExtendAmount(int id, [FromBody] ExtendRequest req)
        {
            if (string.IsNullOrWhiteSpace(req.Reason))
                return BadRequest("دلیل تمدید الزامی است.");

            await using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                var credit = await _context.CorporateAmountCredits
                    .FirstOrDefaultAsync(x => x.AmountCreditId == id);
                if (credit == null) return NotFound("اعتبار یافت نشد.");
                if (credit.Status != CorpStatus.AmountActive && credit.Status != CorpStatus.AmountExpired)
                    return BadRequest("فقط اعتبار فعال یا منقضی قابل تمدید است.");

                var newDate = req.NewExpiryDate.Date;
                if (newDate <= credit.ExpiryDate.Date)
                    return BadRequest("تاریخ جدید باید بعد از تاریخ فعلی باشد.");

                var oldDate = credit.ExpiryDate;
                var now = DateTime.Now;
                var reason = req.Reason.Trim();

                var affected = await _context.Database.ExecuteSqlInterpolatedAsync($@"
                    UPDATE Corporate.AmountCredit
                    SET ExpiryDate = {newDate},
                        Status = CASE WHEN Status = {CorpStatus.AmountExpired}
                                      THEN {CorpStatus.AmountActive}
                                      ELSE Status END
                    WHERE AmountCreditId = {id}
                      AND Status IN ({CorpStatus.AmountActive}, {CorpStatus.AmountExpired})");

                if (affected == 0)
                {
                    await tx.RollbackAsync();
                    return Conflict("وضعیت اعتبار تغییر کرده است. دوباره تلاش کنید.");
                }

                _context.CorporateActivityLogs.Add(new ActivityLog
                {
                    Action = CorpAction.CreditExtended,
                    ContractId = credit.ContractId,
                    MemberId = credit.MemberId,
                    AmountCreditId = id,
                    Reason = reason,
                    DataJson = JsonSerializer.Serialize(new
                    {
                        Type = "AMOUNT",
                        OldExpiry = oldDate.ToString("yyyy-MM-dd"),
                        NewExpiry = newDate.ToString("yyyy-MM-dd")
                    }),
                    UserId = req.UserId,
                    CreatedAt = now
                });

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                return Ok(new { amountCreditId = id, expiryDate = newDate, status = CorpStatus.AmountActive });
            }
            catch (DbUpdateConcurrencyException)
            {
                await tx.RollbackAsync();
                return Conflict("تمدید هم‌زمان انجام شد. لطفاً دوباره تلاش کنید.");
            }
        }

        // ══════════════════════════════════════════════════════════
        // انقضای دسته‌ای (فعلاً دستی؛ بعداً BackgroundService)
        // ══════════════════════════════════════════════════════════

        // POST: api/corporate/maintenance/expire-credits
        [HttpPost("maintenance/expire-credits")]
        public async Task<ActionResult> ExpireCredits()
        {
            var today = DateTime.Today;

            var serviceCount = await _context.Database.ExecuteSqlInterpolatedAsync($@"
                UPDATE Corporate.ServiceCredit
                SET Status = {CorpStatus.ServiceExpired}
                WHERE Status = {CorpStatus.ServiceUnused}
                  AND ExpiryDate < {today}");

            var amountCount = await _context.Database.ExecuteSqlInterpolatedAsync($@"
                UPDATE Corporate.AmountCredit
                SET Status = {CorpStatus.AmountExpired}
                WHERE Status = {CorpStatus.AmountActive}
                  AND ExpiryDate < {today}");

            return Ok(new { serviceExpired = serviceCount, amountExpired = amountCount });
        }
    }
}