-- ═══════════════════════════════════════════════════════════════
-- کارت هدیه — ساخت جدول‌ها و دسترسی‌ها
-- اجرا روی ClinicDB (قابل اجرای چندباره)
-- ═══════════════════════════════════════════════════════════════
USE ClinicDB;
GO

IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = N'Packages')
    EXEC('CREATE SCHEMA [Packages]');
GO

IF OBJECT_ID(N'[Packages].[GiftCard]', N'U') IS NULL
BEGIN
    CREATE TABLE [Packages].[GiftCard] (
        [GiftCardId]         INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [BranchId]           INT NOT NULL CONSTRAINT DF_GiftCard_Branch DEFAULT (1),
        [Code]               NVARCHAR(40) NOT NULL,
        [SenderPatientId]    INT NULL,
        [SenderName]         NVARCHAR(200) NOT NULL CONSTRAINT DF_GiftCard_SenderName DEFAULT (N''),
        [SenderMobile]       NVARCHAR(30) NULL,
        [RecipientPatientId] INT NULL,
        [RecipientName]      NVARCHAR(200) NOT NULL CONSTRAINT DF_GiftCard_RecipientName DEFAULT (N''),
        [RecipientMobile]    NVARCHAR(30) NULL,
        [CardType]           NVARCHAR(20) NOT NULL CONSTRAINT DF_GiftCard_CardType DEFAULT (N'SERVICE'),
        [Title]              NVARCHAR(200) NULL,
        [Subtitle]           NVARCHAR(400) NULL,
        [Message]            NVARCHAR(1000) NULL,
        [MusicUrl]           NVARCHAR(500) NULL,
        [CustomTexts]        NVARCHAR(MAX) NULL,
        [Amount]             DECIMAL(18,0) NULL,
        [RemainingAmount]    DECIMAL(18,0) NULL,
        [UsageMode]          NVARCHAR(20) NOT NULL CONSTRAINT DF_GiftCard_UsageMode DEFAULT (N'SINGLE'),
        [ExpiresAt]          DATETIME2 NULL,
        [SentAt]             DATETIME2 NULL,
        [ViewedAt]           DATETIME2 NULL,
        [ViewCount]          INT NOT NULL CONSTRAINT DF_GiftCard_ViewCount DEFAULT (0),
        [UsedAt]             DATETIME2 NULL,
        [UsedCount]          INT NOT NULL CONSTRAINT DF_GiftCard_UsedCount DEFAULT (0),
        [CreatedByUserId]    INT NULL,
        [Notes]              NVARCHAR(1000) NULL,
        [CreatedAt]          DATETIME2 NOT NULL CONSTRAINT DF_GiftCard_CreatedAt DEFAULT (SYSDATETIME()),
        [IsDeleted]          BIT NOT NULL CONSTRAINT DF_GiftCard_IsDeleted DEFAULT (0)
    );

    CREATE UNIQUE INDEX UX_GiftCard_Code ON [Packages].[GiftCard]([Code]);
    CREATE INDEX IX_GiftCard_RecipientPatient ON [Packages].[GiftCard]([RecipientPatientId]);
    CREATE INDEX IX_GiftCard_SenderPatient ON [Packages].[GiftCard]([SenderPatientId]);
END
GO

IF OBJECT_ID(N'[Packages].[GiftCardItem]', N'U') IS NULL
BEGIN
    CREATE TABLE [Packages].[GiftCardItem] (
        [GiftCardItemId] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [GiftCardId]     INT NOT NULL,
        [TreatmentId]    INT NULL,
        [Title]          NVARCHAR(300) NOT NULL CONSTRAINT DF_GiftCardItem_Title DEFAULT (N''),
        [Quantity]       INT NOT NULL CONSTRAINT DF_GiftCardItem_Quantity DEFAULT (1),
        [UnitPrice]      DECIMAL(18,0) NULL,
        [IsUsed]         BIT NOT NULL CONSTRAINT DF_GiftCardItem_IsUsed DEFAULT (0),
        [UsedAt]         DATETIME2 NULL,
        CONSTRAINT FK_GiftCardItem_GiftCard FOREIGN KEY ([GiftCardId])
            REFERENCES [Packages].[GiftCard]([GiftCardId]) ON DELETE CASCADE
    );
END
GO

IF OBJECT_ID(N'[Packages].[GiftCardUsage]', N'U') IS NULL
BEGIN
    CREATE TABLE [Packages].[GiftCardUsage] (
        [GiftCardUsageId] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [GiftCardId]      INT NOT NULL,
        [GiftCardItemId]  INT NULL,
        [Amount]          DECIMAL(18,0) NULL,
        [ReservationId]   INT NULL,
        [VisitId]         INT NULL,
        [PatientId]       INT NULL,
        [Note]            NVARCHAR(500) NULL,
        [CreatedAt]       DATETIME2 NOT NULL CONSTRAINT DF_GiftCardUsage_CreatedAt DEFAULT (SYSDATETIME()),
        CONSTRAINT FK_GiftCardUsage_GiftCard FOREIGN KEY ([GiftCardId])
            REFERENCES [Packages].[GiftCard]([GiftCardId]) ON DELETE CASCADE
    );
END
GO

-- دسترسی‌ها
IF NOT EXISTS (SELECT 1 FROM [Security].[Permission] WHERE [Code] = N'GiftCard.View')
    INSERT INTO [Security].[Permission] ([Code], [Title], [ModuleName])
    VALUES (N'GiftCard.View', N'مشاهده کارت‌های هدیه', N'کارت هدیه');

IF NOT EXISTS (SELECT 1 FROM [Security].[Permission] WHERE [Code] = N'GiftCard.Manage')
    INSERT INTO [Security].[Permission] ([Code], [Title], [ModuleName])
    VALUES (N'GiftCard.Manage', N'ایجاد/ویرایش/استفاده کارت هدیه', N'کارت هدیه');

-- دادن به admin
INSERT INTO [Security].[UserPermission] ([UserId], [PermissionId], [IsGranted])
SELECT u.[UserId], perm.[PermissionId], 1
FROM [Security].[User] u
CROSS JOIN [Security].[Permission] perm
WHERE u.[Username] = N'admin'
  AND perm.[Code] IN (N'GiftCard.View', N'GiftCard.Manage')
  AND NOT EXISTS (
      SELECT 1 FROM [Security].[UserPermission] up
      WHERE up.[UserId] = u.[UserId] AND up.[PermissionId] = perm.[PermissionId]
  );
GO
