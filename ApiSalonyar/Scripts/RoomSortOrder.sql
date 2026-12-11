-- ستون ترتیب نمایش اتاق‌ها
IF COL_LENGTH('Scheduling.Room', 'SortOrder') IS NULL
BEGIN
    ALTER TABLE Scheduling.Room ADD SortOrder INT NULL;
END
GO

-- مقداردهی اولیه: ترتیب فعلی بر اساس RoomId
;WITH x AS (
    SELECT RoomId, ROW_NUMBER() OVER (ORDER BY RoomId) AS rn
    FROM Scheduling.Room
    WHERE SortOrder IS NULL
)
UPDATE r SET r.SortOrder = x.rn
FROM Scheduling.Room r
JOIN x ON x.RoomId = r.RoomId;
GO

-- بررسی
SELECT RoomId, Title, IsActive, SortOrder FROM Scheduling.Room ORDER BY SortOrder;
