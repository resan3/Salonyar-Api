-- Base data for branch 2 (ClinicDB_2), generated from ClinicDB
-- Run order: newdb.sql -> GiftCardSetup.sql -> this file
-- A block is skipped if its table already has rows.
USE [ClinicDB_2];
GO
SET NOCOUNT ON;
GO
IF NOT EXISTS (SELECT 1 FROM [Core].[Branch])
BEGIN
  SET IDENTITY_INSERT [Core].[Branch] ON;
  INSERT INTO [Core].[Branch] ([BranchId],[Title],[Address],[Phone],[IsActive],[CreatedAt],[UpdatedAt],[IsDeleted]) VALUES (1, N'Branch 2', NULL, NULL, 1, SYSDATETIME(), NULL, 0);
  SET IDENTITY_INSERT [Core].[Branch] OFF;
END
GO
IF NOT EXISTS (SELECT 1 FROM [Core].[ReservationStatus])
BEGIN
  SET IDENTITY_INSERT [Core].[ReservationStatus] ON;
  INSERT INTO [Core].[ReservationStatus] ([ReservationStatusId],[Title],[ColorHex]) VALUES
  (1, N'در انتظار', N'#EF9F27'),
  (2, N'تایید شده', N'#378ADD'),
  (3, N'انجام شده', N'#639922'),
  (4, N'لغو شده', N'#E24B4A'),
  (5, N'عدم حضور', N'#888780');
  SET IDENTITY_INSERT [Core].[ReservationStatus] OFF;
END
GO
IF NOT EXISTS (SELECT 1 FROM [Core].[Gender])
BEGIN
  SET IDENTITY_INSERT [Core].[Gender] ON;
  INSERT INTO [Core].[Gender] ([GenderId],[Title]) VALUES
  (1, N'مرد'),
  (2, N'زن');
  SET IDENTITY_INSERT [Core].[Gender] OFF;
END
GO
IF NOT EXISTS (SELECT 1 FROM [Core].[MaritalStatus])
BEGIN
  SET IDENTITY_INSERT [Core].[MaritalStatus] ON;
  INSERT INTO [Core].[MaritalStatus] ([MaritalStatusId],[Title]) VALUES
  (1, N'مجرد'),
  (2, N'متاهل');
  SET IDENTITY_INSERT [Core].[MaritalStatus] OFF;
END
GO
IF NOT EXISTS (SELECT 1 FROM [Core].[BloodType])
BEGIN
  SET IDENTITY_INSERT [Core].[BloodType] ON;
  INSERT INTO [Core].[BloodType] ([BloodTypeId],[Title]) VALUES
  (1, N'A+'),
  (2, N'A-'),
  (3, N'B+'),
  (4, N'B-'),
  (5, N'AB+'),
  (6, N'AB-'),
  (7, N'O+'),
  (8, N'O-');
  SET IDENTITY_INSERT [Core].[BloodType] OFF;
END
GO
IF NOT EXISTS (SELECT 1 FROM [Core].[ReferralSource])
BEGIN
  SET IDENTITY_INSERT [Core].[ReferralSource] ON;
  INSERT INTO [Core].[ReferralSource] ([ReferralSourceId],[Title]) VALUES
  (1, N'اینستاگرام'),
  (2, N'معرفی دوست'),
  (3, N'تبلیغات'),
  (4, N'مراجعه مستقیم');
  SET IDENTITY_INSERT [Core].[ReferralSource] OFF;
END
GO
IF NOT EXISTS (SELECT 1 FROM [Core].[Profession])
BEGIN
  SET IDENTITY_INSERT [Core].[Profession] ON;
  INSERT INTO [Core].[Profession] ([ProfessionId],[Title]) VALUES
  (1, N'ماسور'),
  (2, N'فیشیال'),
  (3, N'دکتر');
  SET IDENTITY_INSERT [Core].[Profession] OFF;
END
GO
IF NOT EXISTS (SELECT 1 FROM [Core].[Allergy])
BEGIN
  SET IDENTITY_INSERT [Core].[Allergy] ON;
  INSERT INTO [Core].[Allergy] ([AllergyId],[Title]) VALUES
  (1, N'پنی‌سیلین'),
  (2, N'آسپرین'),
  (3, N'ایبوپروفن'),
  (4, N'سولفا');
  SET IDENTITY_INSERT [Core].[Allergy] OFF;
END
GO
IF NOT EXISTS (SELECT 1 FROM [Core].[Disease])
BEGIN
  SET IDENTITY_INSERT [Core].[Disease] ON;
  INSERT INTO [Core].[Disease] ([DiseaseId],[Title]) VALUES
  (1, N'دیابت'),
  (2, N'فشار خون'),
  (3, N'بیماری قلبی'),
  (4, N'آسم');
  SET IDENTITY_INSERT [Core].[Disease] OFF;
