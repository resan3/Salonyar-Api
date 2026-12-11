-- ═══════════════════════════════════════════════════════════════
-- کدهای دسترسی منوها + دادن همه‌ی دسترسی‌ها به کاربر admin
-- بعد از اجرا: از سیستم خارج و دوباره وارد شوید.
-- ═══════════════════════════════════════════════════════════════
USE ClinicDB;
GO

DECLARE @p TABLE (Code NVARCHAR(100), Title NVARCHAR(200), ModuleName NVARCHAR(100));
INSERT INTO @p VALUES
 (N'Package.View',                N'مشاهده پکیج‌ها',              N'پکیج‌ها'),
 (N'Accounting.View',             N'مشاهده حسابداری',             N'حسابداری'),
 (N'Corporate.View',              N'مشاهده فروش سازمانی',         N'سازمانی'),
 (N'Sms.View',                    N'مشاهده پنل پیامک',            N'پیامک'),
 (N'Settings.View',               N'مشاهده تنظیمات',              N'تنظیمات'),
 (N'ReservationDuration.Report',  N'ثبت مدت واقعی ماساژ',         N'رزروها');

INSERT INTO [Security].[Permission] ([Code], [Title], [ModuleName])
SELECT p.Code, p.Title, p.ModuleName
FROM @p p
WHERE NOT EXISTS (SELECT 1 FROM [Security].[Permission] x WHERE x.[Code] = p.Code);
GO

-- دادن همه‌ی دسترسی‌ها به admin (فقط ردیف‌های ناموجود اضافه می‌شوند)
INSERT INTO [Security].[UserPermission] ([UserId], [PermissionId], [IsGranted])
SELECT u.[UserId], perm.[PermissionId], 1
FROM [Security].[User] u
CROSS JOIN [Security].[Permission] perm
WHERE u.[Username] = N'admin'
  AND NOT EXISTS (
      SELECT 1 FROM [Security].[UserPermission] up
      WHERE up.[UserId] = u.[UserId] AND up.[PermissionId] = perm.[PermissionId]
  );
GO
