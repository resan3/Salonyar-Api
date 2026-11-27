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
                try
                {
                    using var scope    = _scopeFactory.CreateScope();
                    var       smsService = scope.ServiceProvider.GetRequiredService<ISmsService>();

                    await smsService.ProcessQueueAsync();

                    if (DateTime.UtcNow - _lastReminderCheck > _reminderInterval)
                    {
                        await smsService.ScheduleRemindersAsync();
                        _lastReminderCheck = DateTime.UtcNow;
                    }
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    _log.LogError(ex, "SMS BackgroundService error");
                }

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
