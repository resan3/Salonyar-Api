using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace ApiSalonyar.Services
{
    public class BranchInfo
    {
        public int Id { get; set; }
        public string Title { get; set; } = "";
    }

    // شعبه‌ی درخواست جاری را از هدر X-Branch-Id تشخیص می‌دهد و
    // connection string همان دیتابیس را برمی‌گرداند.
    // در پس‌زمینه (بدون HttpContext) پیش‌فرض شعبه ۱ است.
    public class BranchContext
    {
        private readonly IConfiguration _config;
        public int BranchId { get; private set; }
        public string Title { get; private set; } = "";
        public string ConnectionString { get; private set; } = "";

        public BranchContext(IHttpContextAccessor accessor, IConfiguration config)
        {
            _config = config;
            var header = accessor.HttpContext?.Request.Headers["X-Branch-Id"].ToString();
            var id = 1;
            if (!string.IsNullOrWhiteSpace(header) && int.TryParse(header.Trim(), out var parsed))
                id = parsed;

            UseBranch(id);
        }

        // برای سرویس‌های پس‌زمینه: انتخاب شعبه در scope جاری (قبل از ساخت DbContext)
        public void UseBranch(int branchId)
        {
            var list = GetAvailable(_config);

            var found = list.FirstOrDefault(x => x.Id == branchId);
            if (found == null)
            {
                branchId = list.Count > 0 ? list[0].Id : 1;
                found = list.FirstOrDefault(x => x.Id == branchId);
            }

            BranchId = branchId;
            Title = found?.Title ?? ("شعبه " + branchId);
            ConnectionString = GetConnectionString(_config, branchId);
        }

        // آیا کانکشن این شعبه در appsettings تنظیم شده؟ (شعبه ۱ همیشه فعال است)
        public static bool IsBranchConfigured(IConfiguration config, int branchId)
        {
            if (branchId == 1) return true;
            return !string.IsNullOrWhiteSpace(config.GetConnectionString(ConnectionName(branchId)));
        }

        public static string ConnectionName(int branchId) =>
            branchId == 2 ? "Branch2Connection" : "DefaultConnection";

        public static string GetConnectionString(IConfiguration config, int branchId)
        {
            var cs = config.GetConnectionString(ConnectionName(branchId));
            if (string.IsNullOrWhiteSpace(cs)) cs = config.GetConnectionString("DefaultConnection");
            return cs ?? "";
        }

        public static List<BranchInfo> GetAvailable(IConfiguration config)
        {
            var list = config.GetSection("Branches").Get<List<BranchInfo>>();
            if (list == null || list.Count == 0)
            {
                list = new List<BranchInfo>
                {
                    new BranchInfo { Id = 1, Title = "شعبه اصلی" },
                    new BranchInfo { Id = 2, Title = "شعبه ۲" },
                };
            }
            return list;
        }
    }
}
