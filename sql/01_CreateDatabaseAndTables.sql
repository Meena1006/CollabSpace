-- ============================================================================
-- SCRIPT 01: DATABASE AND SCHEMA CREATION FOR COLLABSPACE
-- System: CollabSpace - Real-Time Collaborative Document Editing Platform
-- Database: collab_space_db (Microsoft SQL Server)
-- ============================================================================

IF NOT EXISTS (SELECT name FROM sys.databases WHERE name = N'collab_space_db')
BEGIN
    CREATE DATABASE [collab_space_db];
    PRINT 'Database collab_space_db created successfully.';
END
ELSE
BEGIN
    PRINT 'Database collab_space_db already exists.';
END
GO

USE [collab_space_db];
GO

SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET QUOTED_IDENTIFIER ON;
SET NUMERIC_ROUNDABORT OFF;
GO

-- ============================================================================
-- DROP EXISTING TABLES IN REVERSE DEPENDENCY ORDER (FOR CLEAN RE-RUNS)
-- ============================================================================
IF OBJECT_ID(N'dbo.DocumentSectionLocks', N'U') IS NOT NULL DROP TABLE dbo.DocumentSectionLocks;
IF OBJECT_ID(N'dbo.DocumentSnapshots', N'U') IS NOT NULL DROP TABLE dbo.DocumentSnapshots;
IF OBJECT_ID(N'dbo.EditOperations', N'U') IS NOT NULL DROP TABLE dbo.EditOperations;
IF OBJECT_ID(N'dbo.Sessions', N'U') IS NOT NULL DROP TABLE dbo.Sessions;
IF OBJECT_ID(N'dbo.Documents', N'U') IS NOT NULL DROP TABLE dbo.Documents;
IF OBJECT_ID(N'dbo.Users', N'U') IS NOT NULL DROP TABLE dbo.Users;
GO

-- ============================================================================
-- TABLE 1: Users
-- Description: Stores user account details and credentials
-- ============================================================================
CREATE TABLE dbo.Users (
    UserID INT IDENTITY(1,1) NOT NULL,
    FirstName NVARCHAR(50) NOT NULL,
    LastName NVARCHAR(50) NOT NULL,
    Email NVARCHAR(100) NOT NULL,
    CONSTRAINT PK_Users PRIMARY KEY CLUSTERED (UserID),
    CONSTRAINT UQ_Users_Email UNIQUE (Email),
    CONSTRAINT CK_Users_FirstName CHECK (LEN(LTRIM(RTRIM(FirstName))) > 0),
    CONSTRAINT CK_Users_LastName CHECK (LEN(LTRIM(RTRIM(LastName))) > 0),
    CONSTRAINT CK_Users_Email CHECK (Email LIKE '%_@__%.__%')
);
GO

-- ============================================================================
-- TABLE 2: Documents
-- Description: Stores document metadata, ownership, and creation timestamps
-- ============================================================================
CREATE TABLE dbo.Documents (
    DocumentID INT IDENTITY(1,1) NOT NULL,
    Title NVARCHAR(150) NOT NULL,
    OwnerID INT NOT NULL,
    IsCollaborative BIT NOT NULL CONSTRAINT DF_Documents_IsCollaborative DEFAULT 0,
    Content NVARCHAR(MAX) NOT NULL CONSTRAINT DF_Documents_Content DEFAULT N'',
    Revision BIGINT NOT NULL CONSTRAINT DF_Documents_Revision DEFAULT 0,
    CreatedAt DATETIME2(6) NOT NULL CONSTRAINT DF_Documents_CreatedAt DEFAULT SYSUTCDATETIME(),
    CONSTRAINT PK_Documents PRIMARY KEY CLUSTERED (DocumentID),
    CONSTRAINT FK_Documents_Users FOREIGN KEY (OwnerID) 
        REFERENCES dbo.Users(UserID) ON DELETE NO ACTION ON UPDATE CASCADE,
    CONSTRAINT CK_Documents_Title CHECK (LEN(LTRIM(RTRIM(Title))) > 0)
);
GO

-- ============================================================================
-- TABLE 3: Sessions
-- Description: Tracks active/idle/closed/expired editing sessions per document
-- ============================================================================
CREATE TABLE dbo.Sessions (
    SessionID INT IDENTITY(1,1) NOT NULL,
    DocumentID INT NOT NULL,
    UserID INT NOT NULL,
    ConnectedAt DATETIME2(6) NOT NULL CONSTRAINT DF_Sessions_ConnectedAt DEFAULT SYSUTCDATETIME(),
    LastSeenAt DATETIME2(6) NOT NULL CONSTRAINT DF_Sessions_LastSeenAt DEFAULT SYSUTCDATETIME(),
    Status NVARCHAR(20) NOT NULL CONSTRAINT DF_Sessions_Status DEFAULT N'Active',
    CONSTRAINT PK_Sessions PRIMARY KEY CLUSTERED (SessionID),
    CONSTRAINT FK_Sessions_Documents FOREIGN KEY (DocumentID) 
        REFERENCES dbo.Documents(DocumentID) ON DELETE CASCADE ON UPDATE CASCADE,
    CONSTRAINT FK_Sessions_Users FOREIGN KEY (UserID) 
        REFERENCES dbo.Users(UserID) ON DELETE NO ACTION ON UPDATE NO ACTION,
    CONSTRAINT CK_Sessions_Status CHECK (Status IN (N'Active', N'Closed', N'Expired', N'Idle')),
    CONSTRAINT CK_Sessions_LastSeenAt CHECK (LastSeenAt >= ConnectedAt)
);
GO

