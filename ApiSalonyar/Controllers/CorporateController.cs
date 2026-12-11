using System.Text.Json;
using ApiSalonyar.Models;
using ApiSalonyar.Models.Corporate;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApiSalonyar.Controllers
{
    [Route("api/corporate")]
    [ApiController]
    public class CorporateController : ControllerBase
    {
        private readonly ClinicDbContext _context;
        public CorporateController(ClinicDbContext context) => _context = context;

        // ══════════════════════════════════════════════════════════
        // DTOها
        // ══════════════════════════════════════════════════════════

        public class CompanyRequest
        {
            public int BranchId { get; set; } = 1;
            public string Name { get; set; } = null!;
            public string? Phone { get; set; }
            public string? Address { get; set; }
            public string? ContactPersonName { get; set; }
            public string? ContactPersonMobile { get; set; }
            public string? Notes { get; set; }
        }

        // ══════════════════════════════════════════════════════════
        // شرکت‌ها
        // ══════════════════════════════════════════════════════════

        // GET: api/corporate/companies?branchId=1
        [HttpGet("companies")]
        public async Task<ActionResult> GetCompanies([FromQuery] int? branchId)
        {
            var query = _context.CorporateCompanies.Where(x => !x.IsDeleted);
            if (branchId.HasValue)
                query = query.Where(x => x.BranchId == branchId.Value);

            var result = await query
                .OrderByDescending(x => x.CompanyId)
                .Select(x => new
                {
                    x.CompanyId,
                    x.Name,
                    x.Phone,
                    x.ContactPersonName,
                    x.ContactPersonMobile,
                    x.IsActive,
                    ContractCount = x.Contracts.Count(c => !c.IsDeleted),
                    MemberCount = x.Members.Count(m => !m.IsDeleted)
                })
                .ToListAsync();

            return Ok(result);
        }

        // POST: api/corporate/companies
        [HttpPost("companies")]
        public async Task<ActionResult> CreateCompany([FromBody] CompanyRequest req)
        {
            if (string.IsNullOrWhiteSpace(req.Name))
                return BadRequest("نام شرکت الزامی است.");

            var company = new Company
            {
                BranchId = req.BranchId,
                Name = req.Name.Trim(),
                Phone = req.Phone,
                Address = req.Address,
                ContactPersonName = req.ContactPersonName,
                ContactPersonMobile = req.ContactPersonMobile,
                Notes = req.Notes,
                IsActive = true,
                IsDeleted = false,
                CreatedAt = DateTime.Now
            };

            _context.CorporateCompanies.Add(company);
            await _context.SaveChangesAsync();

            return Ok(new { company.CompanyId, company.Name });
        }

        // ══════════════════════════════════════════════════════════
        // قراردادها (خواندن)
        // ثبت، ویرایش و پرداخت قرارداد در CorporateContractWriteController است
        // ══════════════════════════════════════════════════════════

        // GET: api/corporate/contracts?companyId=1&status=ACTIVE
        [HttpGet("contracts")]
        public async Task<ActionResult> GetContracts(
            [FromQuery] int? companyId,
            [FromQuery] string? status)
        {
            var query = _context.CorporateContracts.Where(x => !x.IsDeleted);
            if (companyId.HasValue)
                query = query.Where(x => x.CompanyId == companyId.Value);
            if (!string.IsNullOrEmpty(status))
                query = query.Where(x => x.Status == status);

            var result = await query
                .OrderByDescending(x => x.CreatedAt)
                .Select(x => new
                {
                    x.ContractId,
                    x.ContractNumber,
                    x.Title,
                    x.StartDate,
                    x.EndDate,
                    x.FinalAmount,
                    x.PaidAmount,
                    x.RemainingAmount,
                    x.Status,
                    CompanyName = x.Company != null ? x.Company.Name : null
                })
                .ToListAsync();

            return Ok(result);
        }
        // GET: api/corporate/contracts/5
        [HttpGet("contracts/{id}")]
        public async Task<ActionResult> GetContract(int id)
        {
            var contract = await _context.CorporateContracts
                .Where(x => x.ContractId == id && !x.IsDeleted)
                .Select(x => new
                {
                    x.ContractId,
                    x.ContractNumber,
                    x.Title,
                    x.StartDate,
                    x.EndDate,
                    x.TotalAmount,
                    x.DiscountPercent,
                    x.DiscountAmount,
                    x.FinalAmount,
                    x.PaidAmount,
                    x.RemainingAmount,
                    x.Status,
                    x.Notes,
                    x.CreatedAt,
                    Company = x.Company == null ? null : new
                    {
                        x.Company.CompanyId,
                        x.Company.Name,
                        x.Company.Phone,
                        x.Company.ContactPersonName,
                        x.Company.ContactPersonMobile
                    },
                    Items = x.Items.Select(i => new
                    {
                        i.ContractItemId,
                        i.ItemType,
                        i.Title,
                        i.TreatmentId,
                        TreatmentTitle = i.Treatment != null ? i.Treatment.Title : null,
                        i.Quantity,
                        i.UnitPrice,
                        i.AllocatedQuantity,
                        i.PersonCount,
                        i.AmountPerPerson,
                        i.CreditAmount,
                        i.AllocatedAmount,
                        i.TotalPrice
                    }).ToList()
                })
                .FirstOrDefaultAsync();

            if (contract == null) return NotFound();

            var payments = await _context.Payments
                .Where(p => !p.IsDeleted && p.Invoice != null && p.Invoice.ContractId == id)
                .OrderByDescending(p => p.PaidAt)
                .Select(p => new
                {
                    p.PaymentId,
                    p.Amount,
                    p.PaidAt,
                    p.ConfirmationCode,
                    p.Notes,
                    PaymentMethodTitle = p.PaymentMethod != null ? p.PaymentMethod.Title : null
                })
                .ToListAsync();

            return Ok(new
            {
                contract.ContractId,
                contract.ContractNumber,
                contract.Title,
                contract.StartDate,
                contract.EndDate,
                contract.TotalAmount,
                contract.DiscountPercent,
                contract.DiscountAmount,
                contract.FinalAmount,
                contract.PaidAmount,
                contract.RemainingAmount,
                contract.Status,
                contract.Notes,
                contract.CreatedAt,
                contract.Company,
                contract.Items,
                Payments = payments
            });
        }
    }
}