END
GO
IF NOT EXISTS (SELECT 1 FROM [Core].[ClinicSettings])
BEGIN
  SET IDENTITY_INSERT [Core].[ClinicSettings] ON;
  INSERT INTO [Core].[ClinicSettings] ([SettingId],[BranchId],[AutoCreateVisit],[AutoCreateInvoice],[AutoCreateInvoiceOnPackage],[CancelExpiredDays],[AutoCancelExpired],[ShowPaymentInReservation],[UpdatedAt],[UpdatedByUserId]) VALUES
  (1, 1, 0, 0, 1, 15, 0, 0, NULL, NULL);
  SET IDENTITY_INSERT [Core].[ClinicSettings] OFF;
END
GO
IF NOT EXISTS (SELECT 1 FROM [Accounting].[PaymentMethod])
BEGIN
  SET IDENTITY_INSERT [Accounting].[PaymentMethod] ON;
  INSERT INTO [Accounting].[PaymentMethod] ([PaymentMethodId],[Title],[Code],[RequiresCode],[CodeLabel],[Description],[IsActive],[IsDeleted],[CreatedAt],[CommissionRate],[SortOrder]) VALUES
  (1, N'پول نقد', N'CASH', 0, NULL, NULL, 1, 0, '2026-08-31 01:00:02.0069514', 0.00, 0),
  (2, N'کارت به کارت', N'CARD2CARD', 0, NULL, NULL, 1, 0, '2026-08-31 01:00:02.0069514', 0.00, 0),
  (3, N'کارتخوان (POS)', N'POS', 0, NULL, NULL, 1, 0, '2026-08-31 01:00:02.0069514', 0.00, 0),
  (4, N'پول تیکت', N'POOLTICKET', 1, N'کد ۸ رقمی', NULL, 1, 0, '2026-08-31 01:00:02.0069514', 27.00, 0),
  (5, N'سلفیت', N'SELFIE', 1, N'کد تایید پیامک', NULL, 1, 0, '2026-08-31 01:00:02.0069514', 15.00, 0),
  (6, N'گیشه', N'GISHE', 1, N'شماره بیلط', NULL, 1, 0, '2026-08-31 01:00:02.0069514', 15.00, 0),
  (9, N'نوین کارت ', N'NOVINCard', 0, NULL, NULL, 1, 0, '2026-09-23 11:19:28.6263200', 35.00, 0),
  (10, N'بیعانه', N'BYANEH', 0, NULL, NULL, 1, 0, '2026-09-23 11:43:05.4227412', 0.00, 0),
  (11, N'تخفیفان ', N'TAKHFIFAN', 1, N'کد تایید', NULL, 1, 0, '2026-10-07 20:29:42.1806173', 0.00, 0),
  (12, N'گیف کارت', N'GIFCARD', 1, N'کد ', NULL, 1, 0, '2026-10-07 20:45:26.6243000', 0.00, 0);
  SET IDENTITY_INSERT [Accounting].[PaymentMethod] OFF;
END
GO
IF NOT EXISTS (SELECT 1 FROM [Accounting].[ExpenseCategory])
BEGIN
  SET IDENTITY_INSERT [Accounting].[ExpenseCategory] ON;
  INSERT INTO [Accounting].[ExpenseCategory] ([ExpenseCategoryId],[Title],[IsDeleted]) VALUES
  (1, N'اجاره', 0),
  (2, N'حقوق و دستمزد', 0),
  (3, N'خرید تجهیزات', 0),
  (4, N'خرید مواد مصرفی', 0),
  (5, N'آب و برق و گاز', 0),
  (6, N'تبلیغات', 0),
  (7, N'متفرقه', 0);
  SET IDENTITY_INSERT [Accounting].[ExpenseCategory] OFF;
END
GO
IF NOT EXISTS (SELECT 1 FROM [Doc].[ConsentFormType])
BEGIN
  SET IDENTITY_INSERT [Doc].[ConsentFormType] ON;
  INSERT INTO [Doc].[ConsentFormType] ([ConsentFormTypeId],[Title],[TemplatePath]) VALUES
  (1, N'رضایت‌نامه لیزر موهای زائد', NULL),
  (2, N'رضایت‌نامه فیلر و بوتاکس', NULL),
  (3, N'رضایت‌نامه مزوتراپی', NULL),
  (4, N'رضایت‌نامه پی‌آرپی', NULL);
  SET IDENTITY_INSERT [Doc].[ConsentFormType] OFF;
END
GO
