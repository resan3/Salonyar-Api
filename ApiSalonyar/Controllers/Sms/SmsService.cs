using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ApiSalonyar.Models;

namespace ApiSalonyar.Controllers.Sms
{
    public interface ISmsService
    {
        Task<SmsSettingsDto> GetSettingsAsync(int branchId);
        Task<SmsSettingsDto> SaveSettingsAsync(SaveSmsSettingsRequest req, int userId);
        Task<bool> TestConnectionAsync(int branchId);
        Task<List<SmsTemplateDto>> GetTemplatesAsync(int branchId);
        Task<SmsTemplateDto> SaveTemplateAsync(SaveSmsTemplateRequest req);
        Task DeleteTemplateAsync(int templateId);
        Task<string> SendAfterReservationAsync(SendAfterReservationRequest req, int userId);
        Task<string> BulkSendAsync(BulkSendRequest req, int userId);
        Task<string> SendSingleAsync(int branchId, string mobile, string body, int userId, string smsType = "MANUAL");
        Task<PreviewTemplateResult> PreviewTemplateAsync(int reservationId, int templateId);
        Task<List<SmsQueueDto>> GetQueueAsync(int branchId);
        Task CancelQueueItemAsync(int queueId);
        Task<SmsLogPagedResult> GetLogsAsync(SmsLogFilter filter);
        Task ProcessQueueAsync();
        Task ScheduleRemindersAsync();
    }

    public class SmsService : ISmsService
    {
        private readonly ClinicDbContext _context;
        private readonly IHttpClientFactory _http;
        private readonly ILogger<SmsService> _log;

        private const string API_URL = "https://rest.payamak-panel.com/api/SendSMS/SendSMS";

        public SmsService(
            ClinicDbContext context,
            IHttpClientFactory http,
            ILogger<SmsService> log)
        {
            _context = context;
            _http = http;
            _log = log;
        }

        // ── Settings ──────────────────────────────────────────────
        public async Task<SmsSettingsDto> GetSettingsAsync(int branchId)
        {
            var s = await _context.SmsSettings
                .FirstOrDefaultAsync(x => x.BranchId == branchId);

            if (s == null)
                return new SmsSettingsDto { BranchId = branchId, ReminderHoursBefore = 24 };

            return new SmsSettingsDto
            {
                SmsSettingsId = s.SmsSettingsId,
                BranchId = s.BranchId,
                Username = s.Username,
                Password = "",
                SenderNumber = s.SenderNumber,
                IsEnabled = s.IsEnabled,
                EnableAfterReservation = s.EnableAfterReservation,
                EnableReminder = s.EnableReminder,
                ReminderHoursBefore = s.ReminderHoursBefore,
            };
        }

        public async Task<SmsSettingsDto> SaveSettingsAsync(SaveSmsSettingsRequest req, int userId)
        {
            var s = await _context.SmsSettings
                .FirstOrDefaultAsync(x => x.BranchId == req.BranchId);

            if (s == null)
            {
                s = new SmsSettings { BranchId = req.BranchId };
                _context.SmsSettings.Add(s);
            }

            s.Username = req.Username;
            s.SenderNumber = req.SenderNumber;
            s.IsEnabled = req.IsEnabled;
            s.EnableAfterReservation = req.EnableAfterReservation;
            s.EnableReminder = req.EnableReminder;
            s.ReminderHoursBefore = req.ReminderHoursBefore;
            s.UpdatedAt = DateTime.UtcNow;
            if (userId > 0) s.UpdatedByUserId = userId;

            if (!string.IsNullOrEmpty(req.Password))
                s.Password = req.Password;

            await _context.SaveChangesAsync();
            return await GetSettingsAsync(req.BranchId);
        }

        public async Task<bool> TestConnectionAsync(int branchId)
        {
            var s = await _context.SmsSettings
                .FirstOrDefaultAsync(x => x.BranchId == branchId);
            if (s == null || string.IsNullOrEmpty(s.Username)) return false;
            try
            {
                var resp = await CallMeliPayamakAsync(
                    s.Username, s.Password, s.SenderNumber,
                    new[] { "09000000000" }, "test");
                return resp != null;
            }
            catch { return false; }
        }

