using ApiSalonyar.Models;
using ApiSalonyar.Models.Corporate;
using ApiSalonyar.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApiSalonyar.Controllers
{
    [Route("api/corporate/reservations")]
    [ApiController]
    public class CorporateReservationController : ControllerBase
    {
        private readonly ClinicDbContext _db;
        private readonly CorporateCreditService _svc;

        public CorporateReservationController(ClinicDbContext db)
        {
            _db = db;
            _svc = new CorporateCreditService(db);
        }

        public class AttachRequest
        {
            public int MemberId { get; set; }
            public int? PatientId { get; set; }          // برای اتصال مراجعه‌کننده به فرد، اگر قبلاً نبوده
            public string CreditKind { get; set; } = null!; // SERVICE | AMOUNT
            public long? ServiceCreditId { get; set; }
            public int? AmountCreditId { get; set; }
            public decimal? Amount { get; set; }
            public int? UserId { get; set; }
        }

        public class ActionRequest
        {
            public int? UserId { get; set; }
        }

        // GET: api/corporate/reservations/lookup/ABCD1234
        [HttpGet("lookup/{accessCode}")]
        public async Task<ActionResult> Lookup(string accessCode)
        {
            var code = (accessCode ?? "").Trim().ToUpper();
            var today = DateTime.Today;

            var member = await _db.CorporateMembers
                .Where(m => m.AccessCode == code && !m.IsDeleted)
                .Select(m => new
                {
                    m.MemberId,
                    m.FirstName,
                    m.LastName,
                    m.Mobile,
                    m.PatientId,
                    m.IsActive,
                    CompanyName = m.Company != null ? m.Company.Name : null
                })
                .FirstOrDefaultAsync();

            if (member == null) return NotFound("کد اختصاصی نامعتبر است.");

            var services = await _db.CorporateServiceCredits
                .Where(s => s.MemberId == member.MemberId
                         && s.Status == CorpStatus.ServiceUnused
                         && s.ExpiryDate >= today
                         && s.Contract != null && s.Contract.Status == CorpStatus.ContractActive)
                .OrderBy(s => s.ExpiryDate)
                .Select(s => new
                {
                    s.ServiceCreditId,
                    s.TreatmentId,
                    TreatmentTitle = s.Treatment != null ? s.Treatment.Title : null,
                    s.ExpiryDate
                })
                .ToListAsync();

            var amounts = await _db.CorporateAmountCredits
                .Where(a => a.MemberId == member.MemberId
                         && a.Status == CorpStatus.AmountActive
                         && a.ExpiryDate >= today
                         && a.UsedAmount + a.ReservedAmount < a.Amount)
                .OrderBy(a => a.ExpiryDate)
                .Select(a => new
                {
                    a.AmountCreditId,
                    a.Amount,
                    a.UsedAmount,
                    a.ReservedAmount,
                    RemainingAmount = a.Amount - a.UsedAmount - a.ReservedAmount,
                    a.ExpiryDate
                })
                .ToListAsync();

            return Ok(new { member, services, amounts });
        }

        // POST: api/corporate/reservations/{reservationId}/attach
        [HttpPost("{reservationId}/attach")]
        public async Task<ActionResult> Attach(int reservationId, [FromBody] AttachRequest req)
        {
            var resExists = await _db.RoomReservations
                .AnyAsync(r => r.ReservationId == reservationId && !r.IsDeleted);
            if (!resExists) return NotFound("رزرو یافت نشد.");

            await using var tx = await _db.Database.BeginTransactionAsync();
            try
            {
                if (req.PatientId.HasValue)
                {
                    var member = await _db.CorporateMembers
                        .FirstOrDefaultAsync(m => m.MemberId == req.MemberId && !m.IsDeleted);
                    if (member != null && member.PatientId == null)
                    {
                        member.PatientId = req.PatientId;
                        await _db.SaveChangesAsync();
                    }
                }

                var (ok, error, rcId) = await _svc.AttachAsync(
                    reservationId, req.MemberId, req.CreditKind,
                    req.ServiceCreditId, req.AmountCreditId, req.Amount, req.UserId);

                if (!ok)
                {
                    await tx.RollbackAsync();
                    return BadRequest(error);
                }
                await tx.CommitAsync();

                var st = await _db.RoomReservations
                    .Where(r => r.ReservationId == reservationId)
                    .Select(r => r.ReservationStatusId)
                    .FirstAsync();
                if (st == 2 || st == 3) await _svc.ConsumeAsync(reservationId, req.UserId);

                return Ok(new { reservationCreditId = rcId, status = CorpStatus.ResCreditPending });
            }
            catch (DbUpdateConcurrencyException)
            {
                await tx.RollbackAsync();
                return Conflict("این اعتبار هم‌زمان رزرو شده است. دوباره تلاش کنید.");
            }
        }

        // POST: api/corporate/reservations/{reservationId}/consume
        [HttpPost("{reservationId}/consume")]
        public async Task<ActionResult> Consume(int reservationId, [FromBody] ActionRequest? req)
        {
            var (ok, error) = await _svc.ConsumeAsync(reservationId, req?.UserId);
            return ok ? Ok(new { reservationId, status = "consumed" }) : BadRequest(error);
        }

        // POST: api/corporate/reservations/{reservationId}/release
        [HttpPost("{reservationId}/release")]
        public async Task<ActionResult> Release(int reservationId, [FromBody] ActionRequest? req)
        {
            var (ok, error) = await _svc.ReleaseAsync(reservationId, req?.UserId);
            return ok ? Ok(new { reservationId, status = "released" }) : BadRequest(error);
        }
    }
}