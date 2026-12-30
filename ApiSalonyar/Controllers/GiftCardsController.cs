using ApiSalonyar.Models;
using ApiSalonyar.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApiSalonyar.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class GiftCardsController : ControllerBase
    {
        private readonly ClinicDbContext _context;
        private readonly IConfiguration _config;
        private readonly BranchContext _branch;
        private readonly ILogger<GiftCardsController> _log;
        private readonly string _uploadPath;

        public GiftCardsController(
            ClinicDbContext context,
            IConfiguration config,
            BranchContext branch,
            ILogger<GiftCardsController> log)
        {
            _context = context;
            _config = config;
            _branch = branch;
            _log = log;
            _uploadPath = config["UploadPath"] ?? "D:\\ClinicUploads";
        }

        // ── DTO ها ──
        public class GiftCardItemInput
        {
            public int? TreatmentId { get; set; }
            public string? Title { get; set; }
            public int? Quantity { get; set; }
            public decimal? UnitPrice { get; set; }
        }

        public class GiftCardRequest
        {
            public int? BranchId { get; set; }
            public int? SenderPatientId { get; set; }
            public string? SenderName { get; set; }
            public string? SenderMobile { get; set; }
            public int? RecipientPatientId { get; set; }
            public string? RecipientName { get; set; }
            public string? RecipientMobile { get; set; }
            public string? CardType { get; set; }
            public string? UsageMode { get; set; }
            public decimal? Amount { get; set; }
            public string? Title { get; set; }
            public string? Subtitle { get; set; }
            public string? Message { get; set; }
            public string? MusicUrl { get; set; }
            public string? CustomTexts { get; set; }
            public DateTime? ExpiresAt { get; set; }
            public string? Notes { get; set; }
            public int? CreatedByUserId { get; set; }
            public List<GiftCardItemInput>? Items { get; set; }
            // پرداخت هنگام ثبت کارت هدیه (فاکتور فروش کارت)
            public bool? IsPaid { get; set; }
            public int? PaymentMethodId { get; set; }
            public string? PaymentCode { get; set; }
        }

        public class RedeemRequest
        {
            public decimal? Amount { get; set; }
            public List<int>? ItemIds { get; set; }
            public int? PatientId { get; set; }
            public int? ReservationId { get; set; }
            public int? VisitId { get; set; }
            public string? Note { get; set; }
        }

        public class SendSmsRequest
        {
            public string? Body { get; set; }
            public int? UserId { get; set; }
        }

        private static bool IsCredit(GiftCard c) =>
            string.Equals(c.CardType, "CREDIT", StringComparison.OrdinalIgnoreCase);

        private static decimal Remaining(GiftCard c) =>
            c.RemainingAmount ?? c.Amount ?? 0m;

        private static string ComputeStatus(GiftCard c, DateTime now)
        {
            bool allItemsUsed = !IsCredit(c) && c.Items.Count > 0 && c.Items.All(i => i.IsUsed);
            bool creditEmpty = IsCredit(c) && Remaining(c) <= 0;
            if (c.UsedAt != null || allItemsUsed || creditEmpty) return "USED";
            if (c.ExpiresAt.HasValue && c.ExpiresAt.Value < now) return "EXPIRED";
            if (c.ViewedAt != null) return "VIEWED";
            if (c.SentAt != null) return "SENT";
            return "CREATED";
        }

        private static object ToAdminDto(GiftCard c, DateTime now, Invoice? invoice = null) => new
        {
            c.GiftCardId,
            c.BranchId,
            c.Code,
            c.SenderPatientId,
            c.SenderName,
            c.SenderMobile,
            c.RecipientPatientId,
            c.RecipientName,
            c.RecipientMobile,
            c.CardType,
            c.Title,
            c.Subtitle,
            c.Message,
            c.MusicUrl,
            c.CustomTexts,
            c.Amount,
            c.RemainingAmount,
            c.UsageMode,
            c.ExpiresAt,
            c.SentAt,
            c.ViewedAt,
            c.ViewCount,
            c.UsedAt,
            c.UsedCount,
            c.CreatedByUserId,
            c.Notes,
            c.CreatedAt,
            Status = ComputeStatus(c, now),
            Invoice = invoice == null ? null : new
            {
                invoice.InvoiceId,
                invoice.InvoiceNumber,
                invoice.TotalAmount,
                invoice.DiscountAmount,
                invoice.FinalAmount,
                invoice.PaidAmount,
                invoice.RemainingAmount,
                invoice.Status,
                invoice.Notes,
                invoice.InvoiceDate
            },
            Items = c.Items
                .OrderBy(i => i.GiftCardItemId)
                .Select(i => new
                {
                    i.GiftCardItemId,
                    i.TreatmentId,
                    i.Title,
                    i.Quantity,
                    i.UnitPrice,
                    i.IsUsed,
                    i.UsedAt
                }),
            Usages = c.Usages
                .OrderByDescending(u => u.CreatedAt)
                .Select(u => new
                {
                    u.GiftCardUsageId,
                    u.GiftCardItemId,
                    u.Amount,
                    u.ReservationId,
                    u.VisitId,
                    u.PatientId,
                    u.Note,
                    u.CreatedAt
                })
        };

        private static object ToPublicDto(GiftCard c, DateTime now) => new
        {
            c.Code,
            c.SenderName,
            c.RecipientName,
            c.CardType,
            c.Title,
            c.Subtitle,
            c.Message,
            c.MusicUrl,
            c.CustomTexts,
            c.Amount,
            c.RemainingAmount,
            c.UsageMode,
            c.ExpiresAt,
            c.SentAt,
            c.ViewedAt,
            c.UsedAt,
            c.CreatedAt,
            Status = ComputeStatus(c, now),
            Items = c.Items
                .OrderBy(i => i.GiftCardItemId)
                .Select(i => new
                {
                    i.Title,
                    i.Quantity,
                    i.UnitPrice,
                    i.IsUsed
                })
        };

        private IQueryable<GiftCard> FullQuery() =>
            _context.GiftCards
                .Include(c => c.Items)
                .Include(c => c.Usages);

        // ── فاکتور فروش کارت هدیه ─────────────────────────────────────
        // هر کارت هدیه هنگام ثبت یک فاکتور فروش (به نام فرستنده/خریدار) دارد.
        // اتصال فاکتور به کارت از طریق Notes با الگوی «GIFT:{Code} - ...» انجام می‌شود.
        private const string GiftInvoicePrefix = "GIFT:";

        private static string Trunc(string? s, int max) =>
            string.IsNullOrEmpty(s) ? "" : (s.Length <= max ? s : s.Substring(0, max));

        private static string GiftInvoiceNotes(GiftCard card) =>
            Trunc($"{GiftInvoicePrefix}{card.Code} - کارت هدیه {card.CardType} از {card.SenderName} برای {card.RecipientName}", 500);

        private static string? ExtractGiftCode(string? notes)
        {
            if (string.IsNullOrWhiteSpace(notes)) return null;
            var s = notes.Trim();
            if (!s.StartsWith(GiftInvoicePrefix, StringComparison.OrdinalIgnoreCase)) return null;
            var rest = s.Substring(GiftInvoicePrefix.Length);
            var idx = rest.IndexOf(' ');
            var code = idx >= 0 ? rest.Substring(0, idx) : rest;
            return code.Trim().ToUpperInvariant();
        }

        private IQueryable<Invoice> GiftInvoicesQuery() =>
            _context.Invoices
                .Include(i => i.InvoiceItems)
                .Where(i => !i.IsDeleted && i.Notes != null && i.Notes.StartsWith(GiftInvoicePrefix));

        private async Task<Invoice?> FindGiftInvoiceAsync(string code)
        {
            var prefix = GiftInvoicePrefix + code + " ";
            return await GiftInvoicesQuery()
                .Where(i => i.Notes!.StartsWith(prefix))
                .OrderByDescending(i => i.InvoiceId)
                .FirstOrDefaultAsync();
        }

        private async Task<Dictionary<string, Invoice>> GetGiftInvoiceMapAsync(IEnumerable<string> codes)
        {
            var set = new HashSet<string>(codes.Where(c => !string.IsNullOrWhiteSpace(c)), StringComparer.OrdinalIgnoreCase);
            var map = new Dictionary<string, Invoice>(StringComparer.OrdinalIgnoreCase);
            if (set.Count == 0) return map;
            var invoices = await GiftInvoicesQuery().OrderByDescending(i => i.InvoiceId).ToListAsync();
            foreach (var inv in invoices)
            {
                var code = ExtractGiftCode(inv.Notes);
                if (code != null && set.Contains(code) && !map.ContainsKey(code))
                    map[code] = inv;
            }
            return map;
        }

        private async Task<string> NextGiftInvoiceNumberAsync(DateTime now)
        {
            var prefix = $"GIFT-{now:yyyyMMdd}-";
            var count = await _context.Invoices.CountAsync(x => x.InvoiceNumber.StartsWith(prefix));
            string number;
            do
            {
                count++;
                number = prefix + count.ToString("D3");
            } while (await _context.Invoices.AnyAsync(x => x.InvoiceNumber == number));
            return number;
        }

        private static List<InvoiceItem> BuildGiftInvoiceItems(GiftCard card, IEnumerable<GiftCardItem> items, out decimal total)
        {
            var list = new List<InvoiceItem>();
            if (IsCredit(card))
            {
                var amount = card.Amount ?? 0m;
                list.Add(new InvoiceItem
                {
                    Description = Trunc($"کارت هدیه اعتباری {card.Code} — {card.RecipientName}", 200),
                    Quantity = 1,
                    UnitPrice = amount,
                    DiscountPercent = 0,
                    DiscountAmount = 0,
                    TotalPrice = amount,
                    Notes = Trunc(GiftInvoicePrefix + card.Code, 200)
                });
                total = amount;
                return list;
            }

            foreach (var it in items)
            {
                var qty = it.Quantity > 0 ? it.Quantity : 1;
                var unit = it.UnitPrice ?? 0m;
                list.Add(new InvoiceItem
                {
                    TreatmentId = it.TreatmentId,
                    Description = Trunc($"کارت هدیه {card.Code} — {it.Title}", 200),
                    Quantity = qty,
                    UnitPrice = unit,
                    DiscountPercent = 0,
                    DiscountAmount = 0,
                    TotalPrice = unit * qty,
                    Notes = Trunc(GiftInvoicePrefix + card.Code, 200)
                });
            }
            total = list.Sum(x => x.TotalPrice);
            return list;
        }

        private async Task<(string? Error, PaymentMethod? Method)> ValidateGiftPaymentAsync(GiftCardRequest req)
        {
            if (req.IsPaid != true) return (null, null);
            if (!req.PaymentMethodId.HasValue || req.PaymentMethodId.Value <= 0)
                return ("روش پرداخت را انتخاب کنید.", null);
            var pm = await _context.PaymentMethods.FirstOrDefaultAsync(x => x.PaymentMethodId == req.PaymentMethodId.Value && !x.IsDeleted);
            if (pm == null) return ("روش پرداخت انتخاب‌شده معتبر نیست.", null);
            var code = (req.PaymentCode ?? "").Trim();
            if (code.Length > 100) return ("کد پرداخت حداکثر ۱۰۰ کاراکتر است.", pm);
            if (pm.RequiresCode && code == "")
                return ((string.IsNullOrWhiteSpace(pm.CodeLabel) ? "کد پرداخت" : pm.CodeLabel!) + " الزامی است.", pm);
            if (code != "")
            {
                var codePattern = "کد: " + code;
                var dup = await _context.Payments.AnyAsync(p =>
                    !p.IsDeleted &&
                    p.PaymentMethodId == pm.PaymentMethodId &&
                    (p.ConfirmationCode == code || (p.Notes != null && p.Notes.Contains(codePattern))));
                if (dup) return ("این کد پرداخت قبلاً برای همین روش پرداخت ثبت شده است.", pm);
            }
            return (null, pm);
        }

        private void ReplaceGiftInvoiceItems(Invoice invoice, List<InvoiceItem> newItems, decimal newTotal)
        {
            var old = invoice.InvoiceItems?.ToList() ?? new List<InvoiceItem>();
            if (old.Count > 0)
            {
                _context.InvoiceItems.RemoveRange(old);
                invoice.InvoiceItems!.Clear();
            }
            foreach (var it in newItems)
            {
                it.InvoiceId = invoice.InvoiceId;
                _context.InvoiceItems.Add(it);
                invoice.InvoiceItems!.Add(it);
            }
            invoice.TotalAmount = newTotal;
            invoice.DiscountPercent = 0;
            invoice.DiscountAmount = 0;
            invoice.TaxPercent = 0;
            invoice.TaxAmount = 0;
            invoice.FinalAmount = newTotal;
            invoice.RemainingAmount = Math.Max(0, newTotal - invoice.PaidAmount);
            invoice.Status = invoice.PaidAmount >= newTotal && newTotal > 0 ? "PAID"
                           : invoice.PaidAmount > 0 ? "PARTIAL"
                           : "PENDING";
            invoice.UpdatedAt = DateTime.Now;
        }

        // GET: api/GiftCards?search=&status=&patientId=
        [HttpGet]
        public async Task<ActionResult> GetGiftCards(
            [FromQuery] string? search,
            [FromQuery] string? status,
            [FromQuery] int? patientId)
        {
            var query = FullQuery().Where(c => !c.IsDeleted);

            if (patientId.HasValue)
                query = query.Where(c =>
                    c.RecipientPatientId == patientId.Value || c.SenderPatientId == patientId.Value);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim();
                query = query.Where(c =>
                    c.Code.Contains(s) ||
                    c.SenderName.Contains(s) ||
                    c.RecipientName.Contains(s) ||
                    (c.SenderMobile != null && c.SenderMobile.Contains(s)) ||
                    (c.RecipientMobile != null && c.RecipientMobile.Contains(s)));
            }

            var now = DateTime.Now;
            var list = await query
                .OrderByDescending(c => c.CreatedAt)
                .ThenByDescending(c => c.GiftCardId)
                .ToListAsync();

            IEnumerable<GiftCard> filtered = list;
            if (!string.IsNullOrWhiteSpace(status))
            {
                var st = status.Trim().ToUpperInvariant();
                filtered = list.Where(c => ComputeStatus(c, now) == st);
            }

            var invMap = await GetGiftInvoiceMapAsync(list.Select(c => c.Code));
            return Ok(filtered.Select(c => ToAdminDto(c, now, invMap.TryGetValue(c.Code, out var inv) ? inv : null)));
        }

        // GET: api/GiftCards/5
        [HttpGet("{id:int}")]
        public async Task<ActionResult> GetGiftCard(int id)
        {
            var card = await FullQuery().FirstOrDefaultAsync(c => c.GiftCardId == id && !c.IsDeleted);
            if (card == null) return NotFound();
            var inv = await FindGiftInvoiceAsync(card.Code);
            return Ok(ToAdminDto(card, DateTime.Now, inv));
        }

        // GET: api/GiftCards/by-patient/5
        [HttpGet("by-patient/{patientId:int}")]
        public async Task<ActionResult> GetByPatient(int patientId)
        {
            var now = DateTime.Now;
            var list = await FullQuery()
                .Where(c => !c.IsDeleted &&
                    (c.RecipientPatientId == patientId || c.SenderPatientId == patientId))
                .OrderByDescending(c => c.CreatedAt)
                .ToListAsync();
            var invMap = await GetGiftInvoiceMapAsync(list.Select(c => c.Code));
            return Ok(list.Select(c => ToAdminDto(c, now, invMap.TryGetValue(c.Code, out var inv) ? inv : null)));
        }

        // GET: api/GiftCards/public/GC-XXXX-XXXX
        // بدون نیاز به ورود — صفحه عمومی مشاهده هدیه. زمان مشاهده ثبت می‌شود.
        [HttpGet("public/{code}")]
        public async Task<ActionResult> GetPublicGiftCard(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return NotFound();
            var normalized = code.Trim().ToUpperInvariant();

            // اول در شعبه جاری (پیش‌فرض شعبه ۱)
            GiftCard? card = null;
            try
            {
                card = await _context.GiftCards
                    .Include(c => c.Items)
                    .FirstOrDefaultAsync(c => !c.IsDeleted && c.Code.ToUpper() == normalized);
            }
            catch (Exception ex)
            {
                // مثلاً اگر جدول کارت هدیه در این شعبه ساخته نشده باشد
                _log.LogWarning(ex, "Gift card lookup failed for branch {branchId}", _branch.BranchId);
            }

            if (card != null)
                return await RecordGiftView(_context, card, normalized, DateTime.Now);

            // اگر پیدا نشد، در بقیه شعبه‌ها هم جستجو کن (لینک عمومی روی یک دامنه است)
            var branches = BranchContext.GetAvailable(_config);
            foreach (var b in branches)
            {
                if (b.Id == _branch.BranchId) continue;
                if (!BranchContext.IsBranchConfigured(_config, b.Id)) continue;
                try
                {
                    var cs = BranchContext.GetConnectionString(_config, b.Id);
                    var options = new DbContextOptionsBuilder<ClinicDbContext>().UseSqlServer(cs).Options;
                    using var ctx = new ClinicDbContext(options);

                    card = await ctx.GiftCards
                        .Include(c => c.Items)
                        .FirstOrDefaultAsync(c => !c.IsDeleted && c.Code.ToUpper() == normalized);

                    if (card != null)
                        return await RecordGiftView(ctx, card, normalized, DateTime.Now);
                }
                catch (Exception ex)
                {
                    // خطای یک شعبه نباید جلوی بقیه را بگیرد
                    _log.LogWarning(ex, "Gift card lookup failed for branch {branchId}", b.Id);
                }
            }

            return NotFound(new { message = "کارت هدیه‌ای با این کد پیدا نشد." });
        }

        private async Task<ActionResult> RecordGiftView(ClinicDbContext ctx, GiftCard card, string normalized, DateTime now)
        {
            if (card.ViewedAt == null) card.ViewedAt = now;
            card.ViewCount += 1;
            await ctx.SaveChangesAsync();

            // ToPublicDto از _context استفاده نمی‌کند؛ فقط اطلاعات خود کارت
            return Ok(ToPublicDto(card, now));
        }

        // POST: api/GiftCards/upload-music
        // آپلود فایل موسیقی کارت هدیه (برای الگوها و کارت‌ها)
        [HttpPost("upload-music")]
        [RequestSizeLimit(20 * 1024 * 1024)]
        public async Task<ActionResult> UploadMusic(IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest("فایلی انتخاب نشده.");
            if (file.Length > 15 * 1024 * 1024)
                return BadRequest("حجم فایل موسیقی حداکثر ۱۵ مگابایت است.");

            var allowed = new[] { ".mp3", ".m4a", ".ogg", ".wav", ".aac" };
            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!allowed.Contains(ext))
                return BadRequest("فقط فایل‌های صوتی (mp3، m4a، ogg، wav) مجاز هستند.");

            try
            {
                var dir = Path.Combine(_uploadPath, "gift-music");
                Directory.CreateDirectory(dir);
                var fileName = $"gift_{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid().ToString("N")[..8]}{ext}";
                var filePath = Path.Combine(dir, fileName);
                using (var stream = new FileStream(filePath, FileMode.Create))
                    await file.CopyToAsync(stream);
                return Ok(new { url = $"/uploads/gift-music/{fileName}" });
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Gift music upload failed");
                return BadRequest("ذخیره فایل موسیقی ممکن نشد: " + ex.Message);
            }
        }

        private string GenerateCode()
        {
            const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            for (int attempt = 0; attempt < 20; attempt++)
            {
                var bytes = new byte[8];
                System.Security.Cryptography.RandomNumberGenerator.Fill(bytes);
                var part = new string(bytes.Select(b => chars[b % chars.Length]).ToArray());
                var code = $"GC-{part[..4]}-{part[4..]}";
                if (!_context.GiftCards.Any(c => c.Code == code))
                    return code;
            }
            return $"GC-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
        }

        private async Task<string?> BuildItems(CardHolder holder, GiftCard card, List<GiftCardItemInput>? items)
        {
            if (card.CardType == "SERVICE")
            {
                if (items == null || items.Count == 0)
                    return "برای کارت هدیه خدماتی باید حداقل یک خدمت انتخاب شود.";

                foreach (var input in items)
                {
                    Treatment? treatment = null;
                    if (input.TreatmentId.HasValue)
                        treatment = await _context.Treatments.FirstOrDefaultAsync(t => t.TreatmentId == input.TreatmentId.Value);

                    var title = !string.IsNullOrWhiteSpace(input.Title)
                        ? input.Title.Trim()
                        : treatment?.Title;
                    if (string.IsNullOrWhiteSpace(title))
                        return "عنوان خدمت مشخص نیست.";

                    holder.Items.Add(new GiftCardItem
                    {
                        TreatmentId = input.TreatmentId,
                        Title = title.Length > 300 ? title[..300] : title,
                        Quantity = input.Quantity.HasValue && input.Quantity.Value > 0 ? input.Quantity.Value : 1,
                        UnitPrice = input.UnitPrice ?? treatment?.Price,
                        IsUsed = false
                    });
                }
            }
            return null;
        }

        // نگهدارنده موقت آیتم‌ها قبل از اتصال به کارت
        private class CardHolder
        {
            public List<GiftCardItem> Items { get; } = new();
        }

        // POST: api/GiftCards
        [HttpPost]
        public async Task<ActionResult> CreateGiftCard(GiftCardRequest req)
        {
            ModelState.Clear();

            var cardType = (req.CardType ?? "SERVICE").Trim().ToUpperInvariant();
            if (cardType != "SERVICE" && cardType != "CREDIT")
                return BadRequest("نوع کارت هدیه نامعتبر است.");

            var usageMode = (req.UsageMode ?? "SINGLE").Trim().ToUpperInvariant();
            if (usageMode != "SINGLE" && usageMode != "MULTI")
                return BadRequest("نحوه استفاده نامعتبر است.");

            // فرستنده
            string senderName = (req.SenderName ?? "").Trim();
            string? senderMobile = string.IsNullOrWhiteSpace(req.SenderMobile) ? null : req.SenderMobile.Trim();
            if (req.SenderPatientId.HasValue)
            {
                var p = await _context.Patients.FirstOrDefaultAsync(x => x.PatientId == req.SenderPatientId.Value && !x.IsDeleted);
                if (p == null) return BadRequest("فرستنده انتخاب‌شده یافت نشد.");
                if (senderName == "") senderName = $"{p.FirstName} {p.LastName}".Trim();
                if (senderMobile == null) senderMobile = p.Mobile;
            }
            if (senderName == "")
                return BadRequest("نام فرستنده را وارد کنید.");

            // گیرنده
            string recipientName = (req.RecipientName ?? "").Trim();
            string? recipientMobile = string.IsNullOrWhiteSpace(req.RecipientMobile) ? null : req.RecipientMobile.Trim();
            if (req.RecipientPatientId.HasValue)
            {
                var p = await _context.Patients.FirstOrDefaultAsync(x => x.PatientId == req.RecipientPatientId.Value && !x.IsDeleted);
                if (p == null) return BadRequest("گیرنده انتخاب‌شده یافت نشد.");
                if (recipientName == "") recipientName = $"{p.FirstName} {p.LastName}".Trim();
                if (recipientMobile == null) recipientMobile = p.Mobile;
            }
            if (recipientName == "")
                return BadRequest("نام گیرنده را وارد کنید.");

            // اعتبارسنجی پرداخت (در صورت «پرداخت شده» بودن)
            var payCheck = await ValidateGiftPaymentAsync(req);
            if (payCheck.Error != null) return BadRequest(payCheck.Error);
            var payMethod = payCheck.Method;

            var now = DateTime.Now;
            var card = new GiftCard
            {
                BranchId = req.BranchId.HasValue && req.BranchId.Value > 0 ? req.BranchId.Value : 1,
                Code = GenerateCode(),
                SenderPatientId = req.SenderPatientId,
                SenderName = senderName.Length > 200 ? senderName[..200] : senderName,
                SenderMobile = senderMobile,
                RecipientPatientId = req.RecipientPatientId,
                RecipientName = recipientName.Length > 200 ? recipientName[..200] : recipientName,
                RecipientMobile = recipientMobile,
                CardType = cardType,
                UsageMode = usageMode,
                Title = string.IsNullOrWhiteSpace(req.Title) ? null : Trunc(req.Title.Trim(), 200),
                Subtitle = string.IsNullOrWhiteSpace(req.Subtitle) ? null : Trunc(req.Subtitle.Trim(), 400),
                Message = string.IsNullOrWhiteSpace(req.Message) ? null : req.Message.Trim(),
                MusicUrl = string.IsNullOrWhiteSpace(req.MusicUrl) ? null : Trunc(req.MusicUrl.Trim(), 500),
                CustomTexts = string.IsNullOrWhiteSpace(req.CustomTexts) ? null : Trunc(req.CustomTexts.Trim(), 8000),
                ExpiresAt = req.ExpiresAt,
                Notes = string.IsNullOrWhiteSpace(req.Notes) ? null : req.Notes.Trim(),
                CreatedByUserId = req.CreatedByUserId,
                CreatedAt = now,
                IsDeleted = false
            };

            if (cardType == "CREDIT")
            {
                if (!req.Amount.HasValue || req.Amount.Value <= 0)
                    return BadRequest("مبلغ اعتبار کارت هدیه باید بزرگ‌تر از صفر باشد.");
                card.Amount = req.Amount.Value;
                card.RemainingAmount = req.Amount.Value;
            }
            else
            {
                var holder = new CardHolder();
                var err = await BuildItems(holder, card, req.Items);
                if (err != null) return BadRequest(err);
                foreach (var it in holder.Items)
                {
                    it.GiftCard = card;
                    card.Items.Add(it);
                    _context.GiftCardItems.Add(it);
                }
            }

            // ── صدور فاکتور فروش کارت هدیه (به نام فرستنده/خریدار) ──
            var invoiceItems = BuildGiftInvoiceItems(card, card.Items.Distinct().ToList(), out var invTotal);
            bool paidNow = req.IsPaid == true && invTotal > 0;
            var invoice = new Invoice
            {
                BranchId = card.BranchId,
                PatientId = card.SenderPatientId ?? card.RecipientPatientId,
                InvoiceNumber = await NextGiftInvoiceNumberAsync(now),
                InvoiceDate = now,
                TotalAmount = invTotal,
                DiscountPercent = 0,
                DiscountAmount = 0,
                TaxPercent = 0,
                TaxAmount = 0,
                FinalAmount = invTotal,
                PaidAmount = paidNow ? invTotal : 0,
                RemainingAmount = paidNow ? 0 : invTotal,
                Status = paidNow ? "PAID" : "PENDING",
                Notes = GiftInvoiceNotes(card),
                CreatedByUserId = req.CreatedByUserId,
                CreatedAt = now,
                IsDeleted = false,
                InvoiceItems = invoiceItems
            };
            if (paidNow && payMethod != null)
            {
                var payCode = (req.PaymentCode ?? "").Trim();
                invoice.Payments!.Add(new Payment
                {
                    PaymentMethodId = payMethod.PaymentMethodId,
                    Amount = invTotal,
                    ConfirmationCode = payCode == "" ? null : payCode,
                    PaidAt = now,
                    CollectedByUserId = req.CreatedByUserId,
                    Notes = Trunc($"فروش کارت هدیه {card.Code}" + (payCode != "" ? $" — کد: {payCode}" : ""), 300),
                    IsDeleted = false,
                    CreatedAt = now
                });
            }
            _context.Invoices.Add(invoice);

            _context.GiftCards.Add(card);
            await _context.SaveChangesAsync();

            var saved = await FullQuery().FirstAsync(c => c.GiftCardId == card.GiftCardId);
            var savedInv = await FindGiftInvoiceAsync(saved.Code);
            return Ok(ToAdminDto(saved, DateTime.Now, savedInv));
        }

        // PUT: api/GiftCards/5
        [HttpPut("{id:int}")]
        public async Task<ActionResult> UpdateGiftCard(int id, GiftCardRequest req)
        {
            ModelState.Clear();
            var card = await FullQuery().FirstOrDefaultAsync(c => c.GiftCardId == id && !c.IsDeleted);
            if (card == null) return NotFound();

            bool started = card.UsedCount > 0 || card.UsedAt != null || card.Usages.Count > 0 || card.Items.Any(i => i.IsUsed);

            // فیلدهای همیشه قابل ویرایش
            if (req.SenderPatientId.HasValue) card.SenderPatientId = req.SenderPatientId;
            else if (req.SenderName != null) card.SenderPatientId = null;
            if (req.RecipientPatientId.HasValue) card.RecipientPatientId = req.RecipientPatientId;
            else if (req.RecipientName != null) card.RecipientPatientId = null;
            if (req.SenderName != null) card.SenderName = req.SenderName.Trim();
            if (req.SenderMobile != null) card.SenderMobile = string.IsNullOrWhiteSpace(req.SenderMobile) ? null : req.SenderMobile.Trim();
            if (req.RecipientName != null) card.RecipientName = req.RecipientName.Trim();
            if (req.RecipientMobile != null) card.RecipientMobile = string.IsNullOrWhiteSpace(req.RecipientMobile) ? null : req.RecipientMobile.Trim();
            if (req.Message != null) card.Message = string.IsNullOrWhiteSpace(req.Message) ? null : req.Message.Trim();
            if (req.Title != null) card.Title = string.IsNullOrWhiteSpace(req.Title) ? null : Trunc(req.Title.Trim(), 200);
            if (req.Subtitle != null) card.Subtitle = string.IsNullOrWhiteSpace(req.Subtitle) ? null : Trunc(req.Subtitle.Trim(), 400);
            if (req.MusicUrl != null) card.MusicUrl = string.IsNullOrWhiteSpace(req.MusicUrl) ? null : Trunc(req.MusicUrl.Trim(), 500);
            if (req.CustomTexts != null) card.CustomTexts = string.IsNullOrWhiteSpace(req.CustomTexts) ? null : Trunc(req.CustomTexts.Trim(), 8000);
            if (req.Notes != null) card.Notes = string.IsNullOrWhiteSpace(req.Notes) ? null : req.Notes.Trim();
            card.ExpiresAt = req.ExpiresAt;
            if (req.SenderName != null && card.SenderName == "") return BadRequest("نام فرستنده را وارد کنید.");
            if (req.RecipientName != null && card.RecipientName == "") return BadRequest("نام گیرنده را وارد کنید.");

            if (!started)
            {
                var usageMode = req.UsageMode == null
                    ? card.UsageMode
                    : req.UsageMode.Trim().ToUpperInvariant();
                if (usageMode != "SINGLE" && usageMode != "MULTI")
                    return BadRequest("نحوه استفاده نامعتبر است.");
                card.UsageMode = usageMode;

                var cardType = req.CardType == null
                    ? card.CardType
                    : req.CardType.Trim().ToUpperInvariant();
                if (cardType != "SERVICE" && cardType != "CREDIT")
                    return BadRequest("نوع کارت هدیه نامعتبر است.");

                if (cardType == "CREDIT")
                {
                    var amount = req.Amount ?? card.Amount;
                    if (!amount.HasValue || amount.Value <= 0)
                        return BadRequest("مبلغ اعتبار کارت هدیه باید بزرگ‌تر از صفر باشد.");
                    card.CardType = "CREDIT";
                    card.Amount = amount.Value;
                    card.RemainingAmount = amount.Value;
                    if (card.Items.Count > 0)
                    {
                        _context.GiftCardItems.RemoveRange(card.Items);
                        card.Items.Clear();
                    }
                }
                else
                {
                    if (req.Items != null || card.CardType != "SERVICE")
                    {
                        var holder = new CardHolder();
                        var err = await BuildItems(holder, card, req.Items);
                        if (err != null) return BadRequest(err);
                        if (card.Items.Count > 0)
                        {
                            _context.GiftCardItems.RemoveRange(card.Items);
                            card.Items.Clear();
                        }
                        foreach (var it in holder.Items)
                        {
                            it.GiftCardId = card.GiftCardId;
                            _context.GiftCardItems.Add(it);
                            card.Items.Add(it);
                        }
                    }
                    card.CardType = "SERVICE";
                    card.Amount = null;
                    card.RemainingAmount = null;
                }
            }

            // همگام‌سازی فاکتور فروش با تغییرات کارت (فقط تا قبل از اولین استفاده)
            if (!started)
            {
                var inv = await FindGiftInvoiceAsync(card.Code);
                if (inv != null)
                {
                    var newItems = BuildGiftInvoiceItems(card, card.Items.Distinct().ToList(), out var newTotal);
                    if (inv.PaidAmount > newTotal)
                        return BadRequest($"مبلغ جدید کارت ({newTotal:N0} تومان) از مبلغ پرداخت‌شده فاکتور ({inv.PaidAmount:N0} تومان) کمتر است و قابل ذخیره نیست.");
                    ReplaceGiftInvoiceItems(inv, newItems, newTotal);
                    inv.Notes = GiftInvoiceNotes(card);
                }
            }

            await _context.SaveChangesAsync();

            var saved = await FullQuery().FirstAsync(c => c.GiftCardId == id);
            var savedInv = await FindGiftInvoiceAsync(card.Code);
            return Ok(ToAdminDto(saved, DateTime.Now, savedInv));
        }

        // DELETE: api/GiftCards/5  (حذف نرم)
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteGiftCard(int id)
        {
            var card = await _context.GiftCards.FirstOrDefaultAsync(c => c.GiftCardId == id && !c.IsDeleted);
            if (card == null) return NotFound();

            // فاکتور فروشِ پرداخت‌نشده همراه کارت حذف (نرم) می‌شود؛ اگر پرداختی دارد باقی می‌ماند
            var inv = await FindGiftInvoiceAsync(card.Code);
            if (inv != null && inv.PaidAmount <= 0)
            {
                var hasPayments = await _context.Payments.AnyAsync(p => p.InvoiceId == inv.InvoiceId && !p.IsDeleted);
                if (!hasPayments)
                {
                    inv.IsDeleted = true;
                    inv.UpdatedAt = DateTime.Now;
                }
            }

            card.IsDeleted = true;
            await _context.SaveChangesAsync();
            return NoContent();
        }

        // POST: api/GiftCards/5/send-sms
        // ارسال لینک کارت هدیه با پیامک (متن پیامک را فرانت‌اند می‌سازد و شامل لینک است)
        [HttpPost("{id:int}/send-sms")]
        public async Task<ActionResult> SendSms(int id, SendSmsRequest req, [FromServices] ApiSalonyar.Controllers.Sms.ISmsService sms)
        {
            ModelState.Clear();
            req ??= new SendSmsRequest();
            var card = await FullQuery().FirstOrDefaultAsync(c => c.GiftCardId == id && !c.IsDeleted);
            if (card == null) return NotFound();
            if (string.IsNullOrWhiteSpace(card.RecipientMobile))
                return BadRequest("شماره موبایل گیرنده ثبت نشده است.");
            if (string.IsNullOrWhiteSpace(req.Body))
                return BadRequest("متن پیامک خالی است.");

            try
            {
                var status = await sms.SendSingleAsync(card.BranchId, card.RecipientMobile, req.Body.Trim(), req.UserId ?? 0, "GIFT_CARD");
                if (status != "SENT")
                    return BadRequest("ارسال پیامک ناموفق بود.");
                if (card.SentAt == null)
                {
                    card.SentAt = DateTime.Now;
                    await _context.SaveChangesAsync();
                }
                var invDto = await FindGiftInvoiceAsync(card.Code);
                return Ok(ToAdminDto(card, DateTime.Now, invDto));
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }

        // POST: api/GiftCards/5/mark-sent
        [HttpPost("{id:int}/mark-sent")]
        public async Task<ActionResult> MarkSent(int id)
        {
            var card = await FullQuery().FirstOrDefaultAsync(c => c.GiftCardId == id && !c.IsDeleted);
            if (card == null) return NotFound();
            if (card.SentAt == null)
            {
                card.SentAt = DateTime.Now;
                await _context.SaveChangesAsync();
            }
            var invDto = await FindGiftInvoiceAsync(card.Code);
            return Ok(ToAdminDto(card, DateTime.Now, invDto));
        }

        // POST: api/GiftCards/5/redeem
        // مصرف کارت هدیه هنگام رزرو یا مراجعه
        [HttpPost("{id:int}/redeem")]
        public async Task<ActionResult> Redeem(int id, RedeemRequest req)
        {
            ModelState.Clear();
            var card = await _context.GiftCards
                .Include(c => c.Items)
                .Include(c => c.Usages)
                .FirstOrDefaultAsync(c => c.GiftCardId == id && !c.IsDeleted);
            if (card == null) return NotFound();

            var now = DateTime.Now;
            if (ComputeStatus(card, now) == "USED")
                return BadRequest("این کارت هدیه قبلاً به طور کامل استفاده شده است.");
            if (card.ExpiresAt.HasValue && card.ExpiresAt.Value < now)
                return BadRequest("اعتبار کارت هدیه به پایان رسیده است.");
            if (card.UsageMode == "SINGLE" && card.UsedCount > 0)
                return BadRequest("این کارت هدیه یکبارمصرف است و قبلاً استفاده شده است.");

            var note = string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim();
            if (note != null && note.Length > 500) note = note[..500];

            if (IsCredit(card))
            {
                var remaining = Remaining(card);
                if (remaining <= 0)
                    return BadRequest("اعتبار این کارت هدیه تمام شده است.");

                decimal amount;
                if (card.UsageMode == "SINGLE")
                {
                    amount = remaining;
                    card.UsedAt = now;
                }
                else
                {
                    if (!req.Amount.HasValue || req.Amount.Value <= 0)
                        return BadRequest("مبلغ استفاده را وارد کنید.");
                    amount = req.Amount.Value;
                    if (amount > remaining)
                        return BadRequest($"مبلغ استفاده بیشتر از اعتبار باقی‌مانده ({remaining:N0} تومان) است.");
                    if (amount >= remaining) card.UsedAt = now;
                }

                card.RemainingAmount = remaining - amount;
                if (card.RemainingAmount <= 0) { card.RemainingAmount = 0; card.UsedAt = now; }
                card.UsedCount += 1;

                _context.GiftCardUsages.Add(new GiftCardUsage
                {
                    GiftCardId = card.GiftCardId,
                    Amount = amount,
                    PatientId = req.PatientId ?? card.RecipientPatientId,
                    ReservationId = req.ReservationId,
                    VisitId = req.VisitId,
                    Note = note,
                    CreatedAt = now
                });
            }
            else
            {
                var available = card.Items.Where(i => !i.IsUsed).OrderBy(i => i.GiftCardItemId).ToList();
                if (available.Count == 0)
                    return BadRequest("خدمتی برای استفاده باقی نمانده است.");

                List<GiftCardItem> toUse;
                if (card.UsageMode == "SINGLE")
                {
                    // یکبارمصرف: همه‌ی خدمات کارت در یک نوبت مصرف می‌شوند
                    toUse = available;
                    card.UsedAt = now;
                }
                else
                {
                    var ids = (req.ItemIds ?? new List<int>()).Distinct().ToList();
                    if (ids.Count == 0)
                        return BadRequest("لطفاً خدمت مورد استفاده را انتخاب کنید.");
                    var invalid = ids.Where(x => available.All(a => a.GiftCardItemId != x)).ToList();
                    if (invalid.Count > 0)
                        return BadRequest("خدمت انتخاب‌شده معتبر یا قابل استفاده نیست.");
                    toUse = available.Where(a => ids.Contains(a.GiftCardItemId)).ToList();
                }

                foreach (var item in toUse)
                {
                    item.IsUsed = true;
                    item.UsedAt = now;
                    _context.GiftCardUsages.Add(new GiftCardUsage
                    {
                        GiftCardId = card.GiftCardId,
                        GiftCardItemId = item.GiftCardItemId,
                        Amount = null,
                        PatientId = req.PatientId ?? card.RecipientPatientId,
                        ReservationId = req.ReservationId,
                        VisitId = req.VisitId,
                        Note = note,
                        CreatedAt = now
                    });
                }

                card.UsedCount += 1;
                if (card.Items.All(i => i.IsUsed)) card.UsedAt = now;
            }

            await _context.SaveChangesAsync();

            var saved = await FullQuery().FirstAsync(c => c.GiftCardId == id);
            var savedInv = await FindGiftInvoiceAsync(saved.Code);
            return Ok(ToAdminDto(saved, DateTime.Now, savedInv));
        }
    }
}
