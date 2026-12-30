-- ═══════════════════════════════════════════════════════════════
-- کاتالوگ کامل کدهای دسترسی + دادن همه‌ی دسترسی‌ها به admin
-- قابل اجرای چندباره است (فقط ردیف‌های ناموجود اضافه می‌شوند).
-- بعد از اجرا: از سیستم خارج و دوباره وارد شوید.
-- ═══════════════════════════════════════════════════════════════
USE ClinicDB;
GO

DECLARE @p TABLE (Code NVARCHAR(100), Title NVARCHAR(200), ModuleName NVARCHAR(100));
INSERT INTO @p (Code, Title, ModuleName) VALUES
 -- داشبورد
 (N'Dashboard.View',               N'مشاهده داشبورد (کل کلینیک)',       N'داشبورد'),
 -- بیماران
 (N'Patient.View',                 N'مشاهده بیماران',                  N'بیماران'),
 (N'Patient.Create',               N'ثبت بیمار',                       N'بیماران'),
 (N'Patient.Edit',                 N'ویرایش بیمار',                    N'بیماران'),
 (N'Patient.Delete',               N'حذف بیمار',                       N'بیماران'),
 (N'Patient.Account',              N'مشاهده طرف حساب بیمار',           N'بیماران'),
 -- رزرو
 (N'Reservation.View',             N'مشاهده همه‌ی رزروها',             N'رزروها'),
 (N'Reservation.ViewOwn',          N'مشاهده فقط رزروهای خودم',         N'رزروها'),
 (N'Reservation.Create',           N'ثبت رزرو',                        N'رزروها'),
 (N'Reservation.Edit',             N'ویرایش رزرو',                     N'رزروها'),
 (N'Reservation.Delete',           N'حذف رزرو',                        N'رزروها'),
 (N'ReservationDuration.Report',   N'ثبت مدت واقعی ماساژ (خودم)',      N'رزروها'),
 (N'ReservationDuration.Approve',  N'تأیید/اصلاح مدت واقعی (مدیر)',    N'رزروها'),
 -- مراجعات
 (N'Visit.View',                   N'مشاهده پرونده مراجعات',           N'مراجعات'),
 (N'Visit.Create',                 N'ثبت مراجعه',                      N'مراجعات'),
 (N'Visit.Edit',                   N'ویرایش مراجعه',                   N'مراجعات'),
 (N'Visit.Delete',                 N'حذف مراجعه',                      N'مراجعات'),
 -- اتاق‌ها
 (N'Room.View',                    N'مشاهده اتاق‌ها',                  N'اتاق‌ها'),
 (N'Room.Manage',                  N'مدیریت اتاق‌ها',                  N'اتاق‌ها'),
 -- همکاران
 (N'Staff.View',                   N'مشاهده همکاران',                  N'همکاران'),
 (N'Staff.Create',                 N'ثبت همکار',                       N'همکاران'),
 (N'Staff.Edit',                   N'ویرایش همکار',                    N'همکاران'),
 (N'Staff.Delete',                 N'حذف همکار',                       N'همکاران'),
 (N'Staff.Schedule',               N'مشاهده و ثبت شیفت/تعطیلی',        N'همکاران'),
 -- خدمات
 (N'Treatment.View',               N'مشاهده خدمات و گروه‌های درمانی',  N'خدمات'),
 (N'Treatment.Create',             N'ثبت خدمت',                        N'خدمات'),
 (N'Treatment.Edit',               N'ویرایش خدمت',                     N'خدمات'),
 (N'Treatment.Delete',             N'حذف خدمت',                        N'خدمات'),
 -- رضایت‌نامه
 (N'Consent.View',                 N'مشاهده رضایت‌نامه‌ها',            N'رضایت‌نامه'),
 (N'Consent.Upload',               N'آپلود رضایت‌نامه',                N'رضایت‌نامه'),
 (N'Consent.Delete',               N'حذف رضایت‌نامه',                  N'رضایت‌نامه'),
 -- پکیج
 (N'Package.View',                 N'مشاهده پکیج‌ها',                  N'پکیج‌ها'),
 (N'Package.Create',               N'فروش پکیج',                       N'پکیج‌ها'),
 (N'Package.Edit',                 N'ویرایش پکیج',                     N'پکیج‌ها'),
 (N'Package.Delete',               N'حذف پکیج',                        N'پکیج‌ها'),
 -- کارت هدیه
 (N'GiftCard.View',                N'مشاهده کارت‌های هدیه',            N'کارت هدیه'),
 (N'GiftCard.Manage',              N'ایجاد/ویرایش/استفاده کارت هدیه', N'کارت هدیه'),
 -- حسابداری
 (N'Accounting.View',              N'مشاهده حسابداری',                 N'حسابداری'),
 (N'Accounting.Manage',            N'ثبت پرداخت/هزینه و ویرایش فاکتور', N'حسابداری'),
 -- فروش سازمانی
 (N'Corporate.View',               N'مشاهده فروش سازمانی',             N'سازمانی'),
 (N'Corporate.Manage',             N'مدیریت قرارداد و اعتبار سازمانی', N'سازمانی'),
 -- گزارش‌ها
 (N'Report.View',                  N'مشاهده همه‌ی گزارش‌ها',           N'گزارش‌ها'),
 (N'Report.ViewOwn',               N'مشاهده گزارش عملکرد خودم',        N'گزارش‌ها'),
 -- پیامک
 (N'Sms.View',                     N'مشاهده پنل پیامک',                N'پیامک'),
 (N'Sms.Send',                     N'ارسال پیامک',                     N'پیامک'),
 -- کاربران
 (N'User.View',                    N'مشاهده کاربران و نقش‌ها',         N'کاربران'),
 (N'User.Create',                  N'ثبت کاربر',                       N'کاربران'),
 (N'User.Edit',                    N'ویرایش کاربر و دسترسی',           N'کاربران'),
 (N'User.Delete',                  N'حذف کاربر',                       N'کاربران'),
 -- تنظیمات و لیست قیمت
 (N'Settings.View',                N'مشاهده تنظیمات',                  N'تنظیمات'),
 (N'Settings.Edit',                N'ویرایش تنظیمات',                  N'تنظیمات'),
 (N'PriceList.View',               N'مشاهده لیست قیمت',                N'لیست قیمت');

INSERT INTO [Security].[Permission] ([Code], [Title], [ModuleName])
SELECT p.Code, p.Title, p.ModuleName
FROM @p p
WHERE NOT EXISTS (SELECT 1 FROM [Security].[Permission] x WHERE x.[Code] = p.Code);
GO

-- دادن همه‌ی دسترسی‌ها به admin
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
