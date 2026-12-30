-- ═══════════════════════════════════════════════════════════════
-- ساخت فاکتور برای پکیج‌هایی که قبلاً بدون فاکتور ثبت شده‌اند
-- مثال: پکیج 2030 خانم حسینی (ثبت‌شده ۱۵ آذر ۱۴۰۵، قبل از فعال شدن صدور فاکتور خودکار)
-- قابل اجرای چندباره: فقط برای پکیج‌های حذف‌نشده‌ای که فاکتور فعال ندارند فاکتور می‌سازد.
-- قبل از اجرا: مقدار @PaymentMethodId را با روش پرداخت واقعی تنظیم کنید.
--   1 = پول نقد، 2 = کارت به کارت، 3 = کارتخوان (POS)، 9 = نوین کارت
-- ═══════════════════════════════════════════════════════════════
USE ClinicDB;
GO
SET QUOTED_IDENTIFIER ON;
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @PaymentMethodId INT = 1; -- ← روش پرداخت را اینجا عوض کنید

BEGIN TRAN;

DECLARE @pp TABLE (
    PatientPackageId INT,
    BranchId         INT,
    PatientId        INT,
    PackageTemplateId INT,
    PaidAmount       DECIMAL(18,2),
    PurchaseDate     DATETIME2,
    CreatedByUserId  INT
);

INSERT INTO @pp (PatientPackageId, BranchId, PatientId, PackageTemplateId, PaidAmount, PurchaseDate, CreatedByUserId)
SELECT pp.PatientPackageId, pp.BranchId, pp.PatientId, pp.PackageTemplateId,
       ISNULL(pp.PaidAmount, 0), pp.PurchaseDate, pp.CreatedByUserId
FROM [Packages].[PatientPackage] pp
WHERE pp.IsDeleted = 0
  AND NOT EXISTS (
      SELECT 1 FROM [Accounting].[Invoice] i
      WHERE i.PatientPackageId = pp.PatientPackageId AND i.IsDeleted = 0
  );

DECLARE @id INT, @branchId INT, @patientId INT, @tmplId INT, @paid DECIMAL(18,2),
        @pdate DATETIME2, @createdBy INT;
DECLARE @title NVARCHAR(300), @type NVARCHAR(20), @credit DECIMAL(18,2), @amount DECIMAL(18,2);
DECLARE @isPaid BIT, @invId INT, @invNum NVARCHAR(20), @seq INT, @dayStart DATETIME2, @dayEnd DATETIME2;

DECLARE cur CURSOR LOCAL FAST_FORWARD FOR
    SELECT PatientPackageId, BranchId, PatientId, PackageTemplateId, PaidAmount, PurchaseDate, CreatedByUserId
    FROM @pp ORDER BY PatientPackageId;
OPEN cur;
FETCH NEXT FROM cur INTO @id, @branchId, @patientId, @tmplId, @paid, @pdate, @createdBy;

WHILE @@FETCH_STATUS = 0
BEGIN
    SELECT @title = Title, @type = PackageType, @credit = CreditAmount
    FROM [Packages].[PackageTemplate]
    WHERE PackageTemplateId = @tmplId;
    SET @title = ISNULL(@title, N'پکیج');

    -- همان منطق برنامه: اعتباری = مبلغ اعتبار، جلسه‌ای = مبلغ پرداختی
    SET @amount = CASE WHEN @type = N'CREDIT' AND @credit IS NOT NULL THEN @credit ELSE @paid END;
    SET @isPaid = CASE WHEN @amount > 0 AND @paid >= @amount THEN 1 ELSE 0 END;

    SET @dayStart = CAST(CAST(@pdate AS date) AS datetime2);
    SET @dayEnd = DATEADD(day, 1, @dayStart);
    SELECT @seq = COUNT(*) + 1 FROM [Accounting].[Invoice]
    WHERE InvoiceDate >= @dayStart AND InvoiceDate < @dayEnd;

    WHILE EXISTS (
        SELECT 1 FROM [Accounting].[Invoice]
        WHERE InvoiceNumber = 'PKG-' + CONVERT(char(8), @pdate, 112) + '-' + RIGHT('000' + CAST(@seq AS varchar(10)), 3)
    )
        SET @seq = @seq + 1;

    SET @invNum = 'PKG-' + CONVERT(char(8), @pdate, 112) + '-' + RIGHT('000' + CAST(@seq AS varchar(10)), 3);

    INSERT INTO [Accounting].[Invoice]
        (InvoiceNumber, BranchId, PatientId, InvoiceDate, TotalAmount, DiscountPercent, DiscountAmount,
         TaxPercent, TaxAmount, FinalAmount, PaidAmount, RemainingAmount, Status, Notes,
         CreatedByUserId, CreatedAt, UpdatedAt, IsDeleted, TipAmount, PatientPackageId)
    VALUES
        (@invNum, @branchId, @patientId, @pdate, @amount, 0, 0, 0, 0, @amount,
         CASE WHEN @isPaid = 1 THEN @amount ELSE 0 END,
         CASE WHEN @isPaid = 1 THEN 0 ELSE @amount END,
         CASE WHEN @isPaid = 1 THEN 'PAID' ELSE 'PENDING' END,
         LEFT(N'PKG:' + CAST(@id AS nvarchar(10)) + N' - ' + @title, 500),
         @createdBy, @pdate, SYSDATETIME(), 0, 0, @id);

    SET @invId = SCOPE_IDENTITY();

    INSERT INTO [Accounting].[InvoiceItem]
        (InvoiceId, TreatmentId, Description, Quantity, UnitPrice, DiscountPercent, DiscountAmount, TotalPrice, Notes)
    VALUES
        (@invId, NULL, LEFT(@title, 200), 1, @amount, 0, 0, @amount, NULL);

    IF @isPaid = 1
    BEGIN
        INSERT INTO [Accounting].[Payment]
            (InvoiceId, PaymentMethodId, Amount, PaidAt, CollectedByUserId, IsVerified, Notes, IsDeleted, CreatedAt)
        VALUES
            (@invId, @PaymentMethodId, @amount, @pdate, @createdBy, 0, N'تسویه پکیج', 0, @pdate);
    END

    PRINT N'فاکتور ساخته شد: ' + @invNum + N' برای پکیج ' + CAST(@id AS nvarchar(10));
    FETCH NEXT FROM cur INTO @id, @branchId, @patientId, @tmplId, @paid, @pdate, @createdBy;
END

CLOSE cur;
DEALLOCATE cur;
COMMIT;
GO
