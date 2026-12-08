-- ============================================================
-- JobApplyBotDB - Full Database Creation Script
-- Version: 3  (includes Quick Email BatchId + UserSmtpSettings)
--
-- Run this in SSMS on the target SQL Server instance.
-- Safe to re-run: every block is guarded with IF NOT EXISTS.
-- After running this script, do NOT run "dotnet ef database
-- update" — this script already creates the same schema that
-- EF Core migrations produce, including the migrations history
-- table, so EF will see the database as fully up to date.
-- ============================================================

USE master;
GO

IF NOT EXISTS (SELECT name FROM sys.databases WHERE name = 'JobApplyBotDB')
BEGIN
    CREATE DATABASE JobApplyBotDB;
    PRINT 'Database JobApplyBotDB created.';
END
ELSE
    PRINT 'Database JobApplyBotDB already exists — skipped.';
GO

USE JobApplyBotDB;
GO

-- ============================================================
-- 1. Users
-- ============================================================
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Users')
BEGIN
    CREATE TABLE Users (
        Id           INT IDENTITY(1,1) PRIMARY KEY,
        FullName     NVARCHAR(200)  NOT NULL,
        Email        NVARCHAR(256)  NOT NULL,
        PasswordHash NVARCHAR(500)  NOT NULL,
        CreatedAt    DATETIME2      NOT NULL DEFAULT GETUTCDATE(),

        CONSTRAINT UQ_Users_Email UNIQUE (Email)
    );
    PRINT 'Table Users created.';
END
GO

-- ============================================================
-- 2. Resumes
-- ============================================================
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Resumes')
BEGIN
    CREATE TABLE Resumes (
        Id         INT IDENTITY(1,1) PRIMARY KEY,
        UserId     INT            NOT NULL,
        FileName   NVARCHAR(300)  NOT NULL,
        FilePath   NVARCHAR(1000) NOT NULL,
        FileType   NVARCHAR(10)   NOT NULL,   -- pdf / docx
        IsDefault  BIT            NOT NULL DEFAULT 0,
        IsActive   BIT            NOT NULL DEFAULT 1,
        UploadedAt DATETIME2      NOT NULL DEFAULT GETUTCDATE(),

        CONSTRAINT FK_Resumes_Users FOREIGN KEY (UserId) REFERENCES Users(Id)
    );
    CREATE INDEX IX_Resumes_UserId ON Resumes(UserId);
    PRINT 'Table Resumes created.';
END
GO

-- ============================================================
-- 3. CandidateProfiles
-- ============================================================
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'CandidateProfiles')
BEGIN
    CREATE TABLE CandidateProfiles (
        Id              INT IDENTITY(1,1) PRIMARY KEY,
        ResumeId        INT            NOT NULL,
        CandidateName   NVARCHAR(200)  NULL,
        Email           NVARCHAR(256)  NULL,
        Phone           NVARCHAR(50)   NULL,
        ExperienceYears DECIMAL(4,1)   NULL,
        Skills          NVARCHAR(MAX)  NULL,
        Summary         NVARCHAR(MAX)  NULL,
        ExtractedText   NVARCHAR(MAX)  NULL,
        AnalysisDate    DATETIME2      NULL,
        CreatedAt       DATETIME2      NOT NULL DEFAULT GETUTCDATE(),
        UpdatedAt       DATETIME2      NOT NULL DEFAULT GETUTCDATE(),

        CONSTRAINT FK_CandidateProfiles_Resumes  FOREIGN KEY (ResumeId) REFERENCES Resumes(Id),
        CONSTRAINT UQ_CandidateProfiles_ResumeId UNIQUE (ResumeId)
    );
    PRINT 'Table CandidateProfiles created.';
END
GO

