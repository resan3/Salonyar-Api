using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Text.Json;
using ApiSalonyar.Models;
using ApiSalonyar.Models.Corporate;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApiSalonyar.Controllers
{
    [Route("api/corporate/members/import")]
    [ApiController]
    public class CorporateMemberImportController : ControllerBase
    {
        private readonly ClinicDbContext _context;
        public CorporateMemberImportController(ClinicDbContext context) => _context = context;

        private const string CodeAlphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
        private const int MaxRows = 2000;
        private static readonly Regex MobileRegex = new(@"^09\d{9}$", RegexOptions.Compiled);

        // ══════════════════════════════════════════════════════════
        // DTOها
        // ══════════════════════════════════════════════════════════

        public class PreviewRow
        {
            public int RowNumber { get; set; }
            public string FirstName { get; set; } = "";
            public string LastName { get; set; } = "";
            public string Mobile { get; set; } = "";
            public string? Notes { get; set; }
            public string? Error { get; set; }
        }

        public class CommitRow
        {
            public string FirstName { get; set; } = "";
            public string LastName { get; set; } = "";
            public string Mobile { get; set; } = "";
            public string? Notes { get; set; }
        }

        public class CommitRequest
        {
            public int CompanyId { get; set; }
            public List<CommitRow> Rows { get; set; } = new();
            public int? UserId { get; set; }
        }

        // ══════════════════════════════════════════════════════════
        // قالب نمونه
        // ══════════════════════════════════════════════════════════

        // GET: api/corporate/members/import/template
        [HttpGet("template")]
        public IActionResult Template()
        {
            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Members");

            string[] headers = { "نام", "نام خانوادگی", "موبایل", "یادداشت" };
            for (int i = 0; i < headers.Length; i++)
                ws.Cell(1, i + 1).Value = headers[i];
            ws.Row(1).Style.Font.Bold = true;

            ws.Cell(2, 1).Value = "علی";
            ws.Cell(2, 2).Value = "احمدی";
            ws.Cell(2, 3).Value = "09121234567";
            ws.Cell(2, 4).Value = "بخش فروش";

            ws.Column(3).Style.NumberFormat.Format = "@"; // موبایل به‌صورت متن (صفر اول حفظ شود)
            ws.Columns().AdjustToContents();

            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            return File(ms.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                "corporate-members-template.xlsx");
        }

        // ══════════════════════════════════════════════════════════
        // پیش‌نمایش: خواندن فایل و اعتبارسنجی بدون ذخیره
        // ══════════════════════════════════════════════════════════

        // POST: api/corporate/members/import/preview  (multipart: file, companyId)
        [HttpPost("preview")]
        public async Task<ActionResult> Preview([FromForm] IFormFile file, [FromForm] int companyId)
        {
            if (file == null || file.Length == 0)
                return BadRequest("فایلی انتخاب نشده است.");
            if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
                return BadRequest("فقط فایل xlsx پشتیبانی می‌شود.");
            if (file.Length > 5 * 1024 * 1024)
                return BadRequest("حجم فایل بیشتر از ۵ مگابایت است.");

            var companyExists = await _context.CorporateCompanies
                .AnyAsync(x => x.CompanyId == companyId && !x.IsDeleted && x.IsActive);
            if (!companyExists)
                return BadRequest("شرکت یافت نشد یا غیرفعال است.");

            List<PreviewRow> rows;
            try { rows = ReadRows(file); }
            catch { return BadRequest("فایل اکسل قابل خواندن نیست."); }

            if (rows.Count == 0)
                return BadRequest("هیچ ردیفی در فایل پیدا نشد (ردیف اول باید سرستون باشد).");
            if (rows.Count > MaxRows)
                return BadRequest($"حداکثر {MaxRows} ردیف در هر فایل مجاز است.");

            var existingMobiles = (await _context.CorporateMembers
                .Where(m => m.CompanyId == companyId && !m.IsDeleted)
                .Select(m => m.Mobile)
                .ToListAsync()).ToHashSet();

            var seenInFile = new HashSet<string>();
            foreach (var row in rows)
            {
                if (string.IsNullOrWhiteSpace(row.FirstName) || string.IsNullOrWhiteSpace(row.LastName))
                    row.Error = "نام یا نام خانوادگی خالی است.";
                else if (!MobileRegex.IsMatch(row.Mobile))
                    row.Error = "موبایل نامعتبر است (مثال: 09121234567).";
                else if (existingMobiles.Contains(row.Mobile))
                    row.Error = "این موبایل قبلاً در این شرکت ثبت شده است.";
                else if (!seenInFile.Add(row.Mobile))
                    row.Error = "این موبایل در خود فایل تکراری است.";
            }

            var validCount = rows.Count(r => r.Error == null);
            return Ok(new
            {
                total = rows.Count,
                valid = validCount,
                invalid = rows.Count - validCount,
                rows
            });
        }

        // ══════════════════════════════════════════════════════════
        // ثبت: فقط در صورت معتبر بودن همه ردیف‌ها، در یک تراکنش
        // ══════════════════════════════════════════════════════════

        // POST: api/corporate/members/import/commit
        [HttpPost("commit")]
        public async Task<ActionResult> Commit([FromBody] CommitRequest req)
        {
            if (req.Rows == null || req.Rows.Count == 0)
                return BadRequest("ردیفی برای ثبت وجود ندارد.");
            if (req.Rows.Count > MaxRows)
                return BadRequest($"حداکثر {MaxRows} ردیف در هر ثبت مجاز است.");

            var companyExists = await _context.CorporateCompanies
                .AnyAsync(x => x.CompanyId == req.CompanyId && !x.IsDeleted && x.IsActive);
            if (!companyExists)
                return BadRequest("شرکت یافت نشد یا غیرفعال است.");

            var existingMobiles = (await _context.CorporateMembers
                .Where(m => m.CompanyId == req.CompanyId && !m.IsDeleted)
                .Select(m => m.Mobile)
                .ToListAsync()).ToHashSet();

            // اعتبارسنجی مجدد در سرور
            var seen = new HashSet<string>();
            for (int i = 0; i < req.Rows.Count; i++)
            {
                var r = req.Rows[i];
                r.Mobile = NormalizeMobile(r.Mobile) ?? r.Mobile;
                r.FirstName = (r.FirstName ?? "").Trim();
                r.LastName = (r.LastName ?? "").Trim();

                string? err = null;
                if (r.FirstName == "" || r.LastName == "") err = "نام یا نام خانوادگی خالی است.";
                else if (!MobileRegex.IsMatch(r.Mobile)) err = "موبایل نامعتبر است.";
                else if (existingMobiles.Contains(r.Mobile)) err = "موبایل قبلاً در این شرکت ثبت شده است.";
                else if (!seen.Add(r.Mobile)) err = "موبایل در درخواست تکراری است.";

                if (err != null)
                    return BadRequest($"ردیف {i + 1}: {err} ثبت هیچ فردی انجام نشد.");
            }

            await using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                var now = DateTime.Now;
                var batchCodes = new HashSet<string>();

                foreach (var r in req.Rows)
                {
                    var code = await GenerateUniqueAccessCodeAsync(batchCodes);
                    batchCodes.Add(code);

                    _context.CorporateMembers.Add(new Member
                    {
                        CompanyId = req.CompanyId,
                        FirstName = r.FirstName,
                        LastName = r.LastName,
                        Mobile = r.Mobile,
                        AccessCode = code,
                        IsActive = true,
                        Notes = string.IsNullOrWhiteSpace(r.Notes) ? null : r.Notes.Trim(),
                        IsDeleted = false,
                        CreatedAt = now,
                        CreatedByUserId = req.UserId
                    });
                }

                await _context.SaveChangesAsync();

                _context.CorporateActivityLogs.Add(new ActivityLog
                {
                    Action = "MEMBERS_IMPORTED",
                    DataJson = JsonSerializer.Serialize(new { req.CompanyId, Count = req.Rows.Count }),
                    UserId = req.UserId,
                    CreatedAt = now
                });
                await _context.SaveChangesAsync();

                await tx.CommitAsync();
                return Ok(new { inserted = req.Rows.Count });
            }
            catch (DbUpdateException)
            {
                await tx.RollbackAsync();
                return Conflict("ثبت گروهی با خطا مواجه شد (احتمالاً موبایل تکراری هم‌زمان). لطفاً دوباره تلاش کنید.");
            }
        }

        // ══════════════════════════════════════════════════════════
        // کمکی‌ها
        // ══════════════════════════════════════════════════════════

        private static List<PreviewRow> ReadRows(IFormFile file)
        {
            var result = new List<PreviewRow>();
            using var stream = file.OpenReadStream();
            using var wb = new XLWorkbook(stream);
            var ws = wb.Worksheets.First();
            var lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;

            for (int r = 2; r <= lastRow; r++)
            {
                var first = CellText(ws.Cell(r, 1));
                var last = CellText(ws.Cell(r, 2));
                var rawMobile = CellText(ws.Cell(r, 3));
                var notes = CellText(ws.Cell(r, 4));

                // ردیف کاملاً خالی را نادیده بگیر
                if (first == "" && last == "" && rawMobile == "" && notes == "")
                    continue;

                result.Add(new PreviewRow
                {
                    RowNumber = r,
                    FirstName = first,
                    LastName = last,
                    Mobile = NormalizeMobile(rawMobile) ?? rawMobile,
                    Notes = notes == "" ? null : notes
                });
            }
            return result;
        }

        private static string CellText(IXLCell cell)
        {
            var s = cell.GetString().Trim();
            return ToLatinDigits(s);
        }

        // ۰-۹ فارسی/عربی به لاتین + حذف فاصله و خط تیره
        private static string ToLatinDigits(string s)
        {
            var sb = new StringBuilder(s.Length);
            foreach (var ch in s)
            {
                if (ch >= '۰' && ch <= '۹') sb.Append((char)('0' + (ch - '۰')));
                else if (ch >= '٠' && ch <= '٩') sb.Append((char)('0' + (ch - '٠')));
                else sb.Append(ch);
            }
            return sb.ToString();
        }

        // تبدیل به فرمت ۰۹xxxxxxxxx؛ اگر اکسل صفر اول را حذف کرده باشد، اصلاح می‌شود
        private static string? NormalizeMobile(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var digits = new string(ToLatinDigits(raw).Where(char.IsDigit).ToArray());
            if (digits.Length == 10 && digits.StartsWith("9")) digits = "0" + digits;
            if (digits.StartsWith("98") && digits.Length == 12) digits = "0" + digits.Substring(2);
            return digits;
        }

        private async Task<string> GenerateUniqueAccessCodeAsync(HashSet<string> batchCodes)
        {
            for (int attempt = 0; attempt < 20; attempt++)
            {
                var sb = new StringBuilder(8);
                for (int i = 0; i < 8; i++)
                    sb.Append(CodeAlphabet[RandomNumberGenerator.GetInt32(CodeAlphabet.Length)]);
                var code = sb.ToString();

                if (batchCodes.Contains(code)) continue;
                if (!await _context.CorporateMembers.AnyAsync(x => x.AccessCode == code))
                    return code;
            }
            throw new InvalidOperationException("ساخت کد اختصاصی ناموفق بود.");
        }
    }
}