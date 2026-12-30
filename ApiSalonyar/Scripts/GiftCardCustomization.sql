-- ============================================================
-- کارت هدیه — افزودن ستون‌های شخصی‌سازی
-- Title        : عنوان کارت هدیه (مثلاً «روز مرد مبارک»)
-- Subtitle     : زیرعنوان (مثلاً «علی جان روزت مبارک»)
-- MusicUrl     : آدرس موسیقی کارت (خالی = صدای پیش‌فرض، none = بدون موسیقی)
-- CustomTexts  : JSON متن‌های قابل ویرایش داخل کارت
-- روی دیتابیس‌های ClinicDB و ClinicDB_2 اجرا شود. (قابل اجرای چندباره)
-- ⚠️ قبل از دپلوی نسخه جدید بک‌اند این اسکریپت را اجرا کنید.
-- ============================================================
USE [ClinicDB];
GO

IF OBJECT_ID(N'[Packages].[GiftCard]', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'Packages.GiftCard', N'Title') IS NULL
        ALTER TABLE [Packages].[GiftCard] ADD [Title] NVARCHAR(200) NULL;

    IF COL_LENGTH(N'Packages.GiftCard', N'Subtitle') IS NULL
        ALTER TABLE [Packages].[GiftCard] ADD [Subtitle] NVARCHAR(400) NULL;

    IF COL_LENGTH(N'Packages.GiftCard', N'MusicUrl') IS NULL
        ALTER TABLE [Packages].[GiftCard] ADD [MusicUrl] NVARCHAR(500) NULL;

    IF COL_LENGTH(N'Packages.GiftCard', N'CustomTexts') IS NULL
        ALTER TABLE [Packages].[GiftCard] ADD [CustomTexts] NVARCHAR(MAX) NULL;
END
ELSE
    PRINT N'ClinicDB: جدول Packages.GiftCard وجود ندارد — رد شد.';
GO

PRINT 'Done ClinicDB';
GO

USE [ClinicDB_2];
GO

IF OBJECT_ID(N'[Packages].[GiftCard]', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH(N'Packages.GiftCard', N'Title') IS NULL
        ALTER TABLE [Packages].[GiftCard] ADD [Title] NVARCHAR(200) NULL;

    IF COL_LENGTH(N'Packages.GiftCard', N'Subtitle') IS NULL
        ALTER TABLE [Packages].[GiftCard] ADD [Subtitle] NVARCHAR(400) NULL;

    IF COL_LENGTH(N'Packages.GiftCard', N'MusicUrl') IS NULL
        ALTER TABLE [Packages].[GiftCard] ADD [MusicUrl] NVARCHAR(500) NULL;

    IF COL_LENGTH(N'Packages.GiftCard', N'CustomTexts') IS NULL
        ALTER TABLE [Packages].[GiftCard] ADD [CustomTexts] NVARCHAR(MAX) NULL;
END
ELSE
    PRINT N'ClinicDB_2: جدول Packages.GiftCard وجود ندارد — رد شد.';
GO

PRINT 'Done ClinicDB_2';
GO