-- ============================================================
-- 4. Recruiters
-- ============================================================
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Recruiters')
BEGIN
    CREATE TABLE Recruiters (
        Id             INT IDENTITY(1,1) PRIMARY KEY,
        UserId         INT            NOT NULL,
        RecruiterName  NVARCHAR(200)  NULL,
        Email          NVARCHAR(256)  NOT NULL,
        CompanyName    NVARCHAR(300)  NULL,
        JobTitle       NVARCHAR(300)  NULL,
        JobDescription NVARCHAR(MAX)  NULL,
        IsActive       BIT            NOT NULL DEFAULT 1,
        CreatedAt      DATETIME2      NOT NULL DEFAULT GETUTCDATE(),

        CONSTRAINT FK_Recruiters_Users        FOREIGN KEY (UserId) REFERENCES Users(Id),
        CONSTRAINT UQ_Recruiters_UserId_Email UNIQUE (UserId, Email)
    );
    CREATE INDEX IX_Recruiters_UserId ON Recruiters(UserId);
    PRINT 'Table Recruiters created.';
END
GO

-- ============================================================
-- 5. EmailTemplates
-- ============================================================
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'EmailTemplates')
BEGIN
    CREATE TABLE EmailTemplates (
        Id               INT IDENTITY(1,1) PRIMARY KEY,
        UserId           INT            NOT NULL,
        TemplateName     NVARCHAR(200)  NOT NULL,
        SubjectTemplate  NVARCHAR(500)  NULL,
        UniversalMessage NVARCHAR(MAX)  NOT NULL,
        IsDefault        BIT            NOT NULL DEFAULT 0,
        IsActive         BIT            NOT NULL DEFAULT 1,
        CreatedAt        DATETIME2      NOT NULL DEFAULT GETUTCDATE(),
        UpdatedAt        DATETIME2      NOT NULL DEFAULT GETUTCDATE(),

        CONSTRAINT FK_EmailTemplates_Users FOREIGN KEY (UserId) REFERENCES Users(Id)
    );
    CREATE INDEX IX_EmailTemplates_UserId ON EmailTemplates(UserId);
    PRINT 'Table EmailTemplates created.';
END
GO

-- ============================================================
-- 6. Applications
-- BatchId groups all rows created by a single Quick Email
-- request so that only those rows are sent as a batch.
-- ============================================================
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Applications')
BEGIN
    CREATE TABLE Applications (
        Id              INT IDENTITY(1,1) PRIMARY KEY,
        RecruiterId     INT            NOT NULL,
        ResumeId        INT            NOT NULL,
        EmailTemplateId INT            NOT NULL,
        Subject         NVARCHAR(500)  NOT NULL,
        EmailBody       NVARCHAR(MAX)  NOT NULL,
        Status          NVARCHAR(20)   NOT NULL DEFAULT 'Pending',
        BatchId         NVARCHAR(50)   NULL,
        SentAt          DATETIME2      NULL,
        CreatedAt       DATETIME2      NOT NULL DEFAULT GETUTCDATE(),

        CONSTRAINT FK_Applications_Recruiters     FOREIGN KEY (RecruiterId)     REFERENCES Recruiters(Id),
        CONSTRAINT FK_Applications_Resumes        FOREIGN KEY (ResumeId)        REFERENCES Resumes(Id),
        CONSTRAINT FK_Applications_EmailTemplates FOREIGN KEY (EmailTemplateId) REFERENCES EmailTemplates(Id),
        CONSTRAINT CHK_Applications_Status        CHECK (Status IN ('Pending','Processing','Sent','Failed','Skipped'))
    );
    CREATE INDEX IX_Applications_RecruiterId ON Applications(RecruiterId);
    CREATE INDEX IX_Applications_ResumeId    ON Applications(ResumeId);
    CREATE INDEX IX_Applications_Status      ON Applications(Status);
    CREATE INDEX IX_Applications_BatchId     ON Applications(BatchId);
    PRINT 'Table Applications created.';
END
GO

