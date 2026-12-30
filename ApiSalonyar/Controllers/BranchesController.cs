using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using ApiSalonyar.Models;
using ApiSalonyar.Services;
using Microsoft.EntityFrameworkCore;

namespace ApiSalonyar.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class BranchesController : ControllerBase
    {
        private readonly ClinicDbContext _context;
        private readonly IConfiguration _config;

        public BranchesController(ClinicDbContext context, IConfiguration config)
        {
            _context = context;
            _config = config;
        }

        // GET: api/Branches/available  — لیست شعبه‌های تنظیم‌شده (بدون نیاز به دیتابیس)
        [HttpGet("available")]
        public ActionResult Available()
            => Ok(BranchContext.GetAvailable(_config));

        // GET: api/Branches/compare?from=&to=  — مقایسه خلاصه دو شعبه (بدون مبالغ مالی)
        [HttpGet("compare")]
        public async Task<ActionResult> Compare([FromQuery] DateTime? from, [FromQuery] DateTime? to)
        {
            var today = DateTime.Today;
            var fromDate = (from ?? today.AddDays(-30)).Date;
            var toDate = (to ?? today).Date;
            if (toDate < fromDate) (fromDate, toDate) = (toDate, fromDate);
            var fromDt = fromDate;
            var toExclusive = toDate.AddDays(1);
            var monthStart = new DateTime(today.Year, today.Month, 1);

            var branches = new List<object>();

            foreach (var b in BranchContext.GetAvailable(_config))
            {
                try
                {
                    var cs = BranchContext.GetConnectionString(_config, b.Id);
                    var options = new DbContextOptionsBuilder<ClinicDbContext>()
                        .UseSqlServer(cs).Options;
                    using var ctx = new ClinicDbContext(options);

                    var totalPatients = await ctx.Patients.CountAsync(x => !x.IsDeleted);
                    var newPatients = await ctx.Patients.CountAsync(x =>
                        !x.IsDeleted && x.CreatedAt >= fromDt && x.CreatedAt < toExclusive);

                    var resInRange = ctx.RoomReservations.Where(x =>
                        !x.IsDeleted && x.ReservationDate >= fromDt && x.ReservationDate < toExclusive);
                    var reservations = await resInRange.CountAsync();
                    var completed = await resInRange.CountAsync(x => x.ReservationStatusId == 3);
                    var cancelled = await resInRange.CountAsync(x => x.ReservationStatusId == 4);

                    var todayReservations = await ctx.RoomReservations.CountAsync(x =>
                        !x.IsDeleted && x.ReservationDate >= today && x.ReservationDate < today.AddDays(1));

                    var visits = await ctx.PatientVisits.CountAsync(x =>
                        !x.IsDeleted && x.VisitDate >= fromDt && x.VisitDate < toExclusive);

                    var activePkgs = await ctx.PatientPackages
                        .Where(x => !x.IsDeleted && x.Status == "ACTIVE")
                        .Select(x => new { x.TotalSessions, x.UsedSessions })
                        .ToListAsync();
                    var remainingSessions = activePkgs
                        .Where(x => x.TotalSessions.HasValue)
                        .Sum(x => Math.Max(0, x.TotalSessions!.Value - x.UsedSessions));

                    var activeStaff = await ctx.staff.CountAsync(x => !x.IsDeleted && x.IsActive == true);
                    var totalRooms = await ctx.Rooms.CountAsync(x => !x.IsDeleted && x.IsActive == true);
                    var occupiedRooms = await ctx.RoomReservations
                        .Where(x => !x.IsDeleted &&
                            x.ReservationDate >= today && x.ReservationDate < today.AddDays(1) &&
                            x.ReservationStatusId != 4)
                        .Select(x => x.RoomId).Distinct().CountAsync();

                    branches.Add(new
                    {
                        branchId = b.Id,
                        title = b.Title,
                        ok = true,
                        error = (string?)null,
                        totalPatients,
                        newPatients,
                        reservations,
                        completed,
                        cancelled,
                        todayReservations,
                        visits,
                        activePackagesCount = activePkgs.Count,
                        remainingSessions,
                        activeStaff,
                        totalRooms,
                        occupiedRooms,
                        occupancyPercent = totalRooms > 0
                            ? (int)Math.Round((double)occupiedRooms / totalRooms * 100)
                            : 0,
                    });
                }
                catch (Exception ex)
                {
                    branches.Add(new
                    {
                        branchId = b.Id,
                        title = b.Title,
                        ok = false,
                        error = "اتصال به دیتابیس این شعبه برقرار نشد: " + ex.Message,
                        totalPatients = 0,
                        newPatients = 0,
                        reservations = 0,
                        completed = 0,
                        cancelled = 0,
                        todayReservations = 0,
                        visits = 0,
                        activePackagesCount = 0,
                        remainingSessions = 0,
                        activeStaff = 0,
                        totalRooms = 0,
                        occupiedRooms = 0,
                        occupancyPercent = 0,
                    });
                }
            }

            return Ok(new { fromDate, toDate, branches });
        }

        // GET: api/Branches
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Branch>>> GetBranches()
        {
            return await _context.Branches
                .OrderBy(x => x.Title)
                .ToListAsync();
        }

        // GET: api/Branches/5
        [HttpGet("{id}")]
        public async Task<ActionResult<Branch>> GetBranch(int id)
        {
            var branch = await _context.Branches.FindAsync(id);

            if (branch == null)
                return NotFound();

            return branch;
        }

        // POST: api/Branches
        [HttpPost]
        public async Task<ActionResult<Branch>> PostBranch(Branch branch)
        {
            _context.Branches.Add(branch);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetBranch),
                new { id = branch.BranchId },
                branch);
        }

        // PUT: api/Branches/5
        [HttpPut("{id}")]
        public async Task<IActionResult> PutBranch(int id, Branch branch)
        {
            if (id != branch.BranchId)
                return BadRequest();

            _context.Entry(branch).State = EntityState.Modified;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!await _context.Branches.AnyAsync(x => x.BranchId == id))
                    return NotFound();

                throw;
            }

            return NoContent();
        }

        // DELETE: api/Branches/5
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteBranch(int id)
        {
            var branch = await _context.Branches.FindAsync(id);

            if (branch == null)
                return NotFound();

            _context.Branches.Remove(branch);
            await _context.SaveChangesAsync();

            return NoContent();
        }
    }
}