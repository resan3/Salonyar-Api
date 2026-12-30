-- افزودن ستون «تیک پیش‌فرض» به قالب‌های پیامک (Notifications.SmsTemplate)
-- یک بار در SSMS روی ClinicDB اجرا شود. اگر ستون قبلاً وجود داشته باشد، خطایی نمی‌دهد.
IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'Notifications.SmsTemplate') AND name = N'IsDefaultChecked'
)
BEGIN
    ALTER TABLE Notifications.SmsTemplate
        ADD IsDefaultChecked BIT NOT NULL CONSTRAINT DF_SmsTemplate_IsDefaultChecked DEFAULT (0);
END
GO
