IF DB_ID(N'DeimikyAppDb') IS NULL
BEGIN
    CREATE DATABASE [DeimikyAppDb];
END
GO

USE [DeimikyAppDb];
GO

IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Users
    (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
        FullName NVARCHAR(120) NOT NULL,
        Email NVARCHAR(255) NOT NULL CONSTRAINT UQ_Users_Email UNIQUE,
        PasswordHash NVARCHAR(400) NOT NULL,
        Role NVARCHAR(20) NOT NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT SYSUTCDATETIME(),
        ProfileImageFileName NVARCHAR(100) NULL,
        CONSTRAINT CK_Users_Role CHECK (Role IN (N'Teacher', N'Parent'))
    );
END
GO

IF COL_LENGTH(N'dbo.Users', N'ProfileImageFileName') IS NULL
BEGIN
    ALTER TABLE dbo.Users ADD ProfileImageFileName NVARCHAR(100) NULL;
END
GO

IF OBJECT_ID(N'dbo.Classes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Classes
    (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Classes PRIMARY KEY,
        Name NVARCHAR(120) NOT NULL,
        TeacherId INT NOT NULL,
        CONSTRAINT FK_Classes_Teacher FOREIGN KEY (TeacherId) REFERENCES dbo.Users(Id)
    );
END
GO

IF OBJECT_ID(N'dbo.Students', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Students
    (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Students PRIMARY KEY,
        FullName NVARCHAR(120) NOT NULL,
        Age INT NULL,
        ClassId INT NULL,
        ParentId INT NULL,
        Difficulty NVARCHAR(20) NOT NULL CONSTRAINT DF_Students_Difficulty DEFAULT N'Medium',
        CONSTRAINT FK_Students_Class FOREIGN KEY (ClassId) REFERENCES dbo.Classes(Id),
        CONSTRAINT FK_Students_Parent FOREIGN KEY (ParentId) REFERENCES dbo.Users(Id),
        CONSTRAINT CK_Students_Age CHECK (Age IS NULL OR Age >= 0),
        CONSTRAINT CK_Students_Difficulty CHECK (Difficulty IN (N'Easy', N'Medium', N'Hard'))
    );
END
GO

IF OBJECT_ID(N'dbo.Assessments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Assessments
    (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Assessments PRIMARY KEY,
        StudentId INT NOT NULL,
        Name NVARCHAR(40) NOT NULL,
        Score INT NOT NULL,
        Total INT NOT NULL,
        TakenAt DATETIME2 NOT NULL CONSTRAINT DF_Assessments_TakenAt DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_Assessments_Student FOREIGN KEY (StudentId) REFERENCES dbo.Students(Id),
        CONSTRAINT CK_Assessments_Score CHECK (Score >= 0 AND Total >= 0 AND Score <= Total)
    );
END
GO

IF OBJECT_ID(N'dbo.Achievements', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Achievements
    (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Achievements PRIMARY KEY,
        StudentId INT NOT NULL,
        Title NVARCHAR(160) NOT NULL,
        EarnedAt DATETIME2 NOT NULL CONSTRAINT DF_Achievements_EarnedAt DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_Achievements_Student FOREIGN KEY (StudentId) REFERENCES dbo.Students(Id)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Classes_TeacherId' AND object_id = OBJECT_ID(N'dbo.Classes'))
    CREATE INDEX IX_Classes_TeacherId ON dbo.Classes(TeacherId);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Students_ClassId' AND object_id = OBJECT_ID(N'dbo.Students'))
    CREATE INDEX IX_Students_ClassId ON dbo.Students(ClassId);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Students_ParentId' AND object_id = OBJECT_ID(N'dbo.Students'))
    CREATE INDEX IX_Students_ParentId ON dbo.Students(ParentId);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Assessments_StudentId_TakenAt' AND object_id = OBJECT_ID(N'dbo.Assessments'))
    CREATE INDEX IX_Assessments_StudentId_TakenAt ON dbo.Assessments(StudentId, TakenAt);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Achievements_StudentId' AND object_id = OBJECT_ID(N'dbo.Achievements'))
    CREATE INDEX IX_Achievements_StudentId ON dbo.Achievements(StudentId);
GO

CREATE OR ALTER VIEW dbo.TeacherStudents
AS
    SELECT Id, FullName, Age, ClassId, Difficulty
    FROM dbo.Students
    WHERE ClassId IS NOT NULL;
GO

CREATE OR ALTER VIEW dbo.ParentStudents
AS
    SELECT Id, FullName, Age, ParentId, Difficulty
    FROM dbo.Students
    WHERE ParentId IS NOT NULL;
GO

CREATE TABLE Materials (
    Id               INT IDENTITY(1,1) PRIMARY KEY,
    OwnerId          INT           NOT NULL,
    Title            NVARCHAR(150) NOT NULL,
    Course           NVARCHAR(50)  NOT NULL,
    Type             NVARCHAR(10)  NOT NULL,   -- youtube, ppt, word
    YoutubeUrl       NVARCHAR(500) NULL,
    OriginalFileName NVARCHAR(260) NULL,
    StoredFileName   NVARCHAR(100) NULL,
    CreatedAt        DATETIME      NOT NULL DEFAULT GETDATE()
);