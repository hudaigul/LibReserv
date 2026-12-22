IF DB_ID(N'LIBRESERV_DB') IS NULL
    CREATE DATABASE [LIBRESERV_DB];
GO
USE [LIBRESERV_DB];
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
GO

BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.Roles', N'U') IS NULL
CREATE TABLE dbo.Roles (
    Id tinyint NOT NULL CONSTRAINT PK_Roles PRIMARY KEY,
    Name nvarchar(20) NOT NULL CONSTRAINT UQ_Roles_Name UNIQUE
);

IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
CREATE TABLE dbo.Users (
    Id int IDENTITY CONSTRAINT PK_Users PRIMARY KEY,
    RoleId tinyint NOT NULL CONSTRAINT FK_Users_Roles REFERENCES dbo.Roles(Id),
    DisplayName nvarchar(80) NOT NULL,
    Email nvarchar(254) NOT NULL,
    NormalizedEmail nvarchar(254) COLLATE Latin1_General_100_BIN2 NOT NULL CONSTRAINT UQ_Users_NormalizedEmail UNIQUE,
    PasswordHash nvarchar(512) NOT NULL,
    CreatedAt datetime2 NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT SYSUTCDATETIME()
);

-- Users.RoleId remains the primary role, including SQL-only SuperAdmin.
IF OBJECT_ID(N'dbo.AdditionalUserRoles', N'U') IS NULL
CREATE TABLE dbo.AdditionalUserRoles (
    UserId int NOT NULL CONSTRAINT FK_AdditionalUserRoles_Users REFERENCES dbo.Users(Id),
    RoleId tinyint NOT NULL CONSTRAINT FK_AdditionalUserRoles_Roles REFERENCES dbo.Roles(Id),
    CONSTRAINT PK_AdditionalUserRoles PRIMARY KEY (UserId, RoleId),
    CONSTRAINT CK_AdditionalUserRoles_NoSuperAdmin CHECK (RoleId <> 4)
);

IF OBJECT_ID(N'dbo.Libraries', N'U') IS NULL
CREATE TABLE dbo.Libraries (
    Id int IDENTITY CONSTRAINT PK_Libraries PRIMARY KEY,
    Name nvarchar(100) NOT NULL CONSTRAINT UQ_Libraries_Name UNIQUE
);

IF OBJECT_ID(N'dbo.StudyAreas', N'U') IS NULL
CREATE TABLE dbo.StudyAreas (
    Id int IDENTITY CONSTRAINT PK_StudyAreas PRIMARY KEY,
    LibraryId int NOT NULL CONSTRAINT FK_StudyAreas_Libraries REFERENCES dbo.Libraries(Id),
    Name nvarchar(100) NOT NULL,
    CONSTRAINT UQ_StudyAreas_Library_Name UNIQUE (LibraryId, Name)
);

IF OBJECT_ID(N'dbo.Seats', N'U') IS NULL
CREATE TABLE dbo.Seats (
    Id int IDENTITY CONSTRAINT PK_Seats PRIMARY KEY,
    StudyAreaId int NOT NULL CONSTRAINT FK_Seats_StudyAreas REFERENCES dbo.StudyAreas(Id),
    Number int NOT NULL CONSTRAINT CK_Seats_Number CHECK (Number > 0),
    CONSTRAINT UQ_Seats_StudyArea_Number UNIQUE (StudyAreaId, Number)
);

IF COL_LENGTH(N'dbo.Libraries', N'IsActive') IS NULL
    ALTER TABLE dbo.Libraries ADD IsActive bit NOT NULL CONSTRAINT DF_Libraries_IsActive DEFAULT (1);
IF COL_LENGTH(N'dbo.StudyAreas', N'IsActive') IS NULL
    ALTER TABLE dbo.StudyAreas ADD IsActive bit NOT NULL CONSTRAINT DF_StudyAreas_IsActive DEFAULT (1);
IF OBJECT_ID(N'dbo.UQ_StudyAreas_Library_Name', N'UQ') IS NOT NULL
    ALTER TABLE dbo.StudyAreas DROP CONSTRAINT UQ_StudyAreas_Library_Name;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.StudyAreas') AND name = N'UX_StudyAreas_ActiveName')
    EXEC(N'CREATE UNIQUE INDEX UX_StudyAreas_ActiveName ON dbo.StudyAreas(LibraryId, Name) WHERE IsActive = 1');
IF COL_LENGTH(N'dbo.Seats', N'IsActive') IS NULL
    ALTER TABLE dbo.Seats ADD IsActive bit NOT NULL CONSTRAINT DF_Seats_IsActive DEFAULT (1);

