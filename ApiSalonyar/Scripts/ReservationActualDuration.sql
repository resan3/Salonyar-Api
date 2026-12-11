-- ═══════════════════════════════════════════════════════════════
-- جدول مدت واقعی ماساژ (Scheduling.ReservationActualDuration)
-- قبل از اجرای API این را در SSMS روی ClinicDB اجرا کنید.
-- ═══════════════════════════════════════════════════════════════
USE ClinicDB;
GO

IF OBJECT_ID(N'Scheduling.ReservationActualDuration', N'U') IS NULL
BEGIN
    CREATE TABLE [Scheduling].[ReservationActualDuration] (
        [Id]               INT IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ReservationActualDuration] PRIMARY KEY,
        [ReservationId]    INT NOT NULL,
        [StaffId]          INT NOT NULL,
        [ReportedMinutes]  INT NOT NULL,
        [ReportedNote]     NVARCHAR(500) NULL,
        [ReportedAt]       DATETIME2 NOT NULL CONSTRAINT [DF_RAD_ReportedAt] DEFAULT (SYSDATETIME()),
        [Status]           NVARCHAR(20) NOT NULL CONSTRAINT [DF_RAD_Status] DEFAULT (N'PENDING'),
        [ApprovedMinutes]  INT NULL,
        [AdminNote]        NVARCHAR(500) NULL,
        [ReviewedByUserId] INT NULL,
        [ReviewedAt]       DATETIME2 NULL,
        [UpdatedAt]        DATETIME2 NOT NULL CONSTRAINT [DF_RAD_UpdatedAt] DEFAULT (SYSDATETIME()),
        CONSTRAINT [FK_RAD_RoomReservation] FOREIGN KEY ([ReservationId])
            REFERENCES [Scheduling].[RoomReservation]([ReservationId]),
        CONSTRAINT [CK_RAD_Status] CHECK ([Status] IN (N'PENDING', N'APPROVED'))
    );

    CREATE UNIQUE INDEX [UX_RAD_ReservationId]
        ON [Scheduling].[ReservationActualDuration]([ReservationId]);
END
GO
