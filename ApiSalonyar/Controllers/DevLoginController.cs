using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ApiSalonyar.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApiSalonyar.Controllers
{
    // ⚠️ فقط برای توسعه: در محیط Development فعال است و در بقیه‌ی محیط‌ها 404 می‌دهد.
    // ورود بدون رمز عبور به هر کاربر — هرگز روی سرور عملیاتی فعال نشود.
    [Route("api/[controller]")]
    [ApiController]
    public class DevLoginController : ControllerBase
    {
        private readonly ClinicDbContext _context;
        private readonly IWebHostEnvironment _env;

        public DevLoginController(ClinicDbContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
        }

        [HttpGet("users")]
        public async Task<IActionResult> Users()
        {
            if (!_env.IsDevelopment()) return NotFound();

            var users = await _context.Users
                .Include(x => x.Staff)
                .Include(x => x.Roles)
                .Where(x => !x.IsDeleted && x.IsActive == true)
                .OrderBy(x => x.Username)
                .ToListAsync();

            return Ok(users.Select(u => new
            {
                userId = u.UserId,
                username = u.Username,
                staffId = u.StaffId,
                fullName = u.Staff?.FullName ?? u.Username,
                roles = u.Roles?.Select(r => r.Title).ToList(),
            }));
        }

        [HttpPost("login/{userId}")]
        public async Task<IActionResult> LoginAs(int userId)
        {
            if (!_env.IsDevelopment()) return NotFound();

            var user = await _context.Users
                .Include(x => x.Staff)
                .Include(x => x.Roles).ThenInclude(r => r.Permissions)
                .Include(x => x.UserPermissions).ThenInclude(x => x.Permission)
                .FirstOrDefaultAsync(x => x.UserId == userId && !x.IsDeleted && x.IsActive == true);
            if (user == null) return NotFound("کاربر پیدا نشد.");

            // همان منطق AuthController.Login
            var permissions = new HashSet<string>();
            foreach (var role in user.Roles ?? new HashSet<Role>())
                foreach (var perm in role.Permissions ?? new HashSet<Permission>())
                    permissions.Add(perm.Code);
            foreach (var up in user.UserPermissions ?? new HashSet<UserPermission>())
            {
                if (up.IsGranted) permissions.Add(up.Permission.Code);
                else permissions.Remove(up.Permission.Code);
            }

            return Ok(new
            {
                userId = user.UserId,
                username = user.Username,
                staffId = user.StaffId,
                fullName = user.Staff?.FullName ?? user.Username,
                roles = user.Roles?.Select(r => r.Title).ToList(),
                permissions = permissions.ToList(),
            });
        }
    }
}
