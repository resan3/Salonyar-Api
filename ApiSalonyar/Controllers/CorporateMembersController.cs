using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ApiSalonyar.Models;
using ApiSalonyar.Models.Corporate;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApiSalonyar.Controllers
{
    [Route("api/corporate")]
    [ApiController]
    public class CorporateMembersController : ControllerBase
    {
        private readonly ClinicDbContext _context;
        public CorporateMembersController(ClinicDbContext context) => _context = context;

        // کاراکترهای مجاز برای کد اختصاصی (بدون 0 O 1 I L)
        private const string CodeAlphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

        // ══════════════════════════════════════════════════════════
        // DTOها
        // ══════════════════════════════════════════════════════════

        public class MemberRequest
        {
            public int CompanyId { get; set; }
            public string FirstName { get; set; } = null!;
            public string LastName { get; set; } = null!;
            public string Mobile { get; set; } = null!;
            public string? Notes { get; set; }
            public int? UserId { get; set; }
        }

        public class AllocateServiceRequest
        {
            public int ContractItemId { get; set; }
            public int Quantity { get; set; }
            public int? UserId { get; set; }
        }

        public class AllocateAmountRequest
        {
            public int ContractItemId { get; set; }
            public decimal Amount { get; set; }
            public int? UserId { get; set; }
        }

        // ══════════════════════════════════════════════════════════
        // افراد
        // ══════════════════════════════════════════════════════════

        // GET: api/corporate/members?companyId=1&q=0912
        [HttpGet("members")]
        public async Task<ActionResult> GetMembers(
            [FromQuery] int? companyId,
            [FromQuery] string? q)
        {
            var query = _context.CorporateMembers.Where(x => !x.IsDeleted);
            if (companyId.HasValue)
                query = query.Where(x => x.CompanyId == companyId.Value);
            if (!string.IsNullOrWhiteSpace(q))
            {
                var term = q.Trim();
                query = query.Where(x =>
                    x.Mobile.Contains(term) ||
                    x.AccessCode == term.ToUpper() ||
                    (x.FirstName + " " + x.LastName).Contains(term));
            }

            var result = await query
                .OrderByDescending(x => x.MemberId)
                .Select(x => new
                {
                    x.MemberId,
                    x.CompanyId,
                    x.FirstName,
                    x.LastName,
                    x.Mobile,
                    x.AccessCode,
                    x.IsActive
                })
                .Take(200)
                .ToListAsync();

            return Ok(result);
        }

        // GET: api/corporate/members/5
        [HttpGet("members/{id}")]
        public async Task<ActionResult> GetMember(int id)
        {
            var member = await _context.CorporateMembers
                .Where(x => x.MemberId == id && !x.IsDeleted)
                .Select(x => new
                {
                    x.MemberId,
                    x.CompanyId,
                    x.FirstName,
                    x.LastName,
                    x.Mobile,
                    x.AccessCode,
                    x.IsActive,
                    x.Notes,
                    ServiceCredits = x.ServiceCredits.Select(s => new
                    {
                        s.ServiceCreditId,
                        s.ContractId,
                        s.ContractItemId,
                        s.TreatmentId,
                        TreatmentTitle = s.Treatment != null ? s.Treatment.Title : null,
                        s.Status,
                        s.ExpiryDate,
                        s.UsedAt
                    }),
                    AmountCredits = x.AmountCredits.Select(a => new
                    {
                        a.AmountCreditId,
                        a.ContractId,
                        a.ContractItemId,
                        a.Amount,
                        a.UsedAmount,
                        RemainingAmount = a.Amount - a.UsedAmount,
                        a.Status,
                        a.ExpiryDate
                    })
                })
                .FirstOrDefaultAsync();

            if (member == null) return NotFound();
            return Ok(member);
        }

        // POST: api/corporate/members
        [HttpPost("members")]
        public async Task<ActionResult> CreateMember([FromBody] MemberRequest req)
        {
            if (string.IsNullOrWhiteSpace(req.FirstName) || string.IsNullOrWhiteSpace(req.LastName))
                return BadRequest("نام و نام خانوادگی الزامی است.");

            var mobile = NormalizeMobile(req.Mobile);
            if (mobile == null)
                return BadRequest("شماره موبایل نامعتبر است (مثال: 09121234567).");

            var companyExists = await _context.CorporateCompanies
                .AnyAsync(x => x.CompanyId == req.CompanyId && !x.IsDeleted && x.IsActive);
            if (!companyExists)
                return BadRequest("شرکت یافت نشد یا غیرفعال است.");

            var duplicate = await _context.CorporateMembers
                .AnyAsync(x => x.CompanyId == req.CompanyId && x.Mobile == mobile && !x.IsDeleted);
            if (duplicate)
                return Conflict("این شماره موبایل قبلاً در همین شرکت ثبت شده است.");

            var now = DateTime.Now;
            var code = await GenerateUniqueAccessCodeAsync();

            var member = new Member
            {
                CompanyId = req.CompanyId,
                FirstName = req.FirstName.Trim(),
                LastName = req.LastName.Trim(),
                Mobile = mobile,
                AccessCode = code,
                IsActive = true,
                Notes = req.Notes,
                IsDeleted = false,
                CreatedAt = now,
                CreatedByUserId = req.UserId
            };

            _context.CorporateMembers.Add(member);
            await _context.SaveChangesAsync();



            return Ok(new { member.MemberId, member.AccessCode, member.FirstName, member.LastName, member.Mobile });
        }

        // ══════════════════════════════════════════════════════════
        // تخصیص اعتبار خدمت (هر جلسه = یک ServiceCredit)
        // ══════════════════════════════════════════════════════════

        // POST: api/corporate/members/5/allocate-service
        [HttpPost("members/{id}/allocate-service")]
        public async Task<ActionResult> AllocateService(int id, [FromBody] AllocateServiceRequest req)
        {
            if (req.Quantity <= 0 || req.Quantity > 100)
                return BadRequest("تعداد باید بین ۱ تا ۱۰۰ باشد.");

            await using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                var member = await _context.CorporateMembers
                    .FirstOrDefaultAsync(x => x.MemberId == id && !x.IsDeleted);
                if (member == null) return NotFound("فرد یافت نشد.");
                if (!member.IsActive) return BadRequest("این فرد غیرفعال است.");

                var item = await _context.CorporateContractItems
                    .Include(x => x.Contract)
                    .FirstOrDefaultAsync(x => x.ContractItemId == req.ContractItemId);
                if (item == null) return NotFound("آیتم قرارداد یافت نشد.");
                if (item.ItemType != CorpStatus.ItemService)
                    return BadRequest("این آیتم از نوع خدمت نیست.");
                if (item.Contract == null || item.Contract.IsDeleted)
                    return BadRequest("قرارداد معتبر نیست.");
                if (item.Contract.CompanyId != member.CompanyId)
                    return BadRequest("این قرارداد متعلق به شرکت این فرد نیست.");
                if (item.Contract.Status != CorpStatus.ContractActive)
                    return BadRequest("قرارداد فعال نیست.");

                // کنترل ظرفیت اتمیک: اگر ظرفیت کافی نباشد هیچ ردیفی تغییر نمی‌کند
                var affected = await _context.Database.ExecuteSqlInterpolatedAsync($@"
                    UPDATE Corporate.ContractItem
                    SET AllocatedQuantity = AllocatedQuantity + {req.Quantity}
                    WHERE ContractItemId = {req.ContractItemId}
                      AND AllocatedQuantity + {req.Quantity} <= Quantity");

                if (affected == 0)
                {
                    await tx.RollbackAsync();
                    return BadRequest("ظرفیت خریداری‌شده این خدمت کافی نیست.");
                }

                var expiry = item.Contract.EndDate.Date;
                var now = DateTime.Now;

                for (int i = 0; i < req.Quantity; i++)
                {
                    _context.CorporateServiceCredits.Add(new ServiceCredit
                    {
                        MemberId = id,
                        ContractItemId = item.ContractItemId,
                        ContractId = item.ContractId,
                        TreatmentId = item.TreatmentId!.Value,
                        Status = CorpStatus.ServiceUnused,
                        ExpiryDate = expiry,
                        CreatedAt = now,
                        CreatedByUserId = req.UserId
                    });
                }

                _context.CorporateActivityLogs.Add(new ActivityLog
                {
                    Action = CorpAction.CreditAllocated,
                    ContractId = item.ContractId,
                    MemberId = id,
                    DataJson = JsonSerializer.Serialize(new
                    {
                        Type = "SERVICE",
                        req.ContractItemId,
                        req.Quantity,
                        item.TreatmentId
                    }),
                    UserId = req.UserId,
                    CreatedAt = now
                });

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                return Ok(new { memberId = id, allocated = req.Quantity, expiryDate = expiry });
            }
            catch (DbUpdateConcurrencyException)
            {
                await tx.RollbackAsync();
                return Conflict("تخصیص هم‌زمان انجام شد. لطفاً دوباره تلاش کنید.");
            }
        }

        // ══════════════════════════════════════════════════════════
        // تخصیص اعتبار مبلغی (هر فرد = یک AmountCredit)
        // ══════════════════════════════════════════════════════════

        // POST: api/corporate/members/5/allocate-amount
        // POST: api/corporate/members/5/allocate-amount
        [HttpPost("members/{id}/allocate-amount")]
        public async Task<ActionResult> AllocateAmount(int id, [FromBody] AllocateAmountRequest req)
        {
            if (req.Amount <= 0)
                return BadRequest("مبلغ اعتبار باید بیشتر از صفر باشد.");

            await using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                var member = await _context.CorporateMembers
                    .FirstOrDefaultAsync(x => x.MemberId == id && !x.IsDeleted);
                if (member == null) return NotFound("فرد یافت نشد.");
                if (!member.IsActive) return BadRequest("این فرد غیرفعال است.");

                var item = await _context.CorporateContractItems
                    .Include(x => x.Contract)
                    .FirstOrDefaultAsync(x => x.ContractItemId == req.ContractItemId);
                if (item == null) return NotFound("آیتم قرارداد یافت نشد.");
                if (item.ItemType != CorpStatus.ItemAmount)
                    return BadRequest("این آیتم از نوع مبلغی نیست.");
                if (item.Contract == null || item.Contract.IsDeleted)
                    return BadRequest("قرارداد معتبر نیست.");
                if (item.Contract.CompanyId != member.CompanyId)
                    return BadRequest("این قرارداد متعلق به شرکت این فرد نیست.");
                if (item.Contract.Status != CorpStatus.ContractActive)
                    return BadRequest("قرارداد فعال نیست.");

                // کنترل ظرفیت اتمیک
                var affected = await _context.Database.ExecuteSqlInterpolatedAsync($@"
            UPDATE Corporate.ContractItem
            SET AllocatedAmount = AllocatedAmount + {req.Amount}
            WHERE ContractItemId = {req.ContractItemId}
              AND AllocatedAmount + {req.Amount} <= CreditAmount");

                if (affected == 0)
                {
                    await tx.RollbackAsync();
                    return BadRequest("ظرفیت اعتبار مبلغی این آیتم کافی نیست.");
                }

                var now = DateTime.Now;
                var expiry = item.Contract.EndDate.Date;

                var credit = new AmountCredit
                {
                    MemberId = id,
                    ContractItemId = item.ContractItemId,
                    ContractId = item.ContractId,
                    Amount = req.Amount,
                    UsedAmount = 0,
                    Status = CorpStatus.AmountActive,
                    ExpiryDate = expiry,
                    CreatedAt = now,
                    CreatedByUserId = req.UserId
                };
                _context.CorporateAmountCredits.Add(credit);
                await _context.SaveChangesAsync();   // AmountCreditId ساخته می‌شود

                _context.CorporateActivityLogs.Add(new ActivityLog
                {
                    Action = CorpAction.CreditAllocated,
                    ContractId = item.ContractId,
                    MemberId = id,
                    AmountCreditId = credit.AmountCreditId,
                    DataJson = JsonSerializer.Serialize(new
                    {
                        Type = "AMOUNT",
                        req.ContractItemId,
                        req.Amount
                    }),
                    UserId = req.UserId,
                    CreatedAt = now
                });
                await _context.SaveChangesAsync();

                await tx.CommitAsync();

                return Ok(new
                {
                    memberId = id,
                    amountCreditId = credit.AmountCreditId,
                    amount = credit.Amount,
                    expiryDate = expiry
                });
            }
            catch (DbUpdateConcurrencyException)
            {
                await tx.RollbackAsync();
                return Conflict("تخصیص هم‌زمان انجام شد. لطفاً دوباره تلاش کنید.");
            }
        }

        // ══════════════════════════════════════════════════════════
        // کمکی‌ها
        // ══════════════════════════════════════════════════════════

        private static string? NormalizeMobile(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var digits = new string(raw.Where(char.IsDigit).ToArray());
            // تبدیل ۰۹ فارسی و +98 به فرمت ۰۹xxxxxxxxx
            if (digits.StartsWith("98") && digits.Length == 12) digits = "0" + digits.Substring(2);
            return digits.Length == 11 && digits.StartsWith("09") ? digits : null;
        }

        private async Task<string> GenerateUniqueAccessCodeAsync()
        {
            for (int attempt = 0; attempt < 10; attempt++)
            {
                var sb = new StringBuilder(8);
                for (int i = 0; i < 8; i++)
                    sb.Append(CodeAlphabet[RandomNumberGenerator.GetInt32(CodeAlphabet.Length)]);
                var code = sb.ToString();

                bool exists = await _context.CorporateMembers.AnyAsync(x => x.AccessCode == code);
                if (!exists) return code;
            }
            throw new InvalidOperationException("ساخت کد اختصاصی ناموفق بود.");
        }
    }
}