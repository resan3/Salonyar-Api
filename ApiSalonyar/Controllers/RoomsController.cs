using ApiSalonyar.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApiSalonyar.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class RoomsController : ControllerBase
    {
        private readonly ClinicDbContext _context;
        public RoomsController(ClinicDbContext context) => _context = context;

        // پیش‌فرض فقط اتاق‌های فعال (برای رزرو). با includeInactive=true همه (برای مدیریت اتاق‌ها)
        // ترتیب نمایش بر اساس SortOrder است
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Room>>> GetRooms([FromQuery] bool includeInactive = false)
        {
            var q = _context.Rooms.Where(x => !x.IsDeleted);
            if (!includeInactive) q = q.Where(x => x.IsActive == true);
            return await q
                .OrderBy(x => x.SortOrder == null ? 1 : 0)
                .ThenBy(x => x.SortOrder)
                .ThenBy(x => x.RoomId)
                .ToListAsync();
        }

        // ذخیره ترتیب دلخواه اتاق‌ها: body = [roomId ها به ترتیب نمایش]
        [HttpPut("order")]
        public async Task<IActionResult> SaveOrder([FromBody] List<int> roomIds)
        {
            if (roomIds == null || roomIds.Count == 0) return BadRequest("ترتیبی ارسال نشده است.");
            var rooms = await _context.Rooms.Where(x => !x.IsDeleted && roomIds.Contains(x.RoomId)).ToListAsync();
            for (int i = 0; i < roomIds.Count; i++)
            {
                var r = rooms.FirstOrDefault(x => x.RoomId == roomIds[i]);
                if (r != null) r.SortOrder = i + 1;
            }
            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<Room>> GetRoom(int id)
        {
            var item = await _context.Rooms.FirstOrDefaultAsync(x => x.RoomId == id && !x.IsDeleted);
            if (item == null) return NotFound();
            return item;
        }

        [HttpPost]
        public async Task<ActionResult<Room>> PostRoom(Room item)
        {
            ModelState.Clear();
            item.IsDeleted = false;
            item.IsActive = true;
            item.CreatedAt = DateTime.Now;
            item.BranchId = item.BranchId == 0 ? 1 : item.BranchId;
            var maxOrder = await _context.Rooms.Where(x => !x.IsDeleted).MaxAsync(x => (int?)x.SortOrder);
            item.SortOrder = (maxOrder ?? 0) + 1;
            _context.Rooms.Add(item);
            await _context.SaveChangesAsync();
            return CreatedAtAction(nameof(GetRoom), new { id = item.RoomId }, item);
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> PutRoom(int id, Room item)
        {
            ModelState.Clear();
            if (id != item.RoomId) return BadRequest();
            var existing = await _context.Rooms.FindAsync(id);
            if (existing == null) return NotFound();
            existing.Title = item.Title;
            existing.Area = item.Area;
            existing.IsActive = item.IsActive ?? existing.IsActive;
            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteRoom(int id)
        {
            var item = await _context.Rooms.FindAsync(id);
            if (item == null) return NotFound();
            item.IsDeleted = true;
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}
