using ApiSalonyar.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ApiSalonyar.Controllers.Sms
{
    public class SmsBackgroundService : BackgroundService
    {
        private readonly IServiceScopeFactory         _scopeFactory;
        private readonly ILogger<SmsBackgroundService> _log;

        private static readonly TimeSpan _queueInterval    = TimeSpan.FromMinutes(5);
        private static readonly TimeSpan _reminderInterval = TimeSpan.FromMinutes(30);
        private DateTime _lastReminderCheck = DateTime.MinValue;

        public SmsBackgroundService(
            IServiceScopeFactory          scopeFactory,
            ILogger<SmsBackgroundService> log)
        {
            _scopeFactory = scopeFactory;
            _log          = log;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _log.LogInformation("SMS BackgroundService started.");

            while (!stoppingToken.IsCancellationRequested)
            {
                var reminderDue = DateTime.UtcNow - _lastReminderCheck > _reminderInterval;
                var allOk = true;

                try
                {
                    using var rootScope = _scopeFactory.CreateScope();
                    var config = rootScope.ServiceProvider.GetRequiredService<IConfiguration>();
                    var branches = BranchContext.GetAvailable(config)
                        .Where(b => BranchContext.IsBranchConfigured(config, b.Id))
                        .ToList();

                    foreach (var b in branches)
                    {
                        try
                        {
                            using var scope = _scopeFactory.CreateScope();
                            // انتخاب شعبه قبل از ساخته شدن DbContext/SmsService
                            scope.ServiceProvider.GetRequiredService<BranchContext>().UseBranch(b.Id);
                            var smsService = scope.ServiceProvider.GetRequiredService<ISmsService>();

                            await smsService.ProcessQueueAsync();

                            if (reminderDue)
                                await smsService.ScheduleRemindersAsync();
                        }
                        catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                        {
                            allOk = false;
                            // خطای یک شعبه نباید اجرای شعبه دیگر را متوقف کند
                            _log.LogError(ex, "SMS BackgroundService error for branch {branchId}", b.Id);
                        }
                    }
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    allOk = false;
                    _log.LogError(ex, "SMS BackgroundService error");
                }

                if (reminderDue && allOk) _lastReminderCheck = DateTime.UtcNow;

                await Task.Delay(_queueInterval, stoppingToken);
            }
        }
    }
}

/*
══════════════════════════════════════════════════════════════
 ثبت در Program.cs
══════════════════════════════════════════════════════════════

builder.Services.AddHttpClient();
builder.Services.AddScoped<ISmsService, SmsService>();
builder.Services.AddHostedService<SmsBackgroundService>();

══════════════════════════════════════════════════════════════
 اضافه کردن به ClinicDbContext
══════════════════════════════════════════════════════════════

public DbSet<SmsSettings>  SmsSettings  { get; set; }
public DbSet<SmsTemplate>  SmsTemplates { get; set; }
public DbSet<SmsQueue>     SmsQueue     { get; set; }
public DbSet<SmsLog>       SmsLogs      { get; set; }

══════════════════════════════════════════════════════════════
*/
