-- ============================================================
-- دسترسی کارت هدیه — اطمینان از وجود کدهای دسترسی و دادن آن‌ها به مدیران
-- روی دیتابیس‌های ClinicDB و ClinicDB_2 اجرا شود. (قابل اجرای چندباره)
-- بعد از اجرا: از سیستم خارج و دوباره وارد شوید تا منو نمایش داده شود.
-- ============================================================
USE [ClinicDB];
GO

IF NOT EXISTS (SELECT 1 FROM [Security].[Permission] WHERE [Code] = N'GiftCard.View')
    INSERT INTO [Security].[Permission] ([Code], [Title], [ModuleName])
    VALUES (N'GiftCard.View', N'مشاهده کارت‌های هدیه', N'کارت هدیه');

IF NOT EXISTS (SELECT 1 FROM [Security].[Permission] WHERE [Code] = N'GiftCard.Manage')
    INSERT INTO [Security].[Permission] ([Code], [Title], [ModuleName])
    VALUES (N'GiftCard.Manage', N'ایجاد/ویرایش/استفاده کارت هدیه', N'کارت هدیه');
GO

-- دادن به کاربر admin
INSERT INTO [Security].[UserPermission] ([UserId], [PermissionId], [IsGranted])
SELECT u.[UserId], p.[PermissionId], 1
FROM [Security].[User] u
CROSS JOIN [Security].[Permission] p
WHERE u.[Username] = N'admin'
  AND p.[Code] IN (N'GiftCard.View', N'GiftCard.Manage')
  AND NOT EXISTS (
      SELECT 1 FROM [Security].[UserPermission] up
      WHERE up.[UserId] = u.[UserId] AND up.[PermissionId] = p.[PermissionId]
  );
GO

-- دادن به نقش‌هایی که دسترسی «مشاهده کاربران» (User.View = نقش مدیر) دارند
INSERT INTO [Security].[RolePermission] ([RoleId], [PermissionId])
SELECT DISTINCT rp.[RoleId], p.[PermissionId]
FROM [Security].[RolePermission] rp
JOIN [Security].[Permission] uv ON uv.[PermissionId] = rp.[PermissionId] AND uv.[Code] = N'User.View'
CROSS JOIN [Security].[Permission] p
WHERE p.[Code] IN (N'GiftCard.View', N'GiftCard.Manage')
  AND NOT EXISTS (
      SELECT 1 FROM [Security].[RolePermission] x
      WHERE x.[RoleId] = rp.[RoleId] AND x.[PermissionId] = p.[PermissionId]
  );
GO

-- دادن به کاربرانی که مستقیم دسترسی User.View دارند (مدیران)
INSERT INTO [Security].[UserPermission] ([UserId], [PermissionId], [IsGranted])
SELECT DISTINCT up.[UserId], p.[PermissionId], 1
FROM [Security].[UserPermission] up
JOIN [Security].[Permission] uv ON uv.[PermissionId] = up.[PermissionId] AND uv.[Code] = N'User.View' AND up.[IsGranted] = 1
CROSS JOIN [Security].[Permission] p
WHERE p.[Code] IN (N'GiftCard.View', N'GiftCard.Manage')
  AND NOT EXISTS (
      SELECT 1 FROM [Security].[UserPermission] x
      WHERE x.[UserId] = up.[UserId] AND x.[PermissionId] = p.[PermissionId]
  );
GO

PRINT 'Done ClinicDB';
GO

USE [ClinicDB_2];
GO

IF NOT EXISTS (SELECT 1 FROM [Security].[Permission] WHERE [Code] = N'GiftCard.View')
    INSERT INTO [Security].[Permission] ([Code], [Title], [ModuleName])
    VALUES (N'GiftCard.View', N'مشاهده کارت‌های هدیه', N'کارت هدیه');

IF NOT EXISTS (SELECT 1 FROM [Security].[Permission] WHERE [Code] = N'GiftCard.Manage')
    INSERT INTO [Security].[Permission] ([Code], [Title], [ModuleName])
    VALUES (N'GiftCard.Manage', N'ایجاد/ویرایش/استفاده کارت هدیه', N'کارت هدیه');
GO

INSERT INTO [Security].[UserPermission] ([UserId], [PermissionId], [IsGranted])
SELECT u.[UserId], p.[PermissionId], 1
FROM [Security].[User] u
CROSS JOIN [Security].[Permission] p
WHERE u.[Username] = N'admin'
  AND p.[Code] IN (N'GiftCard.View', N'GiftCard.Manage')
  AND NOT EXISTS (
      SELECT 1 FROM [Security].[UserPermission] up
      WHERE up.[UserId] = u.[UserId] AND up.[PermissionId] = p.[PermissionId]
  );
GO

INSERT INTO [Security].[RolePermission] ([RoleId], [PermissionId])
SELECT DISTINCT rp.[RoleId], p.[PermissionId]
FROM [Security].[RolePermission] rp
JOIN [Security].[Permission] uv ON uv.[PermissionId] = rp.[PermissionId] AND uv.[Code] = N'User.View'
CROSS JOIN [Security].[Permission] p
WHERE p.[Code] IN (N'GiftCard.View', N'GiftCard.Manage')
  AND NOT EXISTS (
      SELECT 1 FROM [Security].[RolePermission] x
      WHERE x.[RoleId] = rp.[RoleId] AND x.[PermissionId] = p.[PermissionId]
  );
GO

INSERT INTO [Security].[UserPermission] ([UserId], [PermissionId], [IsGranted])
SELECT DISTINCT up.[UserId], p.[PermissionId], 1
FROM [Security].[UserPermission] up
JOIN [Security].[Permission] uv ON uv.[PermissionId] = up.[PermissionId] AND uv.[Code] = N'User.View' AND up.[IsGranted] = 1
CROSS JOIN [Security].[Permission] p
WHERE p.[Code] IN (N'GiftCard.View', N'GiftCard.Manage')
  AND NOT EXISTS (
      SELECT 1 FROM [Security].[UserPermission] x
      WHERE x.[UserId] = up.[UserId] AND x.[PermissionId] = p.[PermissionId]
  );
GO

PRINT 'Done ClinicDB_2';
GO
