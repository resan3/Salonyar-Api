
using ApiSalonyar.Models;
using Microsoft.EntityFrameworkCore;

namespace ApiSalonyar.Services
{
    public class NotificationBackgroundService : BackgroundService
    {
        private readonly IServiceProvider _services;
        private readonly ILogger<NotificationBackgroundService> _logger;

        public NotificationBackgroundService(
            IServiceProvider services,
            ILogger<NotificationBackgroundService> logger)
        {
            _services = services;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("NotificationService started.");

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await CheckAndCreateNotifications();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error in NotificationService");
                }

                // هر ۵ دقیقه چک کن
                await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
            }
        }

        private async Task CheckAndCreateNotifications()
        {
            _logger.LogInformation("🔔 Checking notifications at {time}", DateTime.Now);

            using var rootScope = _services.CreateScope();
            var config = rootScope.ServiceProvider.GetRequiredService<IConfiguration>();
            var branches = BranchContext.GetAvailable(config)
                .Where(b => BranchContext.IsBranchConfigured(config, b.Id))
                .ToList();

            foreach (var b in branches)
            {
                try
                {
                    using var scope = _services.CreateScope();
                    // انتخاب شعبه قبل از ساخته شدن DbContext
                    scope.ServiceProvider.GetRequiredService<BranchContext>().UseBranch(b.Id);
                    var context = scope.ServiceProvider.GetRequiredService<ClinicDbContext>();
                    await CheckBranchNotifications(context);
                }
                catch (Exception ex)
                {
                    // خطای یک شعبه نباید اجرای شعبه دیگر را متوقف کند
                    _logger.LogError(ex, "Error in NotificationService for branch {branchId}", b.Id);
                }
            }
        }

        private async Task CheckBranchNotifications(ClinicDbContext context)
        {
            var now = DateTime.Now;
            // پیدا کردن رزروهایی که تا ۱۰ دقیقه دیگر شروع می‌شوند
            var reservations = await context.RoomReservations
                .Include(x => x.Patient)
                .Include(x => x.Staff)
                .Include(x => x.Treatment)
                .Where(x =>
                    !x.IsDeleted &&
                    x.ReservationStatusId == 2 && // فقط تایید شده
                    x.ReservationDate.Year == now.Year &&
                    x.ReservationDate.Month == now.Month &&
                    x.ReservationDate.Day == now.Day)
                .ToListAsync();

            foreach (var res in reservations)
            {
                // تبدیل StartTime به DateTime
                var startDateTime = new DateTime(
                    res.ReservationDate.Year,
                    res.ReservationDate.Month,
                    res.ReservationDate.Day,
                    res.StartTime.Hours,
                    res.StartTime.Minutes,
                    0);

                var diff = (startDateTime - now).TotalMinutes;

                // فقط رزروهایی که بین ۰ تا ۱۰ دقیقه دیگر شروع می‌شوند
                // (سرویس هر ۳۰ ثانیه اجرا می‌شود، پس هیچ رزروی از این بازه جا نمی‌ماند)
                if (diff < 0 || diff > 10) continue;

                // چک کن اعلان یادآوری ۱۰ دقیقه‌ای برای همین ماسور و همین رزرو ساخته نشده باشه
                // (اعلان‌های قدیمی/ماسور قبلی نباید جلوی یادآوری جدید را بگیرند)
                var exists = await context.Notifications.AnyAsync(n =>
                    n.ReservationId == res.ReservationId &&
                    n.StaffId == res.StaffId &&
                    n.Type == "REMINDER_10MIN");

                if (exists) continue;

                // ساخت اعلان
                var patientName = res.Patient != null
                    ? $"{res.Patient.FirstName} {res.Patient.LastName}"
                    : "مراجعه‌کننده";

                context.Notifications.Add(new Notification
                {
                    StaffId = res.StaffId,
                    ReservationId = res.ReservationId,
                    Title = $"رزرو {patientName} تا ۱۰ دقیقه دیگر",
                    Body = $"مراجعه‌کننده {patientName} ساعت {res.StartTime:hh\\:mm} رزرو دارد. آیا حاضر است؟",
                    Type = "REMINDER_10MIN",
                    Priority = "HIGH",
                    ActionRequired = true,
                    ActionType = "CONFIRM_ARRIVAL",
                    IsRead = false,
                    CreatedAt = DateTime.Now,
                    ExpiresAt = startDateTime.AddMinutes(30),
                });
            }

            await context.SaveChangesAsync();
        }
    }
}