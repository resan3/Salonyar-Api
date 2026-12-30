-- ============================================================
--  خدمات، پرسنل، کاربران و دسترسی‌ها برای شعبه ۲ (ClinicDB_2)
--  داده‌ها از دیتابیس ClinicDB کپی می‌شوند (فقط خواندن از ClinicDB).
--  رمز عبور کاربران کپی نمی‌شود؛ همه کاربران با رمز پیش‌فرض 123456 ساخته می‌شوند.
--  ترتیب اجرا:
--    newdb.sql -> GiftCardSetup.sql -> SeedBaseData_Branch2.sql
--    -> همین فایل -> PermissionCatalog.sql
--  هر بخش اگر جدول مقصد داده داشته باشد نادیده گرفته می‌شود (قابل اجرای چندباره).
-- ============================================================
USE [ClinicDB_2];
GO
SET NOCOUNT ON;
GO

-- ۱) پرسنل (لازم است قبل از کاربران ساخته شود چون User.StaffId به آن ارجاع دارد)
IF NOT EXISTS (SELECT 1 FROM [ClinicDB_2].[Clinic].[Staff])
BEGIN
    SET IDENTITY_INSERT [Clinic].[Staff] ON;
    INSERT INTO [Clinic].[Staff]
        ([StaffId],[BranchId],[FullName],[Mobile],[Email],[Address],[ProfessionId],[Degree],[NationalCode],[HireDate],[IsActive],[CreatedAt],[UpdatedAt],[IsDeleted])
    SELECT
        [StaffId],[BranchId],[FullName],[Mobile],[Email],[Address],[ProfessionId],[Degree],[NationalCode],[HireDate],[IsActive],[CreatedAt],[UpdatedAt],[IsDeleted]
    FROM [ClinicDB].[Clinic].[Staff];
    SET IDENTITY_INSERT [Clinic].[Staff] OFF;
END
GO

-- ۲) گروه‌های خدمات
IF NOT EXISTS (SELECT 1 FROM [ClinicDB_2].[Clinic].[TreatmentGroup])
BEGIN
    SET IDENTITY_INSERT [Clinic].[TreatmentGroup] ON;
    INSERT INTO [Clinic].[TreatmentGroup]
        ([TreatmentGroupId],[Title],[IsActive],[CreatedAt],[UpdatedAt],[IsDeleted])
    SELECT
        [TreatmentGroupId],[Title],[IsActive],[CreatedAt],[UpdatedAt],[IsDeleted]
    FROM [ClinicDB].[Clinic].[TreatmentGroup];
    SET IDENTITY_INSERT [Clinic].[TreatmentGroup] OFF;
END
GO

-- ۳) خدمات
IF NOT EXISTS (SELECT 1 FROM [ClinicDB_2].[Clinic].[Treatment])
BEGIN
    SET IDENTITY_INSERT [Clinic].[Treatment] ON;
    INSERT INTO [Clinic].[Treatment]
        ([TreatmentId],[TreatmentGroupId],[Title],[Price],[IsActive],[CreatedAt],[UpdatedAt],[IsDeleted],[SessionDuration],[UseTimePricing])
    SELECT
        [TreatmentId],[TreatmentGroupId],[Title],[Price],[IsActive],[CreatedAt],[UpdatedAt],[IsDeleted],[SessionDuration],[UseTimePricing]
    FROM [ClinicDB].[Clinic].[Treatment];
    SET IDENTITY_INSERT [Clinic].[Treatment] OFF;
END
GO