IF OBJECT_ID(N'dbo.UQ_Libraries_Name', N'UQ') IS NOT NULL
    ALTER TABLE dbo.Libraries DROP CONSTRAINT UQ_Libraries_Name;
IF OBJECT_ID(N'dbo.UQ_Seats_StudyArea_Number', N'UQ') IS NOT NULL
    ALTER TABLE dbo.Seats DROP CONSTRAINT UQ_Seats_StudyArea_Number;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Libraries') AND name = N'UX_Libraries_ActiveName')
    EXEC(N'CREATE UNIQUE INDEX UX_Libraries_ActiveName ON dbo.Libraries(Name) WHERE IsActive = 1');
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Seats') AND name = N'UX_Seats_ActiveAreaNumber')
    EXEC(N'CREATE UNIQUE INDEX UX_Seats_ActiveAreaNumber ON dbo.Seats(StudyAreaId, Number) WHERE IsActive = 1');

IF OBJECT_ID(N'dbo.BookingHours', N'U') IS NULL
CREATE TABLE dbo.BookingHours (
    StartHour tinyint NOT NULL CONSTRAINT PK_BookingHours PRIMARY KEY,
    CONSTRAINT CK_BookingHours_StartHour CHECK (StartHour BETWEEN 0 AND 23)
);

IF OBJECT_ID(N'dbo.SeatBookings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SeatBookings (
        Id int IDENTITY CONSTRAINT PK_SeatBookings PRIMARY KEY,
        UserId int NOT NULL CONSTRAINT FK_SeatBookings_Users REFERENCES dbo.Users(Id),
        SeatId int NOT NULL CONSTRAINT FK_SeatBookings_Seats REFERENCES dbo.Seats(Id),
        BookingDate date NOT NULL,
        StartHour tinyint NOT NULL CONSTRAINT FK_SeatBookings_BookingHours REFERENCES dbo.BookingHours(StartHour),
        CreatedAt datetime2 NOT NULL CONSTRAINT DF_SeatBookings_CreatedAt DEFAULT SYSUTCDATETIME(),
        CancelledAt datetime2 NULL
    );

    CREATE UNIQUE INDEX UX_SeatBookings_Seat_Date_Hour
        ON dbo.SeatBookings(SeatId, BookingDate, StartHour) WHERE CancelledAt IS NULL;
    CREATE UNIQUE INDEX UX_SeatBookings_User_Date_Hour
        ON dbo.SeatBookings(UserId, BookingDate, StartHour) WHERE CancelledAt IS NULL;
    CREATE INDEX IX_SeatBookings_User_Date_Hour ON dbo.SeatBookings(UserId, BookingDate DESC, StartHour DESC);
    CREATE INDEX IX_SeatBookings_Date_Hour ON dbo.SeatBookings(BookingDate DESC, StartHour DESC);
END;

IF OBJECT_ID(N'dbo.AuditEventTypes', N'U') IS NULL
CREATE TABLE dbo.AuditEventTypes (
    Id tinyint NOT NULL CONSTRAINT PK_AuditEventTypes PRIMARY KEY,
    Code varchar(40) NOT NULL CONSTRAINT UQ_AuditEventTypes_Code UNIQUE,
    Label nvarchar(80) NOT NULL
);

IF OBJECT_ID(N'dbo.AuditLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AuditLogs (
        Id bigint IDENTITY CONSTRAINT PK_AuditLogs PRIMARY KEY,
        UserId int NOT NULL CONSTRAINT FK_AuditLogs_Users REFERENCES dbo.Users(Id),
        EventTypeId tinyint NOT NULL CONSTRAINT FK_AuditLogs_AuditEventTypes REFERENCES dbo.AuditEventTypes(Id),
        Target nvarchar(160) NULL,
        OccurredAt datetime2 NOT NULL CONSTRAINT DF_AuditLogs_OccurredAt DEFAULT SYSUTCDATETIME()
    );
    CREATE INDEX IX_AuditLogs_OccurredAt ON dbo.AuditLogs(OccurredAt DESC, Id DESC);
    CREATE INDEX IX_AuditLogs_UserId ON dbo.AuditLogs(UserId);
END;

