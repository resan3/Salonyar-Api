using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ApiSalonyar.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApiSalonyar.Controllers
{
    // ورود با کاربر (برای مدیر).
    // هر درخواست باید هدرهای X-Admin-Username و X-Admin-Password را داشته باشد.
    // رمز با همان روش ورود عادی (AuthController) بررسی می‌شود و حساب باید دسترسی User.View داشته باشد.
    [Route("api/[controller]")]
    [ApiController]
    public class DevLoginController : ControllerBase
    {
        private readonly ClinicDbContext _context;

        public DevLoginController(ClinicDbContext context) => _context = context;

        private static string Hash(string password) =>
            System.Convert.ToBase64String(
                System.Security.Cryptography.SHA256.Create()
                    .ComputeHash(System.Text.Encoding.UTF8.GetBytes(password)));

        // بررسی رمز ادمین و دسترسی مدیریت کاربران
        private async Task<bool> IsAdminAsync()
        {
            if (!Request.Headers.TryGetValue("X-Admin-Username", out var uname)) return false;
            if (!Request.Headers.TryGetValue("X-Admin-Password", out var pwd)) return false;

            var admin = await _context.Users
                .Include(x => x.Roles).ThenInclude(r => r.Permissions)
                .Include(x => x.UserPermissions).ThenInclude(x => x.Permission)
                .FirstOrDefaultAsync(x => x.Username == uname.ToString() && !x.IsDeleted && x.IsActive == true);
            if (admin == null) return false;
            if (admin.PasswordHash != Hash(pwd.ToString())) return false;

            var perms = new HashSet<string>();
            foreach (var role in admin.Roles ?? new HashSet<Role>())
                foreach (var perm in role.Permissions ?? new HashSet<Permission>())
                    perms.Add(perm.Code);
            foreach (var up in admin.UserPermissions ?? new HashSet<UserPermission>())
            {
                if (up.IsGranted) perms.Add(up.Permission.Code);
                else perms.Remove(up.Permission.Code);
            }
            return perms.Contains("User.View");
        }

        [HttpGet("users")]
        public async Task<IActionResult> Users()
        {
            if (!await IsAdminAsync()) return Unauthorized("رمز ادمین اشتباه است یا دسترسی ندارد.");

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
            if (!await IsAdminAsync()) return Unauthorized("رمز ادمین اشتباه است یا دسترسی ندارد.");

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
