using System;
using System.Collections.Generic;

namespace ApiSalonyar.Controllers.Sms
{
    // ── Settings ─────────────────────────────────────────────────
    public class SmsSettingsDto
    {
        public int    SmsSettingsId          { get; set; }
        public int    BranchId               { get; set; }
        public string Username               { get; set; }
        public string Password               { get; set; }
        public string SenderNumber           { get; set; }
        public bool   IsEnabled              { get; set; }
        public bool   EnableAfterReservation { get; set; }
        public bool   EnableReminder         { get; set; }
        public int    ReminderHoursBefore    { get; set; }
    }

    public class SaveSmsSettingsRequest
    {
        public int    BranchId               { get; set; }
        public string Username               { get; set; }
        public string Password               { get; set; }
        public string SenderNumber           { get; set; }
        public bool   IsEnabled              { get; set; }
        public bool   EnableAfterReservation { get; set; }
        public bool   EnableReminder         { get; set; }
        public int    ReminderHoursBefore    { get; set; }
    }

    // ── Templates ────────────────────────────────────────────────
    public class SmsTemplateDto
    {
        public int      SmsTemplateId    { get; set; }
        public int      BranchId         { get; set; }
        public int?     TreatmentId      { get; set; }
        public string   TreatmentTitle   { get; set; }
        public string   Title            { get; set; }
        public string   Body             { get; set; }
        public string   TriggerType      { get; set; }
        public int      SendDelayMinutes { get; set; }
        public bool     IsActive         { get; set; }
        public string   SmsType          { get; set; }
        public bool     IsDefaultChecked { get; set; }
        public DateTime CreatedAt        { get; set; }
    }

    public class SaveSmsTemplateRequest
    {
        public int    SmsTemplateId    { get; set; }
        public int    BranchId         { get; set; }
        public int?   TreatmentId      { get; set; }
        public string Title            { get; set; }
        public string Body             { get; set; }
        public string TriggerType      { get; set; }
        public int    SendDelayMinutes { get; set; }
        public bool   IsActive         { get; set; }
        public string SmsType          { get; set; }
        public bool   IsDefaultChecked { get; set; }
    }

    // ── Logs ─────────────────────────────────────────────────────
    public class SmsLogDto
    {
        public int      SmsLogId         { get; set; }
        public int      BranchId         { get; set; }
        public int?     PatientId        { get; set; }
        public string   PatientName      { get; set; }
        public int?     ReservationId    { get; set; }
        public string   Mobile           { get; set; }
        public string   Body             { get; set; }
        public DateTime SentAt           { get; set; }
        public string   Status           { get; set; }
        public string   ProviderResponse { get; set; }
        public string   ErrorMessage     { get; set; }
        public string   SmsType          { get; set; }
    }

    public class SmsLogFilter
    {
        public int?      BranchId      { get; set; }
        public int?      PatientId     { get; set; }
        public int?      ReservationId { get; set; }
        public string    Status        { get; set; }
        public DateTime? FromDate      { get; set; }
        public DateTime? ToDate        { get; set; }
        public int       Page          { get; set; } = 1;
        public int       PageSize      { get; set; } = 50;
    }

    public class SmsLogPagedResult
    {
        public List<SmsLogDto> Items      { get; set; }
        public int             TotalCount { get; set; }
        public int             Page       { get; set; }
        public int             PageSize   { get; set; }
    }

    // ── Send ─────────────────────────────────────────────────────
    public class SendAfterReservationRequest
    {
        public int ReservationId { get; set; }
        public int TemplateId    { get; set; }
        public bool SendNow       { get; set; }
        public string Body        { get; set; }   // متن نهایی (ویرایش‌شده در مودال) — اگر خالی باشد، متن قالب
    }

    public class BulkSendRequest
    {
        public int         BranchId    { get; set; }
        public List<int>   PatientIds  { get; set; }
        public string      Body        { get; set; }
        public string      SmsType     { get; set; } = "TRANSACTIONAL";
        public bool        SendNow     { get; set; } = true;
        public DateTime?   ScheduledAt { get; set; }
    }

    public class PreviewTemplateRequest
    {
        public int ReservationId { get; set; }
        public int TemplateId    { get; set; }
    }

    public class PreviewTemplateResult
    {
        public string Mobile { get; set; }
        public string Body   { get; set; }
    }

    // ── Queue ─────────────────────────────────────────────────────
    public class SmsQueueDto
    {
        public int      SmsQueueId    { get; set; }
        public string   Mobile        { get; set; }
        public string   Body          { get; set; }
        public DateTime ScheduledAt   { get; set; }
        public string   Status        { get; set; }
        public int      RetryCount    { get; set; }
        public string   ErrorMessage  { get; set; }
        public int?     PatientId     { get; set; }
        public string   PatientName   { get; set; }
        public int?     ReservationId { get; set; }
    }

    // ── MeliPayamak API Response ──────────────────────────────────
    public class MeliPayamakResponse
    {
        public int    RetStatus    { get; set; }
        public string StrRetStatus { get; set; }
        public string Value        { get; set; }
    }
}
