using System.Text.Json;
using ApiSalonyar.Models;
using ApiSalonyar.Models.Corporate;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApiSalonyar.Controllers
{
    [Route("api/corporate")]
    [ApiController]
    public class CorporateUsageController : ControllerBase
    {
        private readonly ClinicDbContext _context;
        public CorporateUsageController(ClinicDbContext context) => _context = context;

        // ══════════════════════════════════════════════════════════
        // DTOها
        // ══════════════════════════════════════════════════════════

        public class UseServiceRequest
        {
            public long ServiceCreditId { get; set; }
            public int? ReservationId { get; set; }
            public int? UserId { get; set; }
        }

        public class UseAmountRequest
        {
            public int AmountCreditId { get; set; }
            public decimal Amount { get; set; }
            public int? TreatmentId { get; set; }
            public int? ReservationId { get; set; }
            public int? UserId { get; set; }
        }

        public class RevertRequest
        {
            public string Reason { get; set; } = null!;
            public int? UserId { get; set; }
        }

        // ══════════════════════════════════════════════════════════
        // جستجو و مشاهده با کد اختصاصی
        // ══════════════════════════════════════════════════════════

        // GET: api/corporate/lookup/{accessCode}
        // اپراتور کد را وارد می‌کند و وضعیت کامل اعتبارهای فرد را می‌بیند
        [HttpGet("lookup/{accessCode}")]
        public async Task<ActionResult> Lookup(string accessCode)
        {
            var code = (accessCode ?? "").Trim().ToUpper();
            var today = DateTime.Today;

            var member = await _context.CorporateMembers
                .Where(x => x.AccessCode == code && !x.IsDeleted)
                .Select(x => new
                {
                    x.MemberId,
                    x.FirstName,
                    x.LastName,
                    x.Mobile,
                    x.IsActive,
                    CompanyName = x.Company != null ? x.Company.Name : null,
                    x.CompanyId,
                    ServiceCredits = x.ServiceCredits
                        .OrderBy(s => s.Status)
                        .ThenBy(s => s.ExpiryDate)
                        .Select(s => new
                        {
                            s.ServiceCreditId,
                            s.ContractId,
                            s.ContractItemId,
                            s.TreatmentId,
                            TreatmentTitle = s.Treatment != null ? s.Treatment.Title : null,
                            // وضعیت نمایشی: UNUSED منقضی‌شده در خواندن، EXPIRED دیده می‌شود
                            DisplayStatus = (s.Status == CorpStatus.ServiceUnused && s.ExpiryDate < today)
                                ? CorpStatus.ServiceExpired
                                : s.Status,
                            s.Status,
                            s.ExpiryDate,
                            s.UsedAt
                        }),
                    AmountCredits = x.AmountCredits
                        .OrderBy(a => a.Status)
                        .ThenBy(a => a.ExpiryDate)
                        .Select(a => new
                        {
                            a.AmountCreditId,
                            a.ContractId,
                            a.ContractItemId,
                            a.Amount,
                            a.UsedAmount,
                            RemainingAmount = a.Amount - a.UsedAmount,
                            DisplayStatus = (a.Status == CorpStatus.AmountActive && a.ExpiryDate < today)
                                ? CorpStatus.AmountExpired
                                : a.Status,
                            a.Status,
                            a.ExpiryDate,
                            Transactions = a.Transactions
                                .OrderByDescending(t => t.CreatedAt)
                                .Take(20)
                                .Select(t => new
                                {
                                    t.TransactionId,
                                    t.TxType,
                                    t.Amount,
                                    t.Reason,
                                    t.CreatedAt
                                })
                        })
                })
                .FirstOrDefaultAsync();

            if (member == null) return NotFound("کد اختصاصی نامعتبر است.");

            var contractOk = await _context.CorporateContracts
                .Where(c => c.CompanyId == member.CompanyId && !c.IsDeleted)
                .Select(c => new { c.ContractId, c.Status, c.EndDate })
                .ToListAsync();

            return Ok(new { member, contracts = contractOk });
        }

        // ══════════════════════════════════════════════════════════
        // مصرف خدمت (یک جلسه)
        // ══════════════════════════════════════════════════════════

        // POST: api/corporate/usage/service
        [HttpPost("usage/service")]
        public async Task<ActionResult> UseService([FromBody] UseServiceRequest req)
        {
            await using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                var credit = await _context.CorporateServiceCredits
                    .Include(x => x.Member)
                    .FirstOrDefaultAsync(x => x.ServiceCreditId == req.ServiceCreditId);
                if (credit == null) return NotFound("اعتبار یافت نشد.");
                if (credit.Member == null || credit.Member.IsDeleted || !credit.Member.IsActive)
                    return BadRequest("فرد فعال نیست.");

                var contractActive = await _context.CorporateContracts
                    .AnyAsync(c => c.ContractId == credit.ContractId
                                && !c.IsDeleted
                                && c.Status == CorpStatus.ContractActive);
                if (!contractActive)
                    return BadRequest("قرارداد فعال نیست.");

                var now = DateTime.Now;

                // مصرف اتمیک: فقط اگر هنوز UNUSED و منقضی‌نشده باشد
                var affected = await _context.Database.ExecuteSqlInterpolatedAsync($@"
                    UPDATE Corporate.ServiceCredit
                    SET Status = {CorpStatus.ServiceUsed},
                        UsedAt = {now},
                        UsedByUserId = {req.UserId},
                        UsedReservationId = {req.ReservationId}
                    WHERE ServiceCreditId = {req.ServiceCreditId}
                      AND Status = {CorpStatus.ServiceUnused}
                      AND ExpiryDate >= {DateTime.Today}");

                if (affected == 0)
                {
                    await tx.RollbackAsync();
                    return Conflict("این جلسه قبلاً مصرف شده یا منقضی شده است.");
                }

                _context.CorporateActivityLogs.Add(new ActivityLog
                {
                    Action = CorpAction.CreditUsed,
                    ContractId = credit.ContractId,
                    MemberId = credit.MemberId,
                    ServiceCreditId = credit.ServiceCreditId,
                    DataJson = JsonSerializer.Serialize(new
                    {
                        Type = "SERVICE",
                        credit.TreatmentId,
                        req.ReservationId
                    }),
                    UserId = req.UserId,
                    CreatedAt = now
                });

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                return Ok(new { serviceCreditId = req.ServiceCreditId, status = CorpStatus.ServiceUsed });
            }
            catch (DbUpdateConcurrencyException)
            {
                await tx.RollbackAsync();
                return Conflict("مصرف هم‌زمان انجام شد. لطفاً دوباره تلاش کنید.");
            }
        }

        // ══════════════════════════════════════════════════════════
        // مصرف اعتبار مبلغی (برداشت جزئی)
        // ══════════════════════════════════════════════════════════

        // POST: api/corporate/usage/amount
        [HttpPost("usage/amount")]
        public async Task<ActionResult> UseAmount([FromBody] UseAmountRequest req)
        {
            if (req.Amount <= 0)
                return BadRequest("مبلغ مصرف باید بیشتر از صفر باشد.");

            await using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                var credit = await _context.CorporateAmountCredits
                    .Include(x => x.Member)
                    .FirstOrDefaultAsync(x => x.AmountCreditId == req.AmountCreditId);
                if (credit == null) return NotFound("اعتبار یافت نشد.");
                if (credit.Member == null || credit.Member.IsDeleted || !credit.Member.IsActive)
                    return BadRequest("فرد فعال نیست.");

                var contractActive = await _context.CorporateContracts
                    .AnyAsync(c => c.ContractId == credit.ContractId
                                && !c.IsDeleted
                                && c.Status == CorpStatus.ContractActive);
                if (!contractActive)
                    return BadRequest("قرارداد فعال نیست.");

                var now = DateTime.Now;
                var today = DateTime.Today;

                // اگر موجودی کافی نباشد هیچ ردیفی تغییر نمی‌کند
                var affected = await _context.Database.ExecuteSqlInterpolatedAsync($@"
                    UPDATE Corporate.AmountCredit
                    SET UsedAmount = UsedAmount + {req.Amount},
                        Status = CASE WHEN UsedAmount + {req.Amount} = Amount
                                      THEN {CorpStatus.AmountDepleted}
                                      ELSE Status END
                    WHERE AmountCreditId = {req.AmountCreditId}
                      AND Status = {CorpStatus.AmountActive}
                      AND ExpiryDate >= {today}
                      AND UsedAmount + {req.Amount} <= Amount");

                if (affected == 0)
                {
                    await tx.RollbackAsync();
                    // محاسبه مانده برای پیام راهنما (خارج از تراکنش تغییرکننده)
                    var remaining = await _context.CorporateAmountCredits
                        .Where(x => x.AmountCreditId == req.AmountCreditId)
                        .Select(x => x.Amount - x.UsedAmount)
                        .FirstOrDefaultAsync();
                    return BadRequest(new
                    {
                        message = "موجودی اعتبار کافی نیست یا اعتبار منقضی/باطل شده است.",
                        remainingAmount = remaining,
                        requestedAmount = req.Amount
                    });
                }

                _context.CorporateAmountCreditTransactions.Add(new AmountCreditTransaction
                {
                    AmountCreditId = req.AmountCreditId,
                    TxType = CorpStatus.TxUse,
                    Amount = req.Amount,
                    TreatmentId = req.TreatmentId,
                    ReservationId = req.ReservationId,
                    CreatedAt = now,
                    CreatedByUserId = req.UserId
                });

                _context.CorporateActivityLogs.Add(new ActivityLog
                {
                    Action = CorpAction.CreditUsed,
                    ContractId = credit.ContractId,
                    MemberId = credit.MemberId,
                    AmountCreditId = credit.AmountCreditId,
                    DataJson = JsonSerializer.Serialize(new
                    {
                        Type = "AMOUNT",
                        req.Amount,
                        req.TreatmentId,
                        req.ReservationId
                    }),
                    UserId = req.UserId,
                    CreatedAt = now
                });

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                // مقدار تازه را بخوانیم
                var updated = await _context.CorporateAmountCredits
                    .AsNoTracking()
                    .Where(x => x.AmountCreditId == req.AmountCreditId)
                    .Select(x => new { x.UsedAmount, x.Amount, x.Status })
                    .FirstAsync();

                return Ok(new
                {
                    amountCreditId = req.AmountCreditId,
                    usedNow = req.Amount,
                    remainingAmount = updated.Amount - updated.UsedAmount,
                    status = updated.Status
                });
            }
            catch (DbUpdateConcurrencyException)
            {
                await tx.RollbackAsync();
                return Conflict("مصرف هم‌زمان انجام شد. لطفاً دوباره تلاش کنید.");
            }
        }

        // ══════════════════════════════════════════════════════════
        // اصلاح مصرف اشتباه
        // ══════════════════════════════════════════════════════════

        // POST: api/corporate/usage/amount-transactions/5/revert
        // تراکنش USE اصلی حذف نمی‌شود؛ یک REVERT جدید ثبت می‌شود
        [HttpPost("usage/amount-transactions/{txId}/revert")]
        public async Task<ActionResult> RevertAmountUsage(long txId, [FromBody] RevertRequest req)
        {
            if (string.IsNullOrWhiteSpace(req.Reason))
                return BadRequest("دلیل اصلاح الزامی است.");

            await using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                var original = await _context.CorporateAmountCreditTransactions
                    .FirstOrDefaultAsync(x => x.TransactionId == txId);
                if (original == null) return NotFound("تراکنش یافت نشد.");
                if (original.TxType != CorpStatus.TxUse)
                    return BadRequest("فقط تراکنش مصرف قابل اصلاح است.");

                // جلوگیری از اصلاح دوباره همان تراکنش
                var alreadyReverted = await _context.CorporateAmountCreditTransactions
                    .AnyAsync(x => x.RevertsTxId == txId);
                if (alreadyReverted)
                    return BadRequest("این مصرف قبلاً اصلاح شده است.");

                var now = DateTime.Now;

                // کاهش اتمیک مبلغ مصرفی
                var affected = await _context.Database.ExecuteSqlInterpolatedAsync($@"
                    UPDATE Corporate.AmountCredit
                    SET UsedAmount = UsedAmount - {original.Amount},
                        Status = CASE WHEN Status = {CorpStatus.AmountDepleted}
                                      THEN {CorpStatus.AmountActive}
                                      ELSE Status END
                    WHERE AmountCreditId = {original.AmountCreditId}
                      AND UsedAmount >= {original.Amount}");

                if (affected == 0)
                {
                    await tx.RollbackAsync();
                    return BadRequest("امکان اصلاح وجود ندارد (مبلغ مصرفی کمتر از مقدار اصلاح است).");
                }

                _context.CorporateAmountCreditTransactions.Add(new AmountCreditTransaction
                {
                    AmountCreditId = original.AmountCreditId,
                    TxType = CorpStatus.TxRevert,
                    Amount = original.Amount,
                    TreatmentId = original.TreatmentId,
                    ReservationId = original.ReservationId,
                    RevertsTxId = original.TransactionId,
                    Reason = req.Reason.Trim(),
                    CreatedAt = now,
                    CreatedByUserId = req.UserId
                });

                _context.CorporateActivityLogs.Add(new ActivityLog
                {
                    Action = CorpAction.UsageReverted,
                    AmountCreditId = original.AmountCreditId,
                    Reason = req.Reason.Trim(),
                    DataJson = JsonSerializer.Serialize(new
                    {
                        RevertedTxId = txId,
                        original.Amount
                    }),
                    UserId = req.UserId,
                    CreatedAt = now
                });

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                return Ok(new { revertedTxId = txId, amountCreditId = original.AmountCreditId, amount = original.Amount });
            }
            catch (DbUpdateConcurrencyException)
            {
                await tx.RollbackAsync();
                return Conflict("اصلاح هم‌زمان انجام شد. لطفاً دوباره تلاش کنید.");
            }
        }

        // POST: api/corporate/usage/service/5/revert
        // اصلاح مصرف خدمت: برگرداندن به UNUSED با ثبت دلیل
        [HttpPost("usage/service/{id}/revert")]
        public async Task<ActionResult> RevertServiceUsage(long id, [FromBody] RevertRequest req)
        {
            if (string.IsNullOrWhiteSpace(req.Reason))
                return BadRequest("دلیل اصلاح الزامی است.");

            await using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                var credit = await _context.CorporateServiceCredits
                    .FirstOrDefaultAsync(x => x.ServiceCreditId == id);
                if (credit == null) return NotFound("اعتبار یافت نشد.");

                var affected = await _context.Database.ExecuteSqlInterpolatedAsync($@"
                    UPDATE Corporate.ServiceCredit
                    SET Status = {CorpStatus.ServiceUnused},
                        UsedAt = NULL,
                        UsedByUserId = NULL,
                        UsedReservationId = NULL
                    WHERE ServiceCreditId = {id}
                      AND Status = {CorpStatus.ServiceUsed}");

                if (affected == 0)
                {
                    await tx.RollbackAsync();
                    return BadRequest("این اعتبار مصرف‌شده نیست.");
                }

                _context.CorporateActivityLogs.Add(new ActivityLog
                {
                    Action = CorpAction.UsageReverted,
                    ContractId = credit.ContractId,
                    MemberId = credit.MemberId,
                    ServiceCreditId = id,
                    Reason = req.Reason.Trim(),
                    DataJson = JsonSerializer.Serialize(new { Type = "SERVICE" }),
                    UserId = req.UserId,
                    CreatedAt = DateTime.Now
                });

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                return Ok(new { serviceCreditId = id, status = CorpStatus.ServiceUnused });
            }
            catch (DbUpdateConcurrencyException)
            {
                await tx.RollbackAsync();
                return Conflict("اصلاح هم‌زمان انجام شد. لطفاً دوباره تلاش کنید.");
            }
        }
    }
}