        // ── Templates ─────────────────────────────────────────────
        public async Task<List<SmsTemplateDto>> GetTemplatesAsync(int branchId)
        {
            return await _context.SmsTemplates
                .Where(t => t.BranchId == branchId && !t.IsDeleted)
                .OrderByDescending(t => t.CreatedAt)
                .Select(t => new SmsTemplateDto
                {
                    SmsTemplateId = t.SmsTemplateId,
                    BranchId = t.BranchId,
                    TreatmentId = t.TreatmentId,
                    TreatmentTitle = t.Treatment != null ? t.Treatment.Title : null,
                    Title = t.Title,
                    Body = t.Body,
                    TriggerType = t.TriggerType,
                    SendDelayMinutes = t.SendDelayMinutes,
                    IsActive = t.IsActive,
                    SmsType = t.SmsType,
                    IsDefaultChecked = t.IsDefaultChecked,
                    CreatedAt = t.CreatedAt,
                })
                .ToListAsync();
        }

        public async Task<SmsTemplateDto> SaveTemplateAsync(SaveSmsTemplateRequest req)
        {
            ApiSalonyar.Models.SmsTemplate t;

            if (req.SmsTemplateId > 0)
            {
                t = await _context.SmsTemplates.FindAsync(req.SmsTemplateId)
                    ?? throw new Exception("قالب یافت نشد");
            }
            else
            {
                t = new ApiSalonyar.Models.SmsTemplate
                {
                    BranchId = req.BranchId,
                    CreatedAt = DateTime.UtcNow
                };
                _context.SmsTemplates.Add(t);
            }

            t.TreatmentId = req.TreatmentId;
            t.Title = req.Title;
            t.Body = req.Body;
            t.TriggerType = req.TriggerType;
            t.SendDelayMinutes = req.SendDelayMinutes;
            t.IsActive = req.IsActive;
            t.SmsType = req.SmsType;
            // تیک پیش‌فرض فقط برای قالب‌های «بعد از رزرو» معنی دارد
            t.IsDefaultChecked = req.TriggerType == "AFTER_RESERVATION" && req.IsDefaultChecked;

            await _context.SaveChangesAsync();

            return await _context.SmsTemplates
                .Where(x => x.SmsTemplateId == t.SmsTemplateId)
                .Select(x => new SmsTemplateDto
                {
                    SmsTemplateId = x.SmsTemplateId,
                    BranchId = x.BranchId,
                    TreatmentId = x.TreatmentId,
                    Title = x.Title,
                    Body = x.Body,
                    TriggerType = x.TriggerType,
                    SendDelayMinutes = x.SendDelayMinutes,
                    IsActive = x.IsActive,
                    SmsType = x.SmsType,
                    IsDefaultChecked = x.IsDefaultChecked,
                    CreatedAt = x.CreatedAt,
                })
                .FirstAsync();
        }

        public async Task DeleteTemplateAsync(int templateId)
        {
            var t = await _context.SmsTemplates.FindAsync(templateId);
            if (t != null)
            {
                t.IsDeleted = true;
                await _context.SaveChangesAsync();
            }
        }

        // ── Build message ─────────────────────────────────────────
        private async Task<(string mobile, string body)> BuildMessageAsync(
            int reservationId, int templateId)
        {
            var res = await _context.RoomReservations
                .Include(r => r.Patient)
                .Include(r => r.Treatment)
                .Include(r => r.Room).ThenInclude(r => r.Branch)
                .FirstOrDefaultAsync(r => r.ReservationId == reservationId)
                ?? throw new Exception("رزرو یافت نشد");

            var tmpl = await _context.SmsTemplates.FindAsync(templateId)
                ?? throw new Exception("قالب یافت نشد");

            var jalali = ToJalali(res.ReservationDate);
            var timeStr = FormatTime(res.StartTime);

            var body = tmpl.Body
                .Replace("{نام}", res.Patient?.FirstName ?? "")
                .Replace("{نام_خانوادگی}", res.Patient?.LastName ?? "")
                .Replace("{موبایل}", res.Patient?.Mobile ?? "")
                .Replace("{خدمت}", res.Treatment?.Title ?? "")
                .Replace("{تاریخ}", jalali)
                .Replace("{ساعت}", timeStr)
                .Replace("{کلینیک}", res.Room?.Branch?.Title ?? "");

            return (NormalizeMobile(res.Patient?.Mobile), body);
        }

