using ApiSalonyar.Models;
using ApiSalonyar.Models.Corporate;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApiSalonyar.Controllers
{
    [Route("api/corporate/reports")]
    [ApiController]
    public class CorporateReportsController : ControllerBase
    {
        private readonly ClinicDbContext _context;
        public CorporateReportsController(ClinicDbContext context) => _context = context;

        // ══════════════════════════════════════════════════════════
        // DTO گزارش افراد
        // ══════════════════════════════════════════════════════════

        public class MemberReportRow
        {
            public int MemberId { get; set; }
            public string FirstName { get; set; } = null!;
            public string LastName { get; set; } = null!;
            public string Mobile { get; set; } = null!;
            public string AccessCode { get; set; } = null!;
            public string? CompanyName { get; set; }
            public bool IsActive { get; set; }
            public List<string> ContractNumbers { get; set; } = new();

            public int ServiceTotal { get; set; }
            public int ServiceUsed { get; set; }
            public int ServiceUnused { get; set; }
            public int ServiceExpired { get; set; }
            public int ServiceVoid { get; set; }

            public decimal AmountGranted { get; set; }
            public decimal AmountRemaining { get; set; }
        }

        // ══════════════════════════════════════════════════════════
        // گزارش قرارداد
        // ══════════════════════════════════════════════════════════

        // GET: api/corporate/reports/contracts/5
        [HttpGet("contracts/{id}")]
        public async Task<ActionResult> ContractReport(int id)
        {
            var today = DateTime.Today;

            var contract = await _context.CorporateContracts
                .Where(c => c.ContractId == id && !c.IsDeleted)
                .Select(c => new
                {
                    c.ContractId,
                    c.ContractNumber,
                    c.Title,
                    c.StartDate,
                    c.EndDate,
                    c.Status,
                    c.TotalAmount,
                    c.DiscountAmount,
                    c.FinalAmount,
                    c.PaidAmount,
                    c.RemainingAmount,
                    CompanyName = c.Company != null ? c.Company.Name : null
                })
                .FirstOrDefaultAsync();
            if (contract == null) return NotFound("قرارداد یافت نشد.");

            var items = await _context.CorporateContractItems
                .Where(i => i.ContractId == id)
                .Select(i => new
                {
                    i.ContractItemId,
                    i.ItemType,
                    Title = i.Title ?? (i.Treatment != null ? i.Treatment.Title : null),
                    i.Quantity,
                    i.AllocatedQuantity,
                    i.UnitPrice,
                    i.CreditAmount,
                    i.AllocatedAmount,
                    i.TotalPrice
                })
                .ToListAsync();

            // داده‌های سطری فقط با ستون‌های لازم خوانده می‌شوند
            var serviceRows = await _context.CorporateServiceCredits
                .Where(s => s.ContractId == id)
                .Select(s => new { s.ContractItemId, s.MemberId, s.Status, s.ExpiryDate })
                .ToListAsync();

            var amountRows = await _context.CorporateAmountCredits
                .Where(a => a.ContractId == id)
                .Select(a => new { a.ContractItemId, a.MemberId, a.Amount, a.UsedAmount, a.Status, a.ExpiryDate })
                .ToListAsync();

            // ── خدمات ──
            var serviceItems = items
                .Where(i => i.ItemType == CorpStatus.ItemService)
                .Select(item =>
                {
                    var rows = serviceRows.Where(r => r.ContractItemId == item.ContractItemId).ToList();
                    int quantity = item.Quantity ?? 0;
                    int used = rows.Count(r => r.Status == CorpStatus.ServiceUsed);
                    int voided = rows.Count(r => r.Status == CorpStatus.ServiceVoid);
                    int expired = rows.Count(r => IsServiceExpired(r.Status, r.ExpiryDate, today));
                    int unused = rows.Count(r => r.Status == CorpStatus.ServiceUnused && r.ExpiryDate >= today);

                    return new
                    {
                        item.ContractItemId,
                        item.Title,
                        Quantity = quantity,
                        Allocated = item.AllocatedQuantity,
                        Used = used,
                        Unused = unused,
                        Expired = expired,
                        Voided = voided,
                        UsagePercent = quantity > 0 ? Math.Round(used * 100m / quantity, 1) : 0m,
                        // ردیف‌های غیرباطل باید با AllocatedQuantity برابر باشند
                        IsConsistent = (rows.Count - voided) == item.AllocatedQuantity,
                        TotalPrice = item.TotalPrice
                    };
                })
                .ToList();

            // ── مبلغی ──
            var amountItems = items
                .Where(i => i.ItemType == CorpStatus.ItemAmount)
                .Select(item =>
                {
                    var rows = amountRows.Where(r => r.ContractItemId == item.ContractItemId).ToList();
                    decimal granted = rows.Sum(r => r.Amount);
                    decimal used = rows.Sum(r => r.UsedAmount);
                    decimal activeRemaining = rows
                        .Where(r => r.Status == CorpStatus.AmountActive && r.ExpiryDate >= today)
                        .Sum(r => r.Amount - r.UsedAmount);
                    decimal expiredRemaining = rows
                        .Where(r => IsAmountExpired(r.Status, r.ExpiryDate, today))
                        .Sum(r => r.Amount - r.UsedAmount);
                    decimal voidedRemaining = rows
                        .Where(r => r.Status == CorpStatus.AmountVoid)
                        .Sum(r => r.Amount - r.UsedAmount);

                    return new
                    {
                        item.ContractItemId,
                        item.Title,
                        CreditCapacity = item.CreditAmount ?? 0m,
                        AllocatedAmount = item.AllocatedAmount,
                        Granted = granted,
                        Used = used,
                        ActiveRemaining = activeRemaining,
                        ExpiredRemaining = expiredRemaining,
                        VoidedRemaining = voidedRemaining,
                        UsagePercent = granted > 0 ? Math.Round(used * 100m / granted, 1) : 0m,
                        // ظرفیت تخصیص‌یافته = کل اعطا شده منهای باقیمانده باطل‌شده
                        IsConsistent = (granted - voidedRemaining) == item.AllocatedAmount,
                        TotalPrice = item.TotalPrice
                    };
                })
                .ToList();

            var memberCount = serviceRows.Select(r => r.MemberId)
                .Concat(amountRows.Select(r => r.MemberId))
                .Distinct()
                .Count();

            var svcTotalQty = serviceItems.Sum(x => x.Quantity);
            var svcTotalUsed = serviceItems.Sum(x => x.Used);

            var amtTotalGranted = amountItems.Sum(x => x.Granted);
            var amtTotalUsed = amountItems.Sum(x => x.Used);

            return Ok(new
            {
                contract,
                summary = new
                {
                    MemberCount = memberCount,
                    FinalAmount = contract.FinalAmount,
                    PaidAmount = contract.PaidAmount,
                    RemainingAmount = contract.RemainingAmount,
                },
                services = new
                {
                    Totals = new
                    {
                        Quantity = svcTotalQty,
                        Allocated = serviceItems.Sum(x => x.Allocated),
                        Used = svcTotalUsed,
                        Unused = serviceItems.Sum(x => x.Unused),
                        Expired = serviceItems.Sum(x => x.Expired),
                        Voided = serviceItems.Sum(x => x.Voided),
                        UsagePercent = svcTotalQty > 0 ? Math.Round(svcTotalUsed * 100m / svcTotalQty, 1) : 0m
                    },
                    Items = serviceItems
                },
                amounts = new
                {
                    Totals = new
                    {
                        Granted = amtTotalGranted,
                        Used = amtTotalUsed,
                        ActiveRemaining = amountItems.Sum(x => x.ActiveRemaining),
                        ExpiredRemaining = amountItems.Sum(x => x.ExpiredRemaining),
                        VoidedRemaining = amountItems.Sum(x => x.VoidedRemaining),
                        UsagePercent = amtTotalGranted > 0 ? Math.Round(amtTotalUsed * 100m / amtTotalGranted, 1) : 0m
                    },
                    Items = amountItems
                }
            });
        }

        // ══════════════════════════════════════════════════════════
        // گزارش افراد
        // ══════════════════════════════════════════════════════════

        // GET: api/corporate/reports/members?companyId=1&contractId=2&q=0912&serviceStatus=UNUSED&page=1&pageSize=50
        [HttpGet("members")]
        public async Task<ActionResult> MembersReport(
            [FromQuery] int? companyId,
            [FromQuery] int? contractId,
            [FromQuery] string? q,
            [FromQuery] string? serviceStatus,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 50)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 200);

            var query = BuildMemberQuery(companyId, contractId, q, serviceStatus);
            var total = await query.CountAsync();

            var rows = await ProjectMemberRows(
                    query.OrderBy(m => m.LastName).ThenBy(m => m.FirstName))
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            await FillContractNumbersAsync(rows);

            return Ok(new { total, page, pageSize, items = rows });
        }

        // GET: api/corporate/reports/members/export?companyId=1&contractId=2
        // خروجی Excel با همان فیلترهای گزارش افراد (حداکثر ۵۰۰۰ ردیف)
        [HttpGet("members/export")]
        public async Task<IActionResult> ExportMembers(
            [FromQuery] int? companyId,
            [FromQuery] int? contractId,
            [FromQuery] string? q,
            [FromQuery] string? serviceStatus)
        {
            var query = BuildMemberQuery(companyId, contractId, q, serviceStatus)
                .OrderBy(m => m.LastName).ThenBy(m => m.FirstName);

            var rows = await ProjectMemberRows(query).Take(5000).ToListAsync();
            await FillContractNumbersAsync(rows);

            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Members");

            string[] headers =
            {
                "نام", "نام خانوادگی", "موبایل", "کد اختصاصی", "شرکت", "قراردادها",
                "خدمات کل", "استفاده‌شده", "باقی‌مانده", "منقضی", "باطل‌شده",
                "اعتبار مبلغی کل", "مانده مبلغی", "فعال"
            };
            for (int c = 0; c < headers.Length; c++)
                ws.Cell(1, c + 1).Value = headers[c];
            ws.Row(1).Style.Font.Bold = true;

            int r = 2;
            foreach (var m in rows)
            {
                ws.Cell(r, 1).Value = m.FirstName;
                ws.Cell(r, 2).Value = m.LastName;
                ws.Cell(r, 3).Value = m.Mobile;
                ws.Cell(r, 4).Value = m.AccessCode;
                ws.Cell(r, 5).Value = m.CompanyName ?? "";
                ws.Cell(r, 6).Value = string.Join("، ", m.ContractNumbers);
                ws.Cell(r, 7).Value = m.ServiceTotal;
                ws.Cell(r, 8).Value = m.ServiceUsed;
                ws.Cell(r, 9).Value = m.ServiceUnused;
                ws.Cell(r, 10).Value = m.ServiceExpired;
                ws.Cell(r, 11).Value = m.ServiceVoid;
                ws.Cell(r, 12).Value = m.AmountGranted;
                ws.Cell(r, 13).Value = m.AmountRemaining;
                ws.Cell(r, 14).Value = m.IsActive ? "بله" : "خیر";
                r++;
            }

            ws.Columns().AdjustToContents();

            using var ms = new MemoryStream();
            wb.SaveAs(ms);

            return File(
                ms.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"corporate-members-{DateTime.Now:yyyyMMdd-HHmm}.xlsx");
        }

        // ══════════════════════════════════════════════════════════
        // کمکی‌ها
        // ══════════════════════════════════════════════════════════

        private IQueryable<Member> BuildMemberQuery(int? companyId, int? contractId, string? q, string? serviceStatus)
        {
            var query = _context.CorporateMembers.Where(m => !m.IsDeleted);

            if (companyId.HasValue)
                query = query.Where(m => m.CompanyId == companyId.Value);

            if (contractId.HasValue)
            {
                var cid = contractId.Value;
                query = query.Where(m =>
                    m.ServiceCredits.Any(s => s.ContractId == cid) ||
                    m.AmountCredits.Any(a => a.ContractId == cid));
            }

            if (!string.IsNullOrWhiteSpace(serviceStatus))
            {
                var st = serviceStatus.Trim().ToUpper();
                query = contractId.HasValue
                    ? query.Where(m => m.ServiceCredits.Any(s => s.Status == st && s.ContractId == contractId.Value))
                    : query.Where(m => m.ServiceCredits.Any(s => s.Status == st));
            }

            if (!string.IsNullOrWhiteSpace(q))
            {
                var term = q.Trim();
                var code = term.ToUpper();
                query = query.Where(m =>
                    m.Mobile.Contains(term) ||
                    m.AccessCode == code ||
                    (m.FirstName + " " + m.LastName).Contains(term));
            }

            return query;
        }

        private static IQueryable<MemberReportRow> ProjectMemberRows(IQueryable<Member> query)
        {
            var today = DateTime.Today;

            return query.Select(m => new MemberReportRow
            {
                MemberId = m.MemberId,
                FirstName = m.FirstName,
                LastName = m.LastName,
                Mobile = m.Mobile,
                AccessCode = m.AccessCode,
                CompanyName = m.Company != null ? m.Company.Name : null,
                IsActive = m.IsActive,
                ServiceTotal = m.ServiceCredits.Count(),
                ServiceUsed = m.ServiceCredits.Count(s => s.Status == CorpStatus.ServiceUsed),
                ServiceUnused = m.ServiceCredits.Count(s => s.Status == CorpStatus.ServiceUnused && s.ExpiryDate >= today),
                ServiceExpired = m.ServiceCredits.Count(s =>
                    s.Status == CorpStatus.ServiceExpired ||
                    (s.Status == CorpStatus.ServiceUnused && s.ExpiryDate < today)),
                ServiceVoid = m.ServiceCredits.Count(s => s.Status == CorpStatus.ServiceVoid),
                AmountGranted = m.AmountCredits.Sum(a => (decimal?)a.Amount) ?? 0m,
                AmountRemaining = m.AmountCredits
                    .Where(a => a.Status == CorpStatus.AmountActive && a.ExpiryDate >= today)
                    .Sum(a => (decimal?)(a.Amount - a.UsedAmount)) ?? 0m
            });
        }

        private async Task FillContractNumbersAsync(List<MemberReportRow> rows)
        {
            if (rows.Count == 0) return;

            var ids = rows.Select(r => r.MemberId).ToList();

            var fromService = await _context.CorporateServiceCredits
                .Where(s => ids.Contains(s.MemberId))
                .Select(s => new { s.MemberId, Number = s.Contract != null ? s.Contract.ContractNumber : null })
                .Distinct()
                .ToListAsync();

            var fromAmount = await _context.CorporateAmountCredits
                .Where(a => ids.Contains(a.MemberId))
                .Select(a => new { a.MemberId, Number = a.Contract != null ? a.Contract.ContractNumber : null })
                .Distinct()
                .ToListAsync();

            var all = fromService.Concat(fromAmount).ToList();

            foreach (var row in rows)
            {
                row.ContractNumbers = all
                    .Where(x => x.MemberId == row.MemberId && x.Number != null)
                    .Select(x => x.Number!)
                    .Distinct()
                    .ToList();
            }
        }

        private static bool IsServiceExpired(string status, DateTime expiry, DateTime today) =>
            status == CorpStatus.ServiceExpired ||
            (status == CorpStatus.ServiceUnused && expiry < today);

        private static bool IsAmountExpired(string status, DateTime expiry, DateTime today) =>
            status == CorpStatus.AmountExpired ||
            (status == CorpStatus.AmountActive && expiry < today);
    }
}