IF OBJECT_ID(N'dbo.LoginLogoutLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.LoginLogoutLogs (
        Id bigint IDENTITY CONSTRAINT PK_LoginLogoutLogs PRIMARY KEY,
        UserId int NULL CONSTRAINT FK_LoginLogoutLogs_Users REFERENCES dbo.Users(Id),
        EventCode varchar(16) NOT NULL,
        SessionId uniqueidentifier NULL,
        OccurredAt datetime2 NOT NULL CONSTRAINT DF_LoginLogoutLogs_OccurredAt DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_LoginLogoutLogs_Event CHECK (
            (EventCode = 'Login' AND UserId IS NOT NULL AND SessionId IS NOT NULL)
            OR (EventCode = 'FailedLogin' AND SessionId IS NULL)
            OR (EventCode = 'Logout' AND UserId IS NOT NULL)
        )
    );
    CREATE INDEX IX_LoginLogoutLogs_OccurredAt ON dbo.LoginLogoutLogs(OccurredAt DESC, Id DESC);
    CREATE INDEX IX_LoginLogoutLogs_UserId ON dbo.LoginLogoutLogs(UserId);
    CREATE UNIQUE INDEX UX_LoginLogoutLogs_Session_Event ON dbo.LoginLogoutLogs(SessionId, EventCode)
        WHERE SessionId IS NOT NULL;
END;

INSERT dbo.AuditEventTypes (Id, Code, Label)
SELECT events.Id, events.Code, events.Label
FROM (VALUES
    (1, 'AccountRegistered', N'Hesap oluşturuldu'),
    (2, 'SeatBooked', N'Koltuk ayrıldı'),
    (3, 'BookingCancelled', N'Rezervasyon iptal edildi'),
    (4, 'SeatAdded', N'Koltuk eklendi'),
    (5, 'LibraryAdded', N'Kütüphane eklendi'),
    (6, 'LibraryRenamed', N'Kütüphane adı güncellendi'),
    (7, 'StudyAreaAdded', N'Çalışma salonu eklendi'),
    (8, 'RoleChanged', N'Kullanıcı yetkisi değiştirildi'),
    (9, 'SeatDeactivated', N'Koltuk pasife alındı'),
    (10, 'LibraryDeactivated', N'Kütüphane pasife alındı'),
    (11, 'StudyAreaRenamed', N'Salon adı güncellendi'),
    (12, 'StudyAreaDeactivated', N'Salon pasife alındı'),
    (13, 'SeatRenumbered', N'Koltuk numarası güncellendi'),
    (14, 'LibraryRestored', N'Kütüphane aktifleştirildi'),
    (15, 'AreaRestored', N'Salon aktifleştirildi'),
    (16, 'SeatRestored', N'Koltuk aktifleştirildi')
) AS events(Id, Code, Label)
WHERE NOT EXISTS (SELECT 1 FROM dbo.AuditEventTypes AS saved WHERE saved.Id = events.Id);

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE Id = 1)
    INSERT dbo.Roles (Id, Name) VALUES (1, N'Member');
IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE Id = 2)
    INSERT dbo.Roles (Id, Name) VALUES (2, N'Admin');
IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE Id = 3)
    INSERT dbo.Roles (Id, Name) VALUES (3, N'LibraryManager');
IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE Id = 4)
    INSERT dbo.Roles (Id, Name) VALUES (4, N'SuperAdmin');

INSERT dbo.Roles (Id, Name)
SELECT r.Id, r.Name FROM (VALUES (5, N'Creator'), (6, N'Editor'), (7, N'Deactivator')) r(Id, Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE Id = r.Id);

IF NOT EXISTS (SELECT 1 FROM dbo.BookingHours)
    INSERT dbo.BookingHours (StartHour) VALUES (9), (10), (11), (12), (13), (14), (15), (16), (17), (18);

IF NOT EXISTS (SELECT 1 FROM dbo.Libraries)
BEGIN
    INSERT dbo.Libraries (Name) VALUES (N'Merkez Kütüphane'), (N'Kampüs Kütüphanesi');

    INSERT dbo.StudyAreas (LibraryId, Name)
    SELECT l.Id, a.AreaName
    FROM (VALUES
        (N'Merkez Kütüphane', N'Sessiz Çalışma Salonu'),
        (N'Merkez Kütüphane', N'Bireysel Çalışma Salonu'),
        (N'Kampüs Kütüphanesi', N'Okuma Salonu')
    ) AS a(LibraryName, AreaName)
    JOIN dbo.Libraries l ON l.Name = a.LibraryName;

    INSERT dbo.Seats (StudyAreaId, Number)
    SELECT a.Id, n.SeatNumber
    FROM dbo.StudyAreas a
    CROSS JOIN (VALUES (1),(2),(3),(4),(5),(6),(7),(8),(9),(10),(11),(12)) AS n(SeatNumber);