        public async Task<PreviewTemplateResult> PreviewTemplateAsync(
            int reservationId, int templateId)
        {
            var (mobile, body) = await BuildMessageAsync(reservationId, templateId);
            return new PreviewTemplateResult { Mobile = mobile, Body = body };
        }

        // ── Send after reservation ────────────────────────────────
        public async Task<string> SendAfterReservationAsync(
            SendAfterReservationRequest req, int userId)
        {
            _log.LogInformation("SMS▶ شروع | ReservationId={R} TemplateId={T} SendNow={S} UserId={U}",
                req.ReservationId, req.TemplateId, req.SendNow, userId);

            SmsSettings settings;
            try
            {
                settings = await GetActiveSettingsForReservationAsync(req.ReservationId);
                _log.LogInformation("SMS▶ تنظیمات OK | BranchId={B} IsEnabled={E}",
                    settings.BranchId, settings.IsEnabled);
            }
            catch (Exception ex)
            {
                _log.LogError("SMS✗ GetActiveSettings خطا: {M}", ex.Message);
                throw;
            }

            string mobile, body;
            try
            {
                (mobile, body) = await BuildMessageAsync(req.ReservationId, req.TemplateId);
                // متن ویرایش‌شده در مودال (اگر فرستاده شده) جایگزین متن قالب می‌شود
                if (!string.IsNullOrWhiteSpace(req.Body)) body = req.Body;
                _log.LogInformation("SMS▶ پیام OK | Mobile={M} BodyLength={L}",
                    mobile, body?.Length ?? 0);
            }
            catch (Exception ex)
            {
                _log.LogError("SMS✗ BuildMessage خطا: {M}", ex.Message);
                throw;
            }

            var tmpl = await _context.SmsTemplates.FindAsync(req.TemplateId);
            _log.LogInformation("SMS▶ قالب: {T}", tmpl == null ? "NULL" : tmpl.Title);

            if (string.IsNullOrEmpty(mobile))
                throw new Exception("شماره موبایل مراجعه‌کننده ثبت نشده");

            var scheduledAt = req.SendNow
                ? DateTime.UtcNow
                : DateTime.UtcNow.AddMinutes(tmpl?.SendDelayMinutes ?? 0);

            _log.LogInformation("SMS▶ زمان ارسال: {T} (SendNow={S})", scheduledAt, req.SendNow);

            if (scheduledAt <= DateTime.UtcNow.AddSeconds(30))
            {
                _log.LogInformation("SMS▶ ارسال مستقیم...");
                try
                {
                    var result = await SendDirectAndLogAsync(
                        settings, mobile, body,
                        req.ReservationId, null,
                        tmpl?.SmsType ?? "TRANSACTIONAL", userId);
                    _log.LogInformation("SMS▶ نتیجه: {R}", result);
                    return result;
                }
                catch (Exception ex)
                {
                    _log.LogError("SMS✗ SendDirectAndLog خطا: {M}", ex.Message);
                    throw;
                }
            }

            _log.LogInformation("SMS▶ افزودن به صف...");
            await EnqueueAsync(settings.BranchId, mobile, body,
                null, req.ReservationId, req.TemplateId, scheduledAt);
            await _context.SaveChangesAsync();
            return "queued";
        }

        // ── Bulk send ─────────────────────────────────────────────
        public async Task<string> BulkSendAsync(BulkSendRequest req, int userId)
        {
            var settings = await _context.SmsSettings
                .FirstOrDefaultAsync(s => s.BranchId == req.BranchId && s.IsEnabled)
                ?? throw new Exception("پیامک برای این شعبه فعال نیست");

            var query = _context.Patients
                .Where(p => p.BranchId == req.BranchId && p.Mobile != null && !p.IsDeleted);

            if (req.PatientIds != null && req.PatientIds.Count > 0)
                query = query.Where(p => req.PatientIds.Contains(p.PatientId));

            var patients = await query
                .Select(p => new { p.PatientId, p.Mobile })
                .ToListAsync();

            var targets = patients
                .Select(p => (p.PatientId, mobile: NormalizeMobile(p.Mobile)))
                .Where(p => !string.IsNullOrEmpty(p.mobile))
                .ToList();

            if (targets.Count == 0)
                throw new Exception("هیچ شماره‌ای یافت نشد");

            var scheduledAt = req.SendNow
                ? DateTime.UtcNow
                : (req.ScheduledAt ?? DateTime.UtcNow);

            foreach (var (patientId, mobile) in targets)
                await EnqueueAsync(req.BranchId, mobile, req.Body,
                    patientId, null, null, scheduledAt);

            await _context.SaveChangesAsync();
            return $"queued:{targets.Count}";
        }

