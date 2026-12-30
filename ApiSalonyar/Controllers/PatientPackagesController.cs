using ApiSalonyar.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApiSalonyar.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class PatientPackagesController : ControllerBase
    {
        private readonly ClinicDbContext _context;
        public PatientPackagesController(ClinicDbContext context) => _context = context;

        [HttpGet]
        public async Task<ActionResult<IEnumerable<PatientPackage>>> GetPackages(
            [FromQuery] int? patientId, [FromQuery] string? status)
        {
            var query = _context.PatientPackages
                .Include(x => x.Patient)
                .Include(x => x.PackageTemplate).ThenInclude(x => x.Treatment)
                .Include(x => x.PackageUsages)
                .Where(x => !x.IsDeleted);

            if (patientId.HasValue) query = query.Where(x => x.PatientId == patientId.Value);
            if (!string.IsNullOrEmpty(status)) query = query.Where(x => x.Status == status);

            return await query.OrderByDescending(x => x.PurchaseDate).ToListAsync();
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<PatientPackage>> GetPackage(int id)
        {
            var item = await _context.PatientPackages
                .Include(x => x.Patient)
                .Include(x => x.PackageTemplate).ThenInclude(x => x.Treatment)
                .Include(x => x.PackageUsages).ThenInclude(x => x.Visit)
                .FirstOrDefaultAsync(x => x.PatientPackageId == id && !x.IsDeleted);
            if (item == null) return NotFound();
            return item;
        }

        // ── خرید پکیج + صدور فاکتور خودکار (ثبت پکیج، فاکتور و پرداخت در یک تراکنش) ──
        [HttpPost]
        public async Task<ActionResult<object>> PostPackage(PatientPackageCreateDto dto)
        {
            ModelState.Clear();
            if (dto == null) return BadRequest("داده‌ای ارسال نشده است.");
            if (dto.PaidAmount < 0) return BadRequest("مبلغ پکیج نمی‌تواند منفی باشد.");
            if (dto.PatientId <= 0) return BadRequest("مراجعه‌کننده انتخاب نشده است.");

            var template = await _context.PackageTemplates.FindAsync(dto.PackageTemplateId);
            if (template == null) return BadRequest("قالب پکیج یافت نشد.");

            // مبلغ فاکتور:
            // جلسه‌ای → مبلغ پرداختی (قیمت پکیج)
            // اعتباری → مبلغ اعتبار (چون فاکتور باید با اعتبار همخوانی داشته باشه)
            bool isCredit = template.PackageType == "CREDIT";
            decimal invAmount = isCredit
                ? (template.CreditAmount ?? dto.PaidAmount)
                : dto.PaidAmount;

            // اعتبارسنجی پرداخت قبل از شروع تراکنش
            var payCode = (dto.PaymentCode ?? "").Trim();
            if (payCode.Length > 100) return BadRequest("کد پرداخت بیش از حد طولانی است.");
            PaymentMethod? payMethod = null;
            bool paidNow = dto.IsPaid && invAmount > 0;
            if (dto.IsPaid && dto.PaymentMethodId == null)
                return BadRequest("روش پرداخت را انتخاب کنید.");
            if (paidNow)
            {
                payMethod = await _context.PaymentMethods
                    .FirstOrDefaultAsync(m => m.PaymentMethodId == dto.PaymentMethodId && !m.IsDeleted);
                if (payMethod == null) return BadRequest("روش پرداخت معتبر نیست.");
                if (payCode != "")
                {
                    var codePattern = "کد: " + payCode;
                    var dup = await _context.Payments.AnyAsync(p =>
                        !p.IsDeleted && p.PaymentMethodId == payMethod.PaymentMethodId &&
                        (p.ConfirmationCode == payCode || (p.Notes != null && p.Notes.Contains(codePattern))));
                    if (dup)
                        return BadRequest($"کد پرداخت «{payCode}» قبلاً برای این روش پرداخت ثبت شده است.");
                }
            }

            var now = DateTime.Now;
            var item = new PatientPackage
            {
                BranchId = dto.BranchId == 0 ? 1 : dto.BranchId,
                PatientId = dto.PatientId,
                PackageTemplateId = dto.PackageTemplateId,
                GiftCode = dto.GiftCode,
                GiftRecipientName = dto.GiftRecipientName,
                GiftRecipientMobile = dto.GiftRecipientMobile,
                IsGiftUsed = dto.IsGiftUsed,
                GiftUsedByPatientId = dto.GiftUsedByPatientId,
                PaidAmount = dto.PaidAmount,
                PurchaseDate = now,
                ExpiryDate = now.AddDays(template.ValidityDays),
                Status = "ACTIVE",
                Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim(),
                Title = string.IsNullOrWhiteSpace(dto.Title) ? null : dto.Title.Trim(),
                UsedSessions = 0,
                UsedCredit = 0,
                TotalSessions = template.SessionCount,
                CreditAmount = template.CreditAmount,
                CreatedAt = now,
                CreatedByUserId = dto.CreatedByUserId,
                IsDeleted = false,
            };

            using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                _context.PatientPackages.Add(item);
                await _context.SaveChangesAsync(); // ID گرفته می‌شه

                // شماره فاکتور یکتا برای همان روز
                var dayStart = now.Date;
                var dayEnd = dayStart.AddDays(1);
                int seq = await _context.Invoices
                    .CountAsync(x => x.InvoiceDate >= dayStart && x.InvoiceDate < dayEnd) + 1;
                string invNo;
                while (true)
                {
                    invNo = $"PKG-{now:yyyyMMdd}-{seq:D3}";
                    if (!await _context.Invoices.AnyAsync(x => x.InvoiceNumber == invNo)) break;
                    seq++;
                }

                var invoice = new Invoice
                {
                    BranchId = 1,
                    PatientPackageId = item.PatientPackageId,
                    PatientId = item.PatientId,
                    InvoiceNumber = invNo,
                    InvoiceDate = now,
                    TotalAmount = invAmount,
                    DiscountPercent = 0,
                    DiscountAmount = 0,
                    TaxPercent = 0,
                    TaxAmount = 0,
                    FinalAmount = invAmount,
                    PaidAmount = paidNow ? invAmount : 0,
                    RemainingAmount = paidNow ? 0 : invAmount,
                    Status = paidNow ? "PAID" : "PENDING",
                    Notes = $"PKG:{item.PatientPackageId} - {template.Title}",
                    CreatedAt = now,
                    IsDeleted = false,
                    InvoiceItems = new List<InvoiceItem>
                    {
                        new InvoiceItem
                        {
                            Description     = template.Title,
                            Quantity        = 1,
                            UnitPrice       = invAmount,
                            DiscountPercent = 0,
                            DiscountAmount  = 0,
                            TotalPrice      = invAmount,
                        }
                    }
                };

                if (paidNow && payMethod != null)
                {
                    invoice.Payments!.Add(new Payment
                    {
                        PaymentMethodId = payMethod.PaymentMethodId,
                        Amount = invAmount,
                        ConfirmationCode = payCode == "" ? null : payCode,
                        PaidAt = now,
                        CollectedByUserId = dto.CreatedByUserId,
                        Notes = "تسویه پکیج" + (payCode != "" ? $" — کد: {payCode}" : ""),
                        IsDeleted = false,
                        CreatedAt = now,
                    });
                }

                _context.Invoices.Add(invoice);
                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                return Ok(new { patientPackage = item, invoice });
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();
                return StatusCode(500, "ثبت پکیج و فاکتور انجام نشد: " + ex.Message);
            }
        }

        // ── استفاده از جلسه یا اعتبار ──
        [HttpPost("{id}/use")]
        public async Task<ActionResult<object>> UsePackage(int id, [FromBody] PackageUsage usage)
        {
            ModelState.Clear();
            var pkg = await _context.PatientPackages
                .Include(x => x.PackageTemplate)
                .FirstOrDefaultAsync(x => x.PatientPackageId == id && !x.IsDeleted);

            if (pkg == null) return NotFound();
            if (pkg.Status != "ACTIVE") return BadRequest("این پکیج فعال نیست.");
            if (pkg.ExpiryDate < DateTime.Now)
            {
                pkg.Status = "EXPIRED";
                await _context.SaveChangesAsync();
                return BadRequest("اعتبار این پکیج منقضی شده است.");
            }

            // چک جلسات (SESSION)
            if (pkg.TotalSessions.HasValue && pkg.UsedSessions >= pkg.TotalSessions)
                return BadRequest("تمام جلسات این پکیج استفاده شده است.");

            // چک اعتبار (CREDIT)
            if (pkg.CreditAmount.HasValue)
            {
                if (pkg.UsedCredit >= pkg.CreditAmount)
                    return BadRequest("اعتبار این پکیج تمام شده است.");
                if (usage.CreditUsed.HasValue &&
                    usage.CreditUsed.Value > (pkg.CreditAmount - pkg.UsedCredit))
                    return BadRequest("مبلغ درخواستی از اعتبار باقیمانده بیشتر است.");
            }

            usage.PatientPackageId = id;
           // usage.UsedAt = DateTime.Now;
            usage.UsedAt = usage.SessionDate.HasValue ? usage.SessionDate.Value : DateTime.Now;
            usage.CreatedAt = DateTime.Now;
            usage.SessionNumber = pkg.UsedSessions + 1;

            _context.PackageUsages.Add(usage);

            pkg.UsedSessions += 1;
            if (usage.CreditUsed.HasValue) pkg.UsedCredit += usage.CreditUsed.Value;

            if (pkg.TotalSessions.HasValue && pkg.UsedSessions >= pkg.TotalSessions)
                pkg.Status = "COMPLETED";
            if (pkg.CreditAmount.HasValue && pkg.UsedCredit >= pkg.CreditAmount)
                pkg.Status = "COMPLETED";

            await _context.SaveChangesAsync();

            return Ok(new
            {
                remainingSessions = pkg.TotalSessions.HasValue
                    ? pkg.TotalSessions - pkg.UsedSessions : (int?)null,
                remainingCredit = pkg.CreditAmount.HasValue
                    ? pkg.CreditAmount - pkg.UsedCredit : (decimal?)null,
                status = pkg.Status,
            });
        }

        // ── حذف پکیج ──
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeletePackage(int id)
        {
            var pkg = await _context.PatientPackages
                .FirstOrDefaultAsync(x => x.PatientPackageId == id && !x.IsDeleted);
            if (pkg == null) return NotFound();

            var invoice = await _context.Invoices
                .FirstOrDefaultAsync(x => x.PatientPackageId == id && !x.IsDeleted);

            if (invoice != null && invoice.PaidAmount > 0)
                return BadRequest("این پکیج پرداختی دارد. ابتدا از بخش حسابداری پرداختی‌ها را حذف کنید.");

            if (invoice != null) invoice.IsDeleted = true;
            pkg.IsDeleted = true;

            await _context.SaveChangesAsync();
            return Ok();
        }

        // ── تغییر مبلغ اعتبار (جایگزینی) + آپدیت فاکتور ──
        [HttpPost("{id}/add-credit")]
        public async Task<IActionResult> AddCredit(int id, [FromBody] decimal amount)
        {
            var pkg = await _context.PatientPackages
                .FirstOrDefaultAsync(x => x.PatientPackageId == id && !x.IsDeleted);
            if (pkg == null) return NotFound();

            var oldCredit = pkg.CreditAmount ?? 0;
            var diff = amount - oldCredit; // می‌تونه منفی باشه

            pkg.CreditAmount = amount; // جایگزینی (نه اضافه)

            if (pkg.Status == "COMPLETED" && amount > pkg.UsedCredit)
                pkg.Status = "ACTIVE";

            // آپدیت فاکتور مرتبط
            var invoice = await _context.Invoices
                .Include(x => x.InvoiceItems)
                .FirstOrDefaultAsync(x => x.PatientPackageId == id && !x.IsDeleted);

            if (invoice != null && diff != 0)
            {
                invoice.TotalAmount += diff;
                invoice.FinalAmount += diff;
                invoice.RemainingAmount += diff;

                var invItem = invoice.InvoiceItems?.FirstOrDefault();
                if (invItem != null)
                {
                    invItem.UnitPrice += diff;
                    invItem.TotalPrice += diff;
                }

                invoice.Status = invoice.RemainingAmount <= 0 ? "PAID"
                    : invoice.PaidAmount > 0 ? "PARTIAL"
                    : "PENDING";
            }

            await _context.SaveChangesAsync();
            return Ok(new { newCredit = pkg.CreditAmount });
        }

        // ── ویرایش پکیج + همگام‌سازی فاکتور (در یک تراکنش) ──
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdatePackage(int id, [FromBody] PatientPackageUpdateDto dto)
        {
            if (dto == null) return BadRequest("داده‌ای ارسال نشده است.");
            if (string.IsNullOrWhiteSpace(dto.Title)) return BadRequest("عنوان پکیج الزامی است.");
            if (dto.PaidAmount < 0) return BadRequest("مبلغ پکیج نمی‌تواند منفی باشد.");

            using var tx = await _context.Database.BeginTransactionAsync();

            var pkg = await _context.PatientPackages
                .Include(x => x.PackageTemplate)
                .FirstOrDefaultAsync(x => x.PatientPackageId == id && !x.IsDeleted);
            if (pkg == null) return NotFound();

            var isCredit = pkg.PackageTemplate?.PackageType == "CREDIT";

            // ── قوانین جلسات / اعتبار (نباید از مقدار مصرف‌شده کمتر شود) ──
            if (isCredit)
            {
                if (dto.CreditAmount == null || dto.CreditAmount <= 0)
                    return BadRequest("مبلغ اعتبار باید بزرگ‌تر از صفر باشد.");
                if (dto.CreditAmount < pkg.UsedCredit)
                    return BadRequest($"مبلغ اعتبار نمی‌تواند از مبلغ مصرف‌شده ({pkg.UsedCredit:N0} تومان) کمتر باشد.");
            }
            else
            {
                if (dto.TotalSessions == null || dto.TotalSessions <= 0)
                    return BadRequest("تعداد جلسات باید بزرگ‌تر از صفر باشد.");
                if (dto.TotalSessions < pkg.UsedSessions)
                    return BadRequest($"تعداد جلسات نمی‌تواند از {pkg.UsedSessions} جلسه‌ی استفاده‌شده کمتر باشد.");
            }

            var now = DateTime.Now;
            var newExpiry = dto.ExpiryDate.Date.AddDays(1).AddSeconds(-1); // پایان همان روز
            if (newExpiry.Date < pkg.PurchaseDate.Date)
                return BadRequest("تاریخ انقضا نمی‌تواند قبل از تاریخ خرید باشد.");

            // ── فاکتور مرتبط (با ستون PatientPackageId پیدا می‌شود) ──
            var invoice = await _context.Invoices
                .Include(x => x.InvoiceItems)
                .FirstOrDefaultAsync(x => x.PatientPackageId == id && !x.IsDeleted);
            if (invoice == null)
                return BadRequest("فاکتور مرتبط با این پکیج یافت نشد. ویرایش انجام نشد.");
            if (invoice.InvoiceItems == null || invoice.InvoiceItems.Count != 1)
                return BadRequest("ساختار فاکتور این پکیج غیرعادی است. ویرایش انجام نشد.");

            var paidSum = await _context.Payments
                .Where(p => p.InvoiceId == invoice.InvoiceId && !p.IsDeleted)
                .SumAsync(p => (decimal?)p.Amount) ?? 0m;

            var newFinal = dto.PaidAmount - invoice.DiscountAmount + invoice.TaxAmount;
            if (newFinal < paidSum)
                return BadRequest($"مبلغ جدید ({newFinal:N0} تومان) از مبلغ پرداخت‌شده‌ی این فاکتور ({paidSum:N0} تومان) کمتر است. ابتدا از بخش حسابداری پرداختی را اصلاح یا بازپرداخت کنید.");

            // ── اعمال تغییرات روی پکیج ──
            var title = dto.Title!.Trim();
            pkg.Title = title;
            pkg.Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim();
            pkg.ExpiryDate = newExpiry;
            pkg.PaidAmount = dto.PaidAmount;
            if (isCredit)
            {
                pkg.CreditAmount = dto.CreditAmount;
                pkg.TotalSessions = null;
            }
            else
            {
                pkg.TotalSessions = dto.TotalSessions;
                pkg.CreditAmount = null;
            }
            pkg.UpdatedAt = now;

            // وضعیت را بر اساس مقادیر جدید دوباره حساب کن (لغوشده دست‌نخورده)
            if (pkg.Status != "CANCELLED")
            {
                bool exhausted = (pkg.TotalSessions.HasValue && pkg.UsedSessions >= pkg.TotalSessions.Value)
                              || (pkg.CreditAmount.HasValue && pkg.UsedCredit >= pkg.CreditAmount.Value);
                pkg.Status = exhausted ? "COMPLETED"
                           : pkg.ExpiryDate < now ? "EXPIRED"
                           : "ACTIVE";
            }

            // ── همگام‌سازی فاکتور ──
            invoice.TotalAmount = dto.PaidAmount;
            invoice.FinalAmount = newFinal;
            invoice.PaidAmount = paidSum;
            invoice.RemainingAmount = newFinal - paidSum;
            invoice.Status = paidSum >= newFinal ? "PAID"
                           : paidSum > 0 ? "PARTIAL"
                           : "PENDING";
            invoice.Notes = $"PKG:{id} - {title}";
            invoice.UpdatedAt = now;

            var line = invoice.InvoiceItems.First();
            line.Description = title;
            line.UnitPrice = dto.PaidAmount;
            line.TotalPrice = dto.PaidAmount * line.Quantity - line.DiscountAmount;

            await _context.SaveChangesAsync();
            await tx.CommitAsync();

            return Ok(new { patientPackageId = pkg.PatientPackageId, status = pkg.Status, invoiceId = invoice.InvoiceId });
        }

        // ── چک انقضا ──
        [HttpPatch("check-expiry")]
        public async Task<IActionResult> CheckExpiry()
        {
            var expired = await _context.PatientPackages
                .Where(x => x.Status == "ACTIVE" && x.ExpiryDate < DateTime.Now && !x.IsDeleted)
                .ToListAsync();
            foreach (var p in expired) p.Status = "EXPIRED";
            await _context.SaveChangesAsync();
            return Ok(new { expiredCount = expired.Count });
        }


        // ── حذف یک جلسه استفاده ──
        [HttpDelete("{id}/usages/{usageId}")]
        public async Task<IActionResult> DeleteUsage(int id, int usageId)
        {
            var usage = await _context.PackageUsages
                .FirstOrDefaultAsync(x => x.PackageUsageId == usageId);
            if (usage == null) return NotFound();

            var pkg = await _context.PatientPackages.FindAsync(id);
            if (pkg == null) return NotFound();

            // حذف رزرو مرتبط (در صورت وجود)
            if (usage.ReservationId.HasValue)
            {
                var reservation = await _context.RoomReservations
                    .FirstOrDefaultAsync(x => x.ReservationId == usage.ReservationId.Value && !x.IsDeleted);
                if (reservation != null)
                    reservation.IsDeleted = true;
            }

            _context.PackageUsages.Remove(usage);

            if (pkg.UsedSessions > 0) pkg.UsedSessions -= 1;
            if (usage.CreditUsed.HasValue && pkg.UsedCredit >= usage.CreditUsed.Value)
                pkg.UsedCredit -= usage.CreditUsed.Value;

            if (pkg.Status == "COMPLETED") pkg.Status = "ACTIVE";

            await _context.SaveChangesAsync();
            return Ok();
        }
    }
}