END;

COMMIT;
GO

CREATE OR ALTER PROCEDURE dbo.CreateSeatBooking
    @SeatId int,
    @UserId int,
    @BookingDate date,
    @StartHour tinyint,
    @Result int OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        -- Hold the library and seat locks until the reservation is committed.
        DECLARE @RoleId tinyint, @LockedSeatId int, @LibraryId int, @AreaId int;
        SELECT @RoleId = RoleId FROM dbo.Users WITH (UPDLOCK, HOLDLOCK) WHERE Id = @UserId;
        SELECT @LibraryId = a.LibraryId, @AreaId = a.Id
        FROM dbo.Seats s JOIN dbo.StudyAreas a ON a.Id = s.StudyAreaId
        WHERE s.Id = @SeatId;
        IF EXISTS (SELECT 1 FROM dbo.Libraries WITH (HOLDLOCK) WHERE Id = @LibraryId AND IsActive = 1)
           AND EXISTS (SELECT 1 FROM dbo.StudyAreas WITH (HOLDLOCK) WHERE Id = @AreaId AND IsActive = 1)
            SELECT @LockedSeatId = Id FROM dbo.Seats WITH (UPDLOCK, HOLDLOCK) WHERE Id = @SeatId AND IsActive = 1;

        DECLARE @LocalNow datetime2 = CONVERT(datetime2, SYSUTCDATETIME() AT TIME ZONE 'UTC' AT TIME ZONE 'Turkey Standard Time');
        DECLARE @Today date = CONVERT(date, @LocalNow);

        IF @RoleId IS NULL OR (@RoleId <> 1 AND NOT EXISTS (
            SELECT 1 FROM dbo.AdditionalUserRoles WHERE UserId = @UserId AND RoleId = 1))
            SET @Result = 5;
        ELSE IF @LockedSeatId IS NULL
            SET @Result = 1;
        ELSE IF @BookingDate IS NULL OR @BookingDate < @Today OR @BookingDate >= DATEADD(day, 14, @Today)
            SET @Result = 2;
        ELSE IF @StartHour IS NULL OR NOT EXISTS (SELECT 1 FROM dbo.BookingHours WHERE StartHour = @StartHour)
            SET @Result = 2;
        ELSE IF DATEADD(hour, @StartHour, CONVERT(datetime2, @BookingDate)) <= @LocalNow
            SET @Result = 2;
        ELSE IF EXISTS (SELECT 1 FROM dbo.SeatBookings WHERE UserId = @UserId AND BookingDate = @BookingDate
                        AND StartHour = @StartHour AND CancelledAt IS NULL)
            SET @Result = 3;
        ELSE IF EXISTS (SELECT 1 FROM dbo.SeatBookings WHERE SeatId = @SeatId AND BookingDate = @BookingDate
                        AND StartHour = @StartHour AND CancelledAt IS NULL)
            SET @Result = 4;
        ELSE
        BEGIN
            INSERT dbo.SeatBookings (UserId, SeatId, BookingDate, StartHour)
            VALUES (@UserId, @SeatId, @BookingDate, @StartHour);
            INSERT dbo.AuditLogs (UserId, EventTypeId, Target)
            VALUES (@UserId, 2, CONCAT(N'Rezervasyon #', CONVERT(int, SCOPE_IDENTITY())));
            SET @Result = 0;
        END;

        COMMIT;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() <> 0 ROLLBACK;
        THROW;
    END CATCH;
END;
GO

CREATE OR ALTER PROCEDURE dbo.CancelSeatBooking
    @Id int,
    @UserId int,
    @Result int OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @LocalNow datetime2 = CONVERT(datetime2, SYSUTCDATETIME() AT TIME ZONE 'UTC' AT TIME ZONE 'Turkey Standard Time');

    BEGIN TRY
        BEGIN TRANSACTION;

        UPDATE dbo.SeatBookings
        SET CancelledAt = SYSUTCDATETIME()
        WHERE Id = @Id AND UserId = @UserId AND CancelledAt IS NULL
            AND DATEADD(hour, StartHour, CONVERT(datetime2, BookingDate)) > @LocalNow;
        SET @Result = @@ROWCOUNT;

        IF @Result = 1
            INSERT dbo.AuditLogs (UserId, EventTypeId, Target)
            VALUES (@UserId, 3, CONCAT(N'Rezervasyon #', @Id));

        COMMIT;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() <> 0 ROLLBACK;
        THROW;
    END CATCH;
END;
GO