        // ── ارسال تکی (کارت هدیه و ...) ──────────────────────────
        public async Task<string> SendSingleAsync(int branchId, string mobile, string body, int userId, string smsType = "MANUAL")
        {
            var settings = await _context.SmsSettings
                .FirstOrDefaultAsync(s => s.BranchId == branchId && s.IsEnabled)
                ?? throw new Exception("پیامک برای این شعبه فعال نیست");

            var normalized = NormalizeMobile(mobile);
            if (string.IsNullOrEmpty(normalized))
                throw new Exception("شماره موبایل گیرنده معتبر نیست");
            if (string.IsNullOrWhiteSpace(body))
                throw new Exception("متن پیامک خالی است");

            return await SendDirectAndLogAsync(settings, normalized, body, null, null, smsType, userId);
        }

        // ── Queue ─────────────────────────────────────────────────
        public async Task<List<SmsQueueDto>> GetQueueAsync(int branchId)
        {
            return await _context.SmsQueue
                .Where(q => q.BranchId == branchId && q.Status == "PENDING")
                .OrderBy(q => q.ScheduledAt)
                .Select(q => new SmsQueueDto
                {
                    SmsQueueId = q.SmsQueueId,
                    Mobile = q.Mobile,
                    Body = q.Body,
                    ScheduledAt = q.ScheduledAt,
                    Status = q.Status,
                    RetryCount = q.RetryCount,
                    ErrorMessage = q.ErrorMessage,
                    PatientId = q.PatientId,
                    PatientName = q.Patient != null
                        ? $"{q.Patient.FirstName} {q.Patient.LastName}".Trim() : null,
                    ReservationId = q.ReservationId,
                })
                .ToListAsync();
        }

        public async Task CancelQueueItemAsync(int queueId)
        {
            var item = await _context.SmsQueue.FindAsync(queueId);
            if (item?.Status == "PENDING")
            {
                item.Status = "CANCELLED";
                await _context.SaveChangesAsync();
            }
        }

        // ── Logs ──────────────────────────────────────────────────
        public async Task<SmsLogPagedResult> GetLogsAsync(SmsLogFilter f)
        {
            var q = _context.SmsLogs.AsQueryable();

            if (f.BranchId.HasValue) q = q.Where(l => l.BranchId == f.BranchId);
            if (f.PatientId.HasValue) q = q.Where(l => l.PatientId == f.PatientId);
            if (f.ReservationId.HasValue) q = q.Where(l => l.ReservationId == f.ReservationId);
            if (!string.IsNullOrEmpty(f.Status)) q = q.Where(l => l.Status == f.Status);
            if (f.FromDate.HasValue) q = q.Where(l => l.SentAt >= f.FromDate);
            if (f.ToDate.HasValue) q = q.Where(l => l.SentAt <= f.ToDate);

            var total = await q.CountAsync();
            var items = await q
                .OrderByDescending(l => l.SentAt)
                .Skip((f.Page - 1) * f.PageSize)
                .Take(f.PageSize)
                .Select(l => new SmsLogDto
                {
                    SmsLogId = l.SmsLogId,
                    BranchId = l.BranchId,
                    PatientId = l.PatientId,
                    PatientName = l.Patient != null
                        ? $"{l.Patient.FirstName} {l.Patient.LastName}".Trim() : null,
                    ReservationId = l.ReservationId,
                    Mobile = l.Mobile,
                    Body = l.Body,
                    SentAt = l.SentAt,
                    Status = l.Status,
                    ProviderResponse = l.ProviderResponse,
                    ErrorMessage = l.ErrorMessage,
                    SmsType = l.SmsType,
                })
                .ToListAsync();

            return new SmsLogPagedResult
            {
                Items = items,
                TotalCount = total,
                Page = f.Page,
                PageSize = f.PageSize,
            };
        }

        // ── Background: Process Queue ─────────────────────────────
        public async Task ProcessQueueAsync()
        {
            var items = await _context.SmsQueue
                .Where(q => q.Status == "PENDING"
                         && q.ScheduledAt <= DateTime.UtcNow
                         && q.RetryCount < 3)
                .Take(50)
                .ToListAsync();

            foreach (var item in items)
            {
                try
                {
                    var settings = await _context.SmsSettings
                        .FirstOrDefaultAsync(s => s.BranchId == item.BranchId && s.IsEnabled);
                    if (settings == null) continue;

                    var resp = await CallMeliPayamakAsync(
                        settings.Username, settings.Password, settings.SenderNumber,
                        new[] { item.Mobile }, item.Body);

                    item.Status = (resp?.RetStatus == 1) ? "SENT" : "FAILED";
                    item.LastAttemptAt = DateTime.UtcNow;
                    item.ErrorMessage = resp?.StrRetStatus;

                    _context.SmsLogs.Add(new ApiSalonyar.Models.SmsLog
                    {
                        QueueId = item.SmsQueueId,
                        BranchId = item.BranchId,
                        PatientId = item.PatientId,
                        ReservationId = item.ReservationId,
                        Mobile = item.Mobile,
                        Body = item.Body,
                        Status = item.Status,
                        SmsType = "TRANSACTIONAL",
                        ProviderResponse = resp?.StrRetStatus,
                        ErrorMessage = item.Status == "FAILED" ? resp?.StrRetStatus : null,
                        SentAt = DateTime.UtcNow,
                        CreatedAt = DateTime.UtcNow,
                    });
                }
                catch (Exception ex)
                {
                    item.RetryCount++;
                    item.LastAttemptAt = DateTime.UtcNow;
                    item.ErrorMessage = ex.Message;
                    _log.LogError(ex, "SMS queue item {id} failed", item.SmsQueueId);
                }
            }

            await _context.SaveChangesAsync();
        }

        // ── Background: Schedule Reminders ───────────────────────
        public async Task ScheduleRemindersAsync()
        {
            var settingsList = await _context.SmsSettings
                .Where(s => s.IsEnabled && s.EnableReminder)
                .ToListAsync();

            foreach (var settings in settingsList)
            {
                var templates = await _context.SmsTemplates
                    .Where(t => t.BranchId == settings.BranchId
                             && t.TriggerType == "REMINDER"
                             && t.IsActive && !t.IsDeleted)
                    .ToListAsync();

                if (!templates.Any()) continue;

                var from = DateTime.UtcNow.Date.AddDays(1);
                var to = from.AddDays(1);

                var reservations = await _context.RoomReservations
                    .Include(r => r.Patient)
                    .Include(r => r.Treatment)
                    .Include(r => r.Room).ThenInclude(r => r.Branch)
                    .Where(r => r.Room.BranchId == settings.BranchId
                             && r.ReservationDate >= from
                             && r.ReservationDate < to
                             && r.Patient.Mobile != null)
                    .ToListAsync();

                foreach (var res in reservations)
                    foreach (var tmpl in templates)
                    {
                        var alreadyQueued = await _context.SmsQueue.AnyAsync(
                            q => q.ReservationId == res.ReservationId
                              && q.TemplateId == tmpl.SmsTemplateId
                              && q.Status != "CANCELLED");
                        if (alreadyQueued) continue;

                        var jalali = ToJalali(res.ReservationDate);
                        var timeStr = FormatTime(res.StartTime);

                        var body = tmpl.Body
                            .Replace("{نام}", res.Patient?.FirstName ?? "")
                            .Replace("{نام_خانوادگی}", res.Patient?.LastName ?? "")
                            .Replace("{خدمت}", res.Treatment?.Title ?? "")
                            .Replace("{تاریخ}", jalali)
                            .Replace("{ساعت}", timeStr)
                            .Replace("{کلینیک}", res.Room?.Branch?.Title ?? "");

                        var sendAt = res.ReservationDate
                            .Add(res.StartTime)
                            .AddMinutes(tmpl.SendDelayMinutes);

                        if (sendAt < DateTime.UtcNow) continue;

                        await EnqueueAsync(settings.BranchId,
                            NormalizeMobile(res.Patient.Mobile), body,
                            res.PatientId, res.ReservationId,
                            tmpl.SmsTemplateId, sendAt);
                    }
            }

            await _context.SaveChangesAsync();
        }

