using System.Text.Json;
using ApiSalonyar.Models;
using ApiSalonyar.Models.Corporate;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApiSalonyar.Controllers
{
    [Route("api/corporate/contracts")]
    [ApiController]
    public class CorporateContractWriteController : ControllerBase
    {
        private readonly ClinicDbContext _context;
        public CorporateContractWriteController(ClinicDbContext context) => _context = context;

        // عنوان نقش ادمین را دقیقاً مطابق جدول Security.Role بگذارید
        private const string AdminRoleTitle = "Admin";

        // ══════════════════════════════════════════════════════════
        // DTOها
        // ══════════════════════════════════════════════════════════

        public class ItemRequest
        {
            public int? ContractItemId { get; set; }      // null = آیتم جدید
            public string ItemType { get; set; } = null!;  // SERVICE | AMOUNT
            public string? Title { get; set; }

            // SERVICE
            public int? TreatmentId { get; set; }
            public int? Quantity { get; set; }             // تعداد جلسه
            public decimal? UnitPrice { get; set; }        // قیمت هر جلسه

            // AMOUNT
            public int? PersonCount { get; set; }          // تعداد نفر
            public decimal? AmountPerPerson { get; set; }  // اعتبار هر نفر
        }

        public class ContractWriteRequest
        {
            public int CompanyId { get; set; }
            public int BranchId { get; set; } = 1;
            public string? Title { get; set; }
            public DateTime StartDate { get; set; }
            public DateTime EndDate { get; set; }
            public decimal DiscountPercent { get; set; }
            public decimal DiscountAmount { get; set; }
            public string? Notes { get; set; }
            public string? Reason { get; set; }            // فقط برای ویرایش
            public int? UserId { get; set; }
            public List<ItemRequest> Items { get; set; } = new();
        }

        public class PaymentRequest
        {
            public int PaymentMethodId { get; set; }
            public decimal Amount { get; set; }
            public DateTime? PaidAt { get; set; }
            public string? ConfirmationCode { get; set; }
            public string? Notes { get; set; }
            public int? UserId { get; set; }
        }

        private class ItemSpec
        {
            public int? ExistingId;
            public string Type = "";
            public string? Title;
            public int? TreatmentId;
            public int? Quantity;
            public decimal? UnitPrice;
            public int? PersonCount;
            public decimal? AmountPerPerson;
            public decimal? CreditAmount;
            public decimal Total;
        }

        // ══════════════════════════════════════════════════════════
        // ثبت قرارداد + فاکتور
        // ══════════════════════════════════════════════════════════

        // POST: api/corporate/contracts
        [HttpPost]
        public async Task<ActionResult> Create([FromBody] ContractWriteRequest req)
        {
            var headerErr = ValidateHeader(req);
            if (headerErr != null) return BadRequest(headerErr);

            var companyOk = await _context.CorporateCompanies
                .AnyAsync(x => x.CompanyId == req.CompanyId && !x.IsDeleted && x.IsActive);
            if (!companyOk) return BadRequest("شرکت یافت نشد یا غیرفعال است.");

            var seen = new HashSet<int>();
            var specs = new List<ItemSpec>();
            for (int i = 0; i < req.Items.Count; i++)
            {
                var (spec, err) = await BuildSpecAsync(req.Items[i], i + 1, seen);
                if (err != null) return BadRequest(err);
                specs.Add(spec!);
            }

            var (total, discount, final, tErr) = Totals(specs, req.DiscountPercent, req.DiscountAmount);
            if (tErr != null) return BadRequest(tErr);

            var now = DateTime.Now;

            await using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                var countToday = await _context.CorporateContracts
                    .CountAsync(x => x.CreatedAt.Date == now.Date);

                var contract = new Contract
                {
                    CompanyId = req.CompanyId,
                    BranchId = req.BranchId,
                    ContractNumber = $"CTR-{now:yyyyMMdd}-{countToday + 1:D3}",
                    Title = req.Title?.Trim(),
                    StartDate = req.StartDate.Date,
                    EndDate = req.EndDate.Date,
                    TotalAmount = total,
                    DiscountPercent = req.DiscountPercent,
                    DiscountAmount = discount,
                    FinalAmount = final,
                    PaidAmount = 0,
                    RemainingAmount = final,
                    Status = CorpStatus.ContractActive,
                    Notes = req.Notes,
                    CreatedAt = now,
                    CreatedByUserId = req.UserId,
                    IsDeleted = false
                };

                foreach (var s in specs)
                {
                    var item = new ContractItem { AllocatedQuantity = 0, AllocatedAmount = 0 };
                    ApplySpec(item, s);
                    contract.Items.Add(item);
                }

                _context.CorporateContracts.Add(contract);
                await _context.SaveChangesAsync(); // ContractId ساخته می‌شود

                var invoice = new Invoice
                {
                    ContractId = contract.ContractId,
                    PatientId = null,
                    BranchId = req.BranchId,
                    InvoiceNumber = await NextInvoiceNumberAsync(now),
                    InvoiceDate = now,
                    Status = "PENDING",
                    TotalAmount = total,
                    DiscountPercent = req.DiscountPercent,
                    DiscountAmount = discount,
                    TaxPercent = 0,
                    TaxAmount = 0,
                    FinalAmount = final,
                    PaidAmount = 0,
                    RemainingAmount = final,
                    TipAmount = 0,
                    Notes = req.Notes,
                    CreatedAt = now,
                    IsDeleted = false
                };
                _context.Invoices.Add(invoice);
                await _context.SaveChangesAsync(); // InvoiceId ساخته می‌شود

                foreach (var it in ToInvoiceItems(specs))
                {
                    it.InvoiceId = invoice.InvoiceId;
                    _context.InvoiceItems.Add(it);
                }

                _context.CorporateActivityLogs.Add(new ActivityLog
                {
                    Action = CorpAction.ContractCreated,
                    ContractId = contract.ContractId,
                    DataJson = JsonSerializer.Serialize(new
                    {
                        contract.ContractNumber,
                        invoice.InvoiceNumber,
                        contract.FinalAmount,
                        ItemCount = specs.Count
                    }),
                    UserId = req.UserId,
                    CreatedAt = now
                });

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                return Ok(new
                {
                    contractId = contract.ContractId,
                    contractNumber = contract.ContractNumber,
                    invoiceId = invoice.InvoiceId,
                    invoiceNumber = invoice.InvoiceNumber,
                    totalAmount = total,
                    discountAmount = discount,
                    finalAmount = final
                });
            }
            catch (DbUpdateException)
            {
                await tx.RollbackAsync();
                return Conflict("ثبت قرارداد با خطا مواجه شد. لطفاً دوباره تلاش کنید.");
            }
        }

        // ══════════════════════════════════════════════════════════
        // ویرایش قرارداد + به‌روزرسانی فاکتور (فقط ادمین)
        // ══════════════════════════════════════════════════════════

        // PUT: api/corporate/contracts/5
        [HttpPut("{id}")]
        public async Task<ActionResult> Update(int id, [FromBody] ContractWriteRequest req)
        {
            if (!await IsAdminAsync(req.UserId))
                return StatusCode(403, "فقط ادمین می‌تواند قرارداد را ویرایش کند.");
            if (string.IsNullOrWhiteSpace(req.Reason))
                return BadRequest("دلیل ویرایش الزامی است.");

            var headerErr = ValidateHeader(req);
            if (headerErr != null) return BadRequest(headerErr);

            var contract = await _context.CorporateContracts
                .Include(c => c.Items)
                .FirstOrDefaultAsync(c => c.ContractId == id && !c.IsDeleted);
            if (contract == null) return NotFound("قرارداد یافت نشد.");
            if (contract.Status != CorpStatus.ContractActive)
                return BadRequest("فقط قرارداد فعال قابل ویرایش است.");

            // ── اعتبارسنجی آیتم‌ها ──
            var seen = new HashSet<int>();
            var specs = new List<ItemSpec>();
            for (int i = 0; i < req.Items.Count; i++)
            {
                var (spec, err) = await BuildSpecAsync(req.Items[i], i + 1, seen);
                if (err != null) return BadRequest(err);
                spec!.ExistingId = req.Items[i].ContractItemId;
                specs.Add(spec);
            }

            var keptIds = specs.Where(s => s.ExistingId.HasValue)
                               .Select(s => s.ExistingId!.Value)
                               .ToHashSet();

            // آیتم حذف‌شده نباید تخصیص داشته باشد
            var removed = contract.Items.Where(x => !keptIds.Contains(x.ContractItemId)).ToList();
            foreach (var old in removed)
            {
                if (old.AllocatedQuantity > 0 || old.AllocatedAmount > 0)
                    return BadRequest($"آیتم «{old.Title}» تخصیص داده شده و قابل حذف نیست.");
            }

            // آیتم‌های موجود: نوع ثابت، ظرفیت نباید از تخصیص کمتر شود
            foreach (var s in specs.Where(x => x.ExistingId.HasValue))
            {
                var ex = contract.Items.FirstOrDefault(x => x.ContractItemId == s.ExistingId);
                if (ex == null) return BadRequest("یکی از آیتم‌ها متعلق به این قرارداد نیست.");
                if (ex.ItemType != s.Type) return BadRequest($"نوع آیتم «{ex.Title}» قابل تغییر نیست.");

                if (s.Type == CorpStatus.ItemService)
                {
                    if (ex.TreatmentId != s.TreatmentId && ex.AllocatedQuantity > 0)
                        return BadRequest($"خدمت «{ex.Title}» تخصیص داده شده و قابل تغییر نیست.");
                    if (s.Quantity < ex.AllocatedQuantity)
                        return BadRequest($"«{ex.Title}»: حداقل تعداد مجاز {ex.AllocatedQuantity} جلسه است (قبلاً تخصیص داده شده).");
                }
                else
                {
                    if (s.CreditAmount < ex.AllocatedAmount)
                        return BadRequest($"«{ex.Title}»: حداقل اعتبار مجاز {ex.AllocatedAmount:N0} تومان است (قبلاً تخصیص داده شده).");
                }
            }

            var (total, discount, final, tErr) = Totals(specs, req.DiscountPercent, req.DiscountAmount);
            if (tErr != null) return BadRequest(tErr);

            var paid = contract.PaidAmount;
            if (final < paid)
                return BadRequest($"مبلغ نهایی ({final:N0}) نمی‌تواند کمتر از مبلغ پرداخت‌شده ({paid:N0}) باشد.");

            var now = DateTime.Now;

            await using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                // ── آیتم‌ها ──
                _context.CorporateContractItems.RemoveRange(removed);

                foreach (var s in specs)
                {
                    if (s.ExistingId.HasValue)
                    {
                        var ex = contract.Items.First(x => x.ContractItemId == s.ExistingId);
                        ApplySpec(ex, s);
                    }
                    else
                    {
                        var ni = new ContractItem { ContractId = id, AllocatedQuantity = 0, AllocatedAmount = 0 };
                        ApplySpec(ni, s);
                        _context.CorporateContractItems.Add(ni);
                    }
                }

                // ── سرآیند قرارداد ──
                contract.Title = req.Title?.Trim();
                contract.StartDate = req.StartDate.Date;
                contract.EndDate = req.EndDate.Date;
                contract.TotalAmount = total;
                contract.DiscountPercent = req.DiscountPercent;
                contract.DiscountAmount = discount;
                contract.FinalAmount = final;
                contract.RemainingAmount = final - paid;
                contract.Notes = req.Notes;
                contract.UpdatedAt = now;

                // ── فاکتور ──
                var invoice = await _context.Invoices
                    .FirstOrDefaultAsync(i => i.ContractId == id && !i.IsDeleted);

                if (invoice == null)
                {
                    // قراردادهای قدیمی‌تر از این مرحله فاکتور ندارند
                    invoice = new Invoice
                    {
                        ContractId = id,
                        PatientId = null,
                        BranchId = contract.BranchId,
                        InvoiceNumber = await NextInvoiceNumberAsync(now),
                        InvoiceDate = now,
                        TipAmount = 0,
                        TaxPercent = 0,
                        TaxAmount = 0,
                        CreatedAt = now,
                        IsDeleted = false
                    };
                    _context.Invoices.Add(invoice);
                }

                invoice.TotalAmount = total;
                invoice.DiscountPercent = req.DiscountPercent;
                invoice.DiscountAmount = discount;
                invoice.FinalAmount = final;
                invoice.PaidAmount = paid;
                invoice.RemainingAmount = final - paid;
                invoice.Status = paid >= final && final > 0 ? "PAID" : paid > 0 ? "PARTIAL" : "PENDING";
                invoice.Notes = req.Notes;
                invoice.UpdatedAt = now;

                await _context.SaveChangesAsync(); // InvoiceId برای قرار دادن آیتم‌ها

                var oldInvItems = await _context.InvoiceItems
                    .Where(x => x.InvoiceId == invoice.InvoiceId)
                    .ToListAsync();
                _context.InvoiceItems.RemoveRange(oldInvItems);

                foreach (var it in ToInvoiceItems(specs))
                {
                    it.InvoiceId = invoice.InvoiceId;
                    _context.InvoiceItems.Add(it);
                }

                _context.CorporateActivityLogs.Add(new ActivityLog
                {
                    Action = CorpAction.ContractUpdated,
                    ContractId = id,
                    Reason = req.Reason.Trim(),
                    DataJson = JsonSerializer.Serialize(new
                    {
                        TotalAmount = total,
                        FinalAmount = final,
                        ItemCount = specs.Count,
                        RemovedItems = removed.Count
                    }),
                    UserId = req.UserId,
                    CreatedAt = now
                });

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                return Ok(new
                {
                    contractId = id,
                    finalAmount = final,
                    remainingAmount = contract.RemainingAmount,
                    invoiceId = invoice.InvoiceId,
                    invoiceNumber = invoice.InvoiceNumber
                });
            }
            catch (DbUpdateConcurrencyException)
            {
                await tx.RollbackAsync();
                return Conflict("این قرارداد هم‌زمان تغییر کرده است. صفحه را تازه کنید.");
            }
        }

        // ══════════════════════════════════════════════════════════
        // پرداخت شرکت → Accounting.Payment + به‌روزرسانی فاکتور و قرارداد
        // ══════════════════════════════════════════════════════════

        // POST: api/corporate/contracts/5/payments
        [HttpPost("{id}/payments")]
        public async Task<ActionResult> AddPayment(int id, [FromBody] PaymentRequest req)
        {
            if (req.Amount <= 0)
                return BadRequest("مبلغ پرداخت باید بیشتر از صفر باشد.");

            var methodOk = await _context.PaymentMethods
                .AnyAsync(x => x.PaymentMethodId == req.PaymentMethodId && !x.IsDeleted);
            if (!methodOk)
                return BadRequest("روش پرداخت نامعتبر است.");

            await using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                // RowVersion قرارداد برای کنترل هم‌زمانی استفاده می‌شود
                var contract = await _context.CorporateContracts
                    .FirstOrDefaultAsync(c => c.ContractId == id && !c.IsDeleted);
                if (contract == null) return NotFound("قرارداد یافت نشد.");
                if (contract.Status == CorpStatus.ContractCancelled)
                    return BadRequest("قرارداد لغو شده است.");

                var invoice = await _context.Invoices
                    .FirstOrDefaultAsync(i => i.ContractId == id && !i.IsDeleted);
                if (invoice == null)
                    return BadRequest("فاکتور این قرارداد پیدا نشد. قرارداد را یک‌بار ویرایش کنید تا فاکتور ساخته شود.");

                var remaining = invoice.FinalAmount - invoice.PaidAmount;
                if (req.Amount > remaining)
                    return BadRequest($"مبلغ پرداخت از مانده فاکتور ({remaining:N0}) بیشتر است.");

                var now = DateTime.Now;

                _context.Payments.Add(new Payment
                {
                    InvoiceId = invoice.InvoiceId,
                    PaymentMethodId = req.PaymentMethodId,
                    Amount = req.Amount,
                    PaidAt = req.PaidAt ?? now,
                    ConfirmationCode = req.ConfirmationCode,
                    Notes = string.IsNullOrWhiteSpace(req.Notes) ? null : req.Notes.Trim(),
                    
                    IsDeleted = false
                });

                // ── فاکتور: منبع حقیقت ──
                invoice.PaidAmount += req.Amount;
                invoice.RemainingAmount = invoice.FinalAmount - invoice.PaidAmount;
                invoice.Status = invoice.PaidAmount >= invoice.FinalAmount && invoice.FinalAmount > 0 ? "PAID"
                               : invoice.PaidAmount > 0 ? "PARTIAL"
                               : "PENDING";
                invoice.UpdatedAt = now;

                // ── قرارداد: کپی از فاکتور ──
                contract.PaidAmount = invoice.PaidAmount;
                contract.RemainingAmount = invoice.RemainingAmount;
                contract.UpdatedAt = now;

                _context.CorporateActivityLogs.Add(new ActivityLog
                {
                    Action = CorpAction.ContractPaid,
                    ContractId = id,
                    DataJson = JsonSerializer.Serialize(new
                    {
                        req.Amount,
                        invoice.InvoiceNumber,
                        invoice.PaidAmount,
                        invoice.RemainingAmount,
                        invoice.Status
                    }),
                    UserId = req.UserId,
                    CreatedAt = now
                });

                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                return Ok(new
                {
                    contractId = id,
                    invoiceNumber = invoice.InvoiceNumber,
                    paidAmount = invoice.PaidAmount,
                    remainingAmount = invoice.RemainingAmount,
                    status = invoice.Status
                });
            }
            catch (DbUpdateConcurrencyException)
            {
                await tx.RollbackAsync();
                return Conflict("این قرارداد هم‌زمان تغییر کرده است. صفحه را تازه کنید.");
            }
        }

        // ══════════════════════════════════════════════════════════
        // کمکی‌ها
        // ══════════════════════════════════════════════════════════

        private async Task<bool> IsAdminAsync(int? userId)
        {
            if (!userId.HasValue) return false;
            return await _context.Users.AnyAsync(u =>
                u.UserId == userId.Value && u.Roles.Any(r => r.Title == AdminRoleTitle));
        }

        private static string? ValidateHeader(ContractWriteRequest r)
        {
            if (r.EndDate.Date < r.StartDate.Date)
                return "تاریخ پایان نباید قبل از تاریخ شروع باشد.";
            if (r.Items == null || r.Items.Count == 0)
                return "حداقل یک آیتم لازم است.";
            return null;
        }

        private async Task<(ItemSpec? spec, string? error)> BuildSpecAsync(
            ItemRequest r, int n, HashSet<int> seenTreatments)
        {
            if (r.ItemType == CorpStatus.ItemService)
            {
                if (!r.TreatmentId.HasValue)
                    return (null, $"آیتم {n}: خدمت انتخاب نشده است.");
                if (!r.Quantity.HasValue || r.Quantity.Value <= 0)
                    return (null, $"آیتم {n}: تعداد جلسه باید بیشتر از صفر باشد.");
                if (!r.UnitPrice.HasValue || r.UnitPrice.Value < 0)
                    return (null, $"آیتم {n}: قیمت هر جلسه نامعتبر است.");
                if (!seenTreatments.Add(r.TreatmentId.Value))
                    return (null, $"آیتم {n}: این خدمت دوبار در قرارداد آمده است.");

                var tr = await _context.Treatments
                    .FirstOrDefaultAsync(t => t.TreatmentId == r.TreatmentId.Value && !t.IsDeleted);
                if (tr == null) return (null, $"آیتم {n}: خدمت یافت نشد.");

                return (new ItemSpec
                {
                    Type = CorpStatus.ItemService,
                    Title = string.IsNullOrWhiteSpace(r.Title) ? tr.Title : r.Title.Trim(),
                    TreatmentId = r.TreatmentId,
                    Quantity = r.Quantity,
                    UnitPrice = r.UnitPrice,
                    Total = r.Quantity.Value * r.UnitPrice.Value
                }, null);
            }

            if (r.ItemType == CorpStatus.ItemAmount)
            {
                if (!r.PersonCount.HasValue || r.PersonCount.Value <= 0)
                    return (null, $"آیتم {n}: تعداد نفرات باید بیشتر از صفر باشد.");
                if (!r.AmountPerPerson.HasValue || r.AmountPerPerson.Value <= 0)
                    return (null, $"آیتم {n}: مبلغ اعتبار هر نفر باید بیشتر از صفر باشد.");

                var credit = r.PersonCount.Value * r.AmountPerPerson.Value;
                return (new ItemSpec
                {
                    Type = CorpStatus.ItemAmount,
                    Title = string.IsNullOrWhiteSpace(r.Title) ? "اعتبار مبلغی" : r.Title.Trim(),
                    PersonCount = r.PersonCount,
                    AmountPerPerson = r.AmountPerPerson,
                    CreditAmount = credit,
                    Total = credit   // فاکتور به همان مبلغ اعتبار صادر می‌شود
                }, null);
            }

            return (null, $"آیتم {n}: نوع آیتم نامعتبر است (SERVICE یا AMOUNT).");
        }

        private static (decimal total, decimal discount, decimal final, string? error) Totals(
            List<ItemSpec> specs, decimal pct, decimal amt)
        {
            var total = specs.Sum(s => s.Total);
            if (pct < 0 || pct > 100) return (0, 0, 0, "درصد تخفیف باید بین ۰ تا ۱۰۰ باشد.");
            if (amt < 0) return (0, 0, 0, "مبلغ تخفیف نمی‌تواند منفی باشد.");

            var discount = amt > 0 ? amt : Math.Round(total * pct / 100m, 2);
            if (discount > total) return (0, 0, 0, "مبلغ تخفیف بیشتر از مبلغ کل است.");

            return (total, discount, total - discount, null);
        }

        private static void ApplySpec(ContractItem ci, ItemSpec s)
        {
            ci.ItemType = s.Type;
            ci.Title = s.Title;
            ci.TreatmentId = s.TreatmentId;
            ci.Quantity = s.Quantity;
            ci.UnitPrice = s.UnitPrice;
            ci.PersonCount = s.PersonCount;
            ci.AmountPerPerson = s.AmountPerPerson;
            ci.CreditAmount = s.CreditAmount;
            ci.TotalPrice = s.Total;
        }

        private static List<InvoiceItem> ToInvoiceItems(List<ItemSpec> specs) =>
            specs.Select(s => new InvoiceItem
            {
                TreatmentId = s.TreatmentId,
                Description = s.Title ?? "",
                Quantity = s.Type == CorpStatus.ItemService ? s.Quantity!.Value : s.PersonCount!.Value,
                UnitPrice = s.Type == CorpStatus.ItemService ? s.UnitPrice!.Value : s.AmountPerPerson!.Value,
                DiscountPercent = 0,
                DiscountAmount = 0,
                TotalPrice = s.Total
            }).ToList();

        private async Task<string> NextInvoiceNumberAsync(DateTime now)
        {
            var count = await _context.Invoices.CountAsync(x => x.InvoiceDate.Date == now.Date);
            return $"INV-{now:yyyyMMdd}-{count + 1:D3}";
        }
    }
}