-- ============================================================
-- 7. EmailLogs
-- ============================================================
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'EmailLogs')
BEGIN
    CREATE TABLE EmailLogs (
        Id             INT IDENTITY(1,1) PRIMARY KEY,
        ApplicationId  INT            NOT NULL,
        RecipientEmail NVARCHAR(256)  NOT NULL,
        Subject        NVARCHAR(500)  NOT NULL,
        Status         NVARCHAR(20)   NOT NULL,
        ErrorMessage   NVARCHAR(MAX)  NULL,
        SentAt         DATETIME2      NULL,
        CreatedAt      DATETIME2      NOT NULL DEFAULT GETUTCDATE(),

        CONSTRAINT FK_EmailLogs_Applications FOREIGN KEY (ApplicationId) REFERENCES Applications(Id)
    );
    CREATE INDEX IX_EmailLogs_ApplicationId ON EmailLogs(ApplicationId);
    PRINT 'Table EmailLogs created.';
END
GO

-- ============================================================
-- 8. UserSmtpSettings
-- One row per user. Stores the user's own Gmail credentials
-- (password AES-256 encrypted by the application) so every
-- user sends email from their own address.
-- ============================================================
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'UserSmtpSettings')
BEGIN
    CREATE TABLE UserSmtpSettings (
        Id                INT IDENTITY(1,1) PRIMARY KEY,
        UserId            INT             NOT NULL,
        SmtpHost          NVARCHAR(200)   NOT NULL DEFAULT 'smtp.gmail.com',
        SmtpPort          INT             NOT NULL DEFAULT 587,
        FromEmail         NVARCHAR(256)   NOT NULL,
        FromName          NVARCHAR(200)   NOT NULL,
        PasswordEncrypted NVARCHAR(1000)  NOT NULL,   -- AES-256 encrypted, never plain text
        CreatedAt         DATETIME2       NOT NULL DEFAULT GETUTCDATE(),
        UpdatedAt         DATETIME2       NOT NULL DEFAULT GETUTCDATE(),

        CONSTRAINT FK_UserSmtpSettings_Users FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE CASCADE,
        CONSTRAINT UQ_UserSmtpSettings_UserId UNIQUE (UserId)
    );
    PRINT 'Table UserSmtpSettings created.';
END
GO

-- ============================================================
-- 9. EF Core migrations history table
-- Tells "dotnet ef database update" that all migrations have
-- already been applied, so it does not try to re-run them.
-- ============================================================
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = '__EFMigrationsHistory')
BEGIN
    CREATE TABLE __EFMigrationsHistory (
        MigrationId    NVARCHAR(150) NOT NULL PRIMARY KEY,
        ProductVersion NVARCHAR(32)  NOT NULL
    );
    PRINT 'Table __EFMigrationsHistory created.';
END
GO

-- Insert the three migration records that match the codebase.
-- If a row already exists the INSERT is skipped.
IF NOT EXISTS (SELECT 1 FROM __EFMigrationsHistory WHERE MigrationId = '20261208085632_InitialCreate')
    INSERT INTO __EFMigrationsHistory (MigrationId, ProductVersion)
    VALUES ('20261208085632_InitialCreate', '10.0.15');
GO

IF NOT EXISTS (SELECT 1 FROM __EFMigrationsHistory WHERE MigrationId = '20261208102741_AddApplicationBatchId')
    INSERT INTO __EFMigrationsHistory (MigrationId, ProductVersion)
    VALUES ('20261208102741_AddApplicationBatchId', '10.0.15');
GO

IF NOT EXISTS (SELECT 1 FROM __EFMigrationsHistory WHERE MigrationId = '20261208110028_AddUserSmtpSettings')
    INSERT INTO __EFMigrationsHistory (MigrationId, ProductVersion)
    VALUES ('20261208110028_AddUserSmtpSettings', '10.0.15');
GO

-- ============================================================
PRINT '-----------------------------------------------------';
PRINT 'JobApplyBotDB schema created successfully.';
PRINT 'Tables: Users, Resumes, CandidateProfiles, Recruiters,';
PRINT '        EmailTemplates, Applications, EmailLogs,';
PRINT '        UserSmtpSettings, __EFMigrationsHistory';
PRINT '-----------------------------------------------------';
GO
