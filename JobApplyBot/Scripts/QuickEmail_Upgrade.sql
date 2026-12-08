-- ============================================================
-- Quick Email feature – database upgrade script
-- Adds the BatchId column used to group the applications
-- created by a single Quick Email request.
--
-- Why: the existing Application rows have no way to be grouped
-- by request. Quick Email must send and report ONLY the
-- applications created by the current request, so a nullable
-- batch identifier is required. Existing rows keep NULL.
--
-- Already applied automatically by EF Core migration
-- 20261208102741_AddApplicationBatchId. Run this manually only
-- if you manage the schema outside of `dotnet ef database update`.
-- ============================================================

USE JobApplyBotDB;
GO

IF NOT EXISTS (SELECT * FROM sys.columns
               WHERE object_id = OBJECT_ID('Applications') AND name = 'BatchId')
BEGIN
    ALTER TABLE Applications
        ADD BatchId NVARCHAR(50) NULL;

    CREATE INDEX IX_Applications_BatchId ON Applications(BatchId);
END
GO
