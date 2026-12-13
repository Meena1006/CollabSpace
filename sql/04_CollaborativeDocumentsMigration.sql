USE [collab_space_db];
GO

IF COL_LENGTH(N'dbo.Documents', N'IsCollaborative') IS NULL
BEGIN
    ALTER TABLE dbo.Documents
    ADD IsCollaborative BIT NOT NULL
        CONSTRAINT DF_Documents_IsCollaborative DEFAULT 0;

    UPDATE dbo.Documents
    SET IsCollaborative = 1;
END;
GO

IF COL_LENGTH(N'dbo.Documents', N'Content') IS NULL
BEGIN
    ALTER TABLE dbo.Documents
    ADD Content NVARCHAR(MAX) NOT NULL
        CONSTRAINT DF_Documents_Content DEFAULT N'';

    UPDATE d
    SET Content = s.SnapshotContent
    FROM dbo.Documents d
    CROSS APPLY (
        SELECT TOP (1) SnapshotContent
        FROM dbo.DocumentSnapshots
        WHERE DocumentID = d.DocumentID
        ORDER BY TakenAt DESC, SnapshotID DESC
    ) s;
END;
GO

IF COL_LENGTH(N'dbo.Documents', N'Revision') IS NULL
BEGIN
    ALTER TABLE dbo.Documents
    ADD Revision BIGINT NOT NULL
        CONSTRAINT DF_Documents_Revision DEFAULT 0;
END;
GO

IF COL_LENGTH(N'dbo.EditOperations', N'BaseRevision') IS NULL
BEGIN
    ALTER TABLE dbo.EditOperations
    ADD BaseRevision BIGINT NOT NULL
        CONSTRAINT DF_EditOperations_BaseRevision DEFAULT 0;
END;
GO

IF COL_LENGTH(N'dbo.EditOperations', N'Revision') IS NULL
BEGIN
    ALTER TABLE dbo.EditOperations
    ADD Revision BIGINT NOT NULL
        CONSTRAINT DF_EditOperations_Revision DEFAULT 0;
END;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_EditOperations_DocumentID_Revision'
      AND object_id = OBJECT_ID(N'dbo.EditOperations')
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_EditOperations_DocumentID_Revision
    ON dbo.EditOperations (DocumentID ASC, Revision ASC);
END;
GO

PRINT 'Collaborative document visibility and revision columns are ready.';
GO