-- ۴) قالب‌های پکیج
IF NOT EXISTS (SELECT 1 FROM [ClinicDB_2].[Packages].[PackageTemplate])
BEGIN
    SET IDENTITY_INSERT [Packages].[PackageTemplate] ON;
    INSERT INTO [Packages].[PackageTemplate]
        ([PackageTemplateId],[BranchId],[Title],[PackageType],[TreatmentId],[SessionCount],[CreditAmount],[Price],[ValidityDays],[Description],[IsActive],[IsDeleted],[CreatedAt])
    SELECT
        [PackageTemplateId],[BranchId],[Title],[PackageType],[TreatmentId],[SessionCount],[CreditAmount],[Price],[ValidityDays],[Description],[IsActive],[IsDeleted],[CreatedAt]
    FROM [ClinicDB].[Packages].[PackageTemplate];
    SET IDENTITY_INSERT [Packages].[PackageTemplate] OFF;
END
GO

-- ۵) دسترسی‌ها (Permission)
IF NOT EXISTS (SELECT 1 FROM [ClinicDB_2].[Security].[Permission])
BEGIN
    SET IDENTITY_INSERT [Security].[Permission] ON;
    INSERT INTO [Security].[Permission]
        ([PermissionId],[Code],[Title],[ModuleName])
    SELECT
        [PermissionId],[Code],[Title],[ModuleName]
    FROM [ClinicDB].[Security].[Permission];
    SET IDENTITY_INSERT [Security].[Permission] OFF;
END
GO

-- ۶) نقش‌ها
IF NOT EXISTS (SELECT 1 FROM [ClinicDB_2].[Security].[Role])
BEGIN
    SET IDENTITY_INSERT [Security].[Role] ON;
    INSERT INTO [Security].[Role]
        ([RoleId],[Title])
    SELECT
        [RoleId],[Title]
    FROM [ClinicDB].[Security].[Role];
    SET IDENTITY_INSERT [Security].[Role] OFF;
END
GO

-- ۷) دسترسی‌های نقش‌ها
IF NOT EXISTS (SELECT 1 FROM [ClinicDB_2].[Security].[RolePermission])
BEGIN
    INSERT INTO [Security].[RolePermission] ([RoleId],[PermissionId])
    SELECT [RoleId],[PermissionId]
    FROM [ClinicDB].[Security].[RolePermission];
END
GO

-- ۸) کاربران — رمز همه: 123456
--    (PasswordHash = Base64(SHA256('123456'))، همان فرمت AuthController)
IF NOT EXISTS (SELECT 1 FROM [ClinicDB_2].[Security].[User])
BEGIN
    SET IDENTITY_INSERT [Security].[User] ON;
    INSERT INTO [Security].[User]
        ([UserId],[StaffId],[Username],[PasswordHash],[IsActive],[CreatedAt],[IsDeleted])
    SELECT
        u.[UserId],
        u.[StaffId],
        u.[Username],
        (SELECT CAST(N'' AS XML).value('xs:base64Binary(sql:column("h"))', 'varchar(64)')
         FROM (SELECT HASHBYTES('SHA2_256', CONVERT(varbinary(max), '123456')) AS h) AS x),
        u.[IsActive],
        u.[CreatedAt],
        u.[IsDeleted]
    FROM [ClinicDB].[Security].[User] u;
    SET IDENTITY_INSERT [Security].[User] OFF;
END
GO

-- ۹) نقش‌های کاربران
IF NOT EXISTS (SELECT 1 FROM [ClinicDB_2].[Security].[UserRole])
BEGIN
    INSERT INTO [Security].[UserRole] ([UserId],[RoleId])
    SELECT [UserId],[RoleId]
    FROM [ClinicDB].[Security].[UserRole];
END
GO

-- ۱۰) دسترسی‌های مستقیم کاربران
IF NOT EXISTS (SELECT 1 FROM [ClinicDB_2].[Security].[UserPermission])
BEGIN
    INSERT INTO [Security].[UserPermission] ([UserId],[PermissionId],[IsGranted])
    SELECT [UserId],[PermissionId],[IsGranted]
    FROM [ClinicDB].[Security].[UserPermission];
END
GO

PRINT 'Services, staff, users and security data copied to ClinicDB_2. Default password for all users: 123456';
GO