-- ============================================================================
-- TABLE 4: EditOperations
-- Description: Logs every atomic mutation (Insert, Delete, Replace) with ordering
-- ============================================================================
CREATE TABLE dbo.EditOperations (
    OperationID BIGINT IDENTITY(1,1) NOT NULL,
    DocumentID INT NOT NULL,
    SessionID INT NOT NULL,
    OpType NVARCHAR(10) NOT NULL,
    PositionIndex INT NOT NULL,
    Content NVARCHAR(500) NOT NULL,
    BaseRevision BIGINT NOT NULL CONSTRAINT DF_EditOperations_BaseRevision DEFAULT 0,
    Revision BIGINT NOT NULL CONSTRAINT DF_EditOperations_Revision DEFAULT 0,
    AppliedAt DATETIME2(6) NOT NULL CONSTRAINT DF_EditOperations_AppliedAt DEFAULT SYSUTCDATETIME(),
    CONSTRAINT PK_EditOperations PRIMARY KEY CLUSTERED (OperationID),
    CONSTRAINT FK_EditOperations_Documents FOREIGN KEY (DocumentID) 
        REFERENCES dbo.Documents(DocumentID) ON DELETE NO ACTION,
    CONSTRAINT FK_EditOperations_Sessions FOREIGN KEY (SessionID) 
        REFERENCES dbo.Sessions(SessionID) ON DELETE NO ACTION,
    CONSTRAINT CK_EditOperations_OpType CHECK (OpType IN (N'Insert', N'Delete', N'Replace')),
    CONSTRAINT CK_EditOperations_PositionIndex CHECK (PositionIndex >= 0)
);
GO

-- ============================================================================
-- TABLE 5: DocumentSnapshots
-- Description: Periodic snapshots of full document content for point-in-time recovery
-- ============================================================================
CREATE TABLE dbo.DocumentSnapshots (
    SnapshotID INT IDENTITY(1,1) NOT NULL,
    DocumentID INT NOT NULL,
    SnapshotContent NVARCHAR(MAX) NOT NULL,
    TakenAt DATETIME2(6) NOT NULL CONSTRAINT DF_DocumentSnapshots_TakenAt DEFAULT SYSUTCDATETIME(),
    CONSTRAINT PK_DocumentSnapshots PRIMARY KEY CLUSTERED (SnapshotID),
    CONSTRAINT FK_DocumentSnapshots_Documents FOREIGN KEY (DocumentID) 
        REFERENCES dbo.Documents(DocumentID) ON DELETE CASCADE ON UPDATE CASCADE
);
GO

-- ============================================================================
-- OPTIONAL EXTENSION TABLE: DocumentSectionLocks
-- Justification: Required by ICollabSpaceService.LockSection / UnlockSection to
--                track exclusive range locks [StartIndex, EndIndex] held by a session.
-- ============================================================================
CREATE TABLE dbo.DocumentSectionLocks (
    LockID INT IDENTITY(1,1) NOT NULL,
    DocumentID INT NOT NULL,
    SessionID INT NOT NULL,
    StartIndex INT NOT NULL,
    EndIndex INT NOT NULL,
    LockedAt DATETIME2(6) NOT NULL CONSTRAINT DF_DocumentSectionLocks_LockedAt DEFAULT SYSUTCDATETIME(),
    IsActive BIT NOT NULL CONSTRAINT DF_DocumentSectionLocks_IsActive DEFAULT 1,
    CONSTRAINT PK_DocumentSectionLocks PRIMARY KEY CLUSTERED (LockID),
    CONSTRAINT FK_DocumentSectionLocks_Documents FOREIGN KEY (DocumentID) 
        REFERENCES dbo.Documents(DocumentID) ON DELETE CASCADE,
    CONSTRAINT FK_DocumentSectionLocks_Sessions FOREIGN KEY (SessionID) 
        REFERENCES dbo.Sessions(SessionID) ON DELETE NO ACTION,
    CONSTRAINT CK_DocumentSectionLocks_Range CHECK (StartIndex >= 0 AND EndIndex >= StartIndex)
);
GO



























-- ============================================================================
-- INDEX CREATION
-- ============================================================================
-- Required composite index for fast chronological operation playback per document
CREATE NONCLUSTERED INDEX IX_EditOperations_DocumentID_AppliedAt 
ON dbo.EditOperations (DocumentID ASC, AppliedAt ASC)
INCLUDE (OpType, PositionIndex, Content, SessionID);
GO

CREATE NONCLUSTERED INDEX IX_EditOperations_DocumentID_Revision
ON dbo.EditOperations (DocumentID ASC, Revision ASC);
GO

-- Supporting foreign-key & lookup indexes for high-throughput concurrency
CREATE NONCLUSTERED INDEX IX_Documents_OwnerID 
ON dbo.Documents (OwnerID ASC);
GO

CREATE NONCLUSTERED INDEX IX_Sessions_DocumentID_Status 
ON dbo.Sessions (DocumentID ASC, Status ASC)
INCLUDE (UserID, LastSeenAt);
GO

CREATE NONCLUSTERED INDEX IX_Sessions_LastSeenAt 
ON dbo.Sessions (LastSeenAt ASC)
WHERE Status = N'Active';
GO

CREATE NONCLUSTERED INDEX IX_DocumentSnapshots_DocumentID_TakenAt 
ON dbo.DocumentSnapshots (DocumentID ASC, TakenAt DESC);
GO

PRINT 'CollabSpace database tables, constraints, and indexes created successfully.';
GO