        // ── Helpers ───────────────────────────────────────────────
        private async Task EnqueueAsync(
            int branchId, string mobile, string body,
            int? patientId, int? reservationId, int? templateId,
            DateTime scheduledAt)
        {
            _context.SmsQueue.Add(new ApiSalonyar.Models.SmsQueue
            {
                BranchId = branchId,
                PatientId = patientId,
                ReservationId = reservationId,
                TemplateId = templateId,
                Mobile = mobile,
                Body = body,
                ScheduledAt = scheduledAt,
                Status = "PENDING",
                CreatedAt = DateTime.UtcNow,
            });
        }

        private async Task<string> SendDirectAndLogAsync(
            SmsSettings settings, string mobile, string body,
            int? reservationId, int? patientId,
            string smsType, int userId)
        {
            MeliPayamakResponse resp = null;
            var status = "FAILED";
            try
            {
                resp = await CallMeliPayamakAsync(
                    settings.Username, settings.Password, settings.SenderNumber,
                    new[] { mobile }, body);
                status = (resp?.RetStatus == 1) ? "SENT" : "FAILED";
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Direct SMS send failed");
            }

            _context.SmsLogs.Add(new ApiSalonyar.Models.SmsLog
            {
                BranchId = settings.BranchId,
                PatientId = patientId,
                ReservationId = reservationId,
                Mobile = mobile,
                Body = body,
                Status = status,
                SmsType = smsType,
                ProviderResponse = resp?.StrRetStatus,
                ErrorMessage = status == "FAILED" ? resp?.StrRetStatus : null,
                CreatedByUserId = userId > 0 ? userId : (int?)null,
                SentAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
            });

            await _context.SaveChangesAsync();
            return status;
        }

        private async Task<SmsSettings> GetActiveSettingsForReservationAsync(int reservationId)
        {
            var res = await _context.RoomReservations
                .Include(r => r.Room)
                .FirstOrDefaultAsync(r => r.ReservationId == reservationId)
                ?? throw new Exception("رزرو یافت نشد");

            return await _context.SmsSettings
                .FirstOrDefaultAsync(s => s.BranchId == res.Room.BranchId && s.IsEnabled)
                ?? throw new Exception("پیامک برای این شعبه فعال نیست");
        }

        // ── MeliPayamak REST API ──────────────────────────────────
        private async Task<MeliPayamakResponse> CallMeliPayamakAsync(
            string username, string password, string from,
            string[] to, string text)
        {
            to = to.Select(n => n.StartsWith("98") ? "0" + n.Substring(2) : n).ToArray();
            var toStr = string.Join(",", to);

            var payload = new
            {
                username,
                password,
                from,
                to = toStr,      // string، نه آرایه
                text,
                isflash = false,
            };

            var json = JsonSerializer.Serialize(payload);
            _log.LogInformation("SMS▶ Payload: {J}", json);
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            var client = _http.CreateClient();
            var response = await client.PostAsync(API_URL, content);
            var responseBody = await response.Content.ReadAsStringAsync();
            _log.LogInformation("SMS▶ Response Body: {B}", responseBody);
            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException($"ملی‌پیامک {(int)response.StatusCode}: {responseBody}");
            return JsonSerializer.Deserialize<MeliPayamakResponse>(responseBody,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }

        // ── Jalali / Time helpers ────────────────────────────────
        private static string ToJalali(DateTime dt)
        {
            var pc = new System.Globalization.PersianCalendar();
            return $"{pc.GetYear(dt)}/{pc.GetMonth(dt):00}/{pc.GetDayOfMonth(dt):00}";
        }

        private static string FormatTime(TimeSpan time)
            => $"{(int)time.TotalHours:00}:{time.Minutes:00}";

        private static string NormalizeMobile(string mobile)
        {
            if (string.IsNullOrEmpty(mobile)) return null;
            // تبدیل ارقام فارسی/عربی به انگلیسی
            var sb = new StringBuilder();
            foreach (var ch in mobile)
            {
                if (ch >= '۰' && ch <= '۹') sb.Append((char)('0' + (ch - '۰')));
                else if (ch >= '٠' && ch <= '٩') sb.Append((char)('0' + (ch - '٠')));
                else sb.Append(ch);
            }
            mobile = sb.ToString().Trim().Replace("-", "").Replace(" ", "");
            if (mobile.StartsWith("+")) mobile = mobile.Substring(1);
            if (mobile.StartsWith("0")) mobile = "98" + mobile.Substring(1);
            if (!mobile.StartsWith("98")) mobile = "98" + mobile;
            return mobile;
        }
    }
}
