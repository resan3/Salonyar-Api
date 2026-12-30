-- ============================================================
-- موبایل مراجعه‌کننده اختیاری شد.
-- ایندکس یکتای UX_Patient_Mobile اجازه ذخیره چند مراجعه‌کننده با
-- موبایل خالی را نمی‌داد (خطای 500).
-- این اسکریپت ایندکس را طوری می‌سازد که فقط موبایل‌های غیرخالی و
-- حذف‌نشده یکتا باشند.
-- روی دیتابیس‌های ClinicDB و ClinicDB_2 اجرا شود.
-- ============================================================
USE [ClinicDB];
GO

DECLARE @idx sysname;
SELECT @idx = i.name
FROM sys.indexes i
JOIN sys.index_columns ic ON i.object_id = ic.object_id AND i.index_id = ic.index_id
JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
WHERE i.object_id = OBJECT_ID('Clinic.Patient')
  AND i.is_unique = 1
  AND i.is_primary_key = 0
  AND c.name = 'Mobile';

IF @idx IS NOT NULL
    EXEC('DROP INDEX [' + @idx + '] ON [Clinic].[Patient];');
GO

CREATE UNIQUE INDEX [UX_Patient_Mobile]
ON [Clinic].[Patient] ([Mobile])
WHERE [IsDeleted] = 0 AND [Mobile] <> N'';
GO

PRINT 'Done ClinicDB';
GO

USE [ClinicDB_2];
GO

DECLARE @idx2 sysname;
SELECT @idx2 = i.name
FROM sys.indexes i
JOIN sys.index_columns ic ON i.object_id = ic.object_id AND i.index_id = ic.index_id
JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
WHERE i.object_id = OBJECT_ID('Clinic.Patient')
  AND i.is_unique = 1
  AND i.is_primary_key = 0
  AND c.name = 'Mobile';

IF @idx2 IS NOT NULL
    EXEC('DROP INDEX [' + @idx2 + '] ON [Clinic].[Patient];');
GO

CREATE UNIQUE INDEX [UX_Patient_Mobile]
ON [Clinic].[Patient] ([Mobile])
WHERE [IsDeleted] = 0 AND [Mobile] <> N'';
GO

PRINT 'Done ClinicDB_2';
