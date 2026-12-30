-- ============================================================
--  اصلاح اتصال دسترسی‌ها در ClinicDB_2
--  چون PermissionId در دو دیتابیس یکی نیست، اتصال بر اساس Code انجام می‌شود.
--  قابل اجرای چندباره است. فقط روی ClinicDB_2 تغییر می‌دهد.
-- ============================================================
USE [ClinicDB_2];
GO
SET NOCOUNT ON;
GO

-- ۱) هر دسترسی‌ای که در ClinicDB_2 نیست، با کد اضافه شود
INSERT INTO [Security].[Permission] ([Code],[Title],[ModuleName])
SELECT p1.[Code], p1.[Title], p1.[ModuleName]
FROM [ClinicDB].[Security].[Permission] p1
WHERE NOT EXISTS (
    SELECT 1 FROM [ClinicDB_2].[Security].[Permission] p2 WHERE p2.[Code] = p1.[Code]
);
GO

-- ۲) دسترسی‌های نقش‌ها بر اساس Code
INSERT INTO [Security].[RolePermission] ([RoleId],[PermissionId])
SELECT rp.[RoleId], p2.[PermissionId]
FROM [ClinicDB].[Security].[RolePermission] rp
JOIN [ClinicDB].[Security].[Permission] p1 ON p1.[PermissionId] = rp.[PermissionId]
JOIN [ClinicDB_2].[Security].[Permission] p2 ON p2.[Code] = p1.[Code]
WHERE NOT EXISTS (
    SELECT 1 FROM [ClinicDB_2].[Security].[RolePermission] x
    WHERE x.[RoleId] = rp.[RoleId] AND x.[PermissionId] = p2.[PermissionId]
);
GO

-- ۳) دسترسی‌های مستقیم کاربران بر اساس Code
INSERT INTO [Security].[UserPermission] ([UserId],[PermissionId],[IsGranted])
SELECT up.[UserId], p2.[PermissionId], up.[IsGranted]
FROM [ClinicDB].[Security].[UserPermission] up
JOIN [ClinicDB].[Security].[Permission] p1 ON p1.[PermissionId] = up.[PermissionId]
JOIN [ClinicDB_2].[Security].[Permission] p2 ON p2.[Code] = p1.[Code]
WHERE NOT EXISTS (
    SELECT 1 FROM [ClinicDB_2].[Security].[UserPermission] x
    WHERE x.[UserId] = up.[UserId] AND x.[PermissionId] = p2.[PermissionId]
);
GO

-- گزارش تعداد
SELECT 'Permission' AS Tbl, COUNT(*) AS Cnt FROM [Security].[Permission]
UNION ALL SELECT 'Role', COUNT(*) FROM [Security].[Role]
UNION ALL SELECT 'RolePermission', COUNT(*) FROM [Security].[RolePermission]
UNION ALL SELECT 'User', COUNT(*) FROM [Security].[User]
UNION ALL SELECT 'UserRole', COUNT(*) FROM [Security].[UserRole]
UNION ALL SELECT 'UserPermission', COUNT(*) FROM [Security].[UserPermission];
GO
