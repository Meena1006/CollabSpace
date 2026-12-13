-- ============================================================================
-- SCRIPT 03: SCHEMA VERIFICATION AND CONSTRAINT VALIDATION
-- System: CollabSpace - Real-Time Collaborative Document Editing Platform
-- Database: collab_space_db
-- Description: Verifies table counts, foreign keys, indexes, and validates all
--              integrity constraints (PK, UNIQUE, FK, CHECK, DEFAULT) with 
--              structured TRY...CATCH blocks demonstrating expected errors.
-- ============================================================================

USE [collab_space_db];
GO

SET NOCOUNT ON;

PRINT '============================================================================';
PRINT 'PART 1: VERIFY TABLE RECORD COUNTS';
PRINT '============================================================================';

SELECT 'Users' AS TableName, COUNT(*) AS RecordCount, 
       CASE WHEN COUNT(*) >= 10 THEN 'PASS (>= 10)' ELSE 'FAIL (< 10)' END AS RequirementStatus
FROM dbo.Users
UNION ALL
SELECT 'Documents', COUNT(*), 
       CASE WHEN COUNT(*) >= 10 THEN 'PASS (>= 10)' ELSE 'FAIL (< 10)' END
FROM dbo.Documents
UNION ALL
SELECT 'Sessions', COUNT(*), 
       CASE WHEN COUNT(*) >= 10 THEN 'PASS (>= 10)' ELSE 'FAIL (< 10)' END
FROM dbo.Sessions
UNION ALL
SELECT 'DocumentSnapshots', COUNT(*), 
       CASE WHEN COUNT(*) >= 10 THEN 'PASS (>= 10)' ELSE 'FAIL (< 10)' END
FROM dbo.DocumentSnapshots
UNION ALL
SELECT 'DocumentSectionLocks (Extension)', COUNT(*), 'INFO'
FROM dbo.DocumentSectionLocks
UNION ALL
SELECT 'EditOperations (Highest Volume)', COUNT(*), 
       CASE WHEN COUNT(*) >= 200 THEN 'PASS (>= 200)' ELSE 'FAIL (< 200)' END
FROM dbo.EditOperations;
GO

PRINT '============================================================================';
PRINT 'PART 2: REFERENTIAL INTEGRITY AND FOREIGN KEY VALIDATION';
PRINT '============================================================================';

-- Check for orphaned documents
SELECT COUNT(*) AS OrphanedDocuments 
FROM dbo.Documents d
LEFT JOIN dbo.Users u ON d.OwnerID = u.UserID
WHERE u.UserID IS NULL;

-- Check for orphaned sessions
SELECT COUNT(*) AS OrphanedSessions
FROM dbo.Sessions s
LEFT JOIN dbo.Documents d ON s.DocumentID = d.DocumentID
LEFT JOIN dbo.Users u ON s.UserID = u.UserID
WHERE d.DocumentID IS NULL OR u.UserID IS NULL;

-- Check for orphaned edit operations
SELECT COUNT(*) AS OrphanedEditOperations
FROM dbo.EditOperations e
LEFT JOIN dbo.Documents d ON e.DocumentID = d.DocumentID
LEFT JOIN dbo.Sessions s ON e.SessionID = s.SessionID
WHERE d.DocumentID IS NULL OR s.SessionID IS NULL;

-- Check for orphaned snapshots
SELECT COUNT(*) AS OrphanedSnapshots
FROM dbo.DocumentSnapshots ds
LEFT JOIN dbo.Documents d ON ds.DocumentID = d.DocumentID
WHERE d.DocumentID IS NULL;
GO

PRINT '============================================================================';
PRINT 'PART 3: SAMPLE COLLABORATIVE EDITING AUDIT LOG';
PRINT '============================================================================';

SELECT TOP 15
    e.OperationID,
    d.Title AS DocumentTitle,
    u.FirstName + ' ' + u.LastName AS EditorName,
    s.SessionID,
    s.Status AS SessionStatus,
    e.OpType,
    e.PositionIndex,
    e.Content,
    e.AppliedAt
FROM dbo.EditOperations e
INNER JOIN dbo.Sessions s ON e.SessionID = s.SessionID
INNER JOIN dbo.Users u ON s.UserID = u.UserID
INNER JOIN dbo.Documents d ON e.DocumentID = d.DocumentID
WHERE e.DocumentID = 1
ORDER BY e.AppliedAt ASC;
GO

PRINT '============================================================================';
PRINT 'PART 4: CONSTRAINT VALIDATION SUITE (TRY...CATCH TESTS)';
PRINT '============================================================================';

-- ----------------------------------------------------------------------------
-- TEST 1: UNIQUE Constraint on Users.Email (Expect Failure)
-- ----------------------------------------------------------------------------
PRINT 'Test 1: Attempting to insert duplicate email (arun.kumar@collabspace.io)...';
BEGIN TRY
    INSERT INTO dbo.Users (FirstName, LastName, Email)
    VALUES (N'Duplicate', N'Arun', N'arun.kumar@collabspace.io');
    PRINT '  -> UNEXPECTED: Insert succeeded when it should have failed.';
END TRY
BEGIN CATCH
    PRINT '  -> EXPECTED ERROR CAUGHT: ' + ERROR_MESSAGE();
    PRINT '  -> Error Number: ' + CAST(ERROR_NUMBER() AS NVARCHAR(10));
END CATCH;
GO

-- ----------------------------------------------------------------------------
-- TEST 2: CHECK Constraint on Users.Email format (Expect Failure)
-- ----------------------------------------------------------------------------
PRINT 'Test 2: Attempting to insert invalid email format (invalid-email-address)...';
BEGIN TRY
    INSERT INTO dbo.Users (FirstName, LastName, Email)
    VALUES (N'Bad', N'Email', N'invalid-email-address');
    PRINT '  -> UNEXPECTED: Insert succeeded when it should have failed.';
END TRY
BEGIN CATCH
    PRINT '  -> EXPECTED ERROR CAUGHT: ' + ERROR_MESSAGE();
    PRINT '  -> Error Number: ' + CAST(ERROR_NUMBER() AS NVARCHAR(10));
END CATCH;
GO

-- ----------------------------------------------------------------------------
-- TEST 3: FOREIGN KEY Constraint on Documents.OwnerID (Expect Failure)
-- ----------------------------------------------------------------------------
PRINT 'Test 3: Attempting to insert document with non-existent OwnerID (9999)...';
BEGIN TRY
    INSERT INTO dbo.Documents (Title, OwnerID)
    VALUES (N'Ghost Document', 9999);
    PRINT '  -> UNEXPECTED: Insert succeeded when it should have failed.';
END TRY
BEGIN CATCH
    PRINT '  -> EXPECTED ERROR CAUGHT: ' + ERROR_MESSAGE();
    PRINT '  -> Error Number: ' + CAST(ERROR_NUMBER() AS NVARCHAR(10));
END CATCH;
GO

-- ----------------------------------------------------------------------------
-- TEST 4: CHECK Constraint on Sessions.Status (Expect Failure)
-- ----------------------------------------------------------------------------
PRINT 'Test 4: Attempting to insert invalid Session Status (''Sleeping'')...';
BEGIN TRY
    INSERT INTO dbo.Sessions (DocumentID, UserID, Status)
    VALUES (1, 1, N'Sleeping');
    PRINT '  -> UNEXPECTED: Insert succeeded when it should have failed.';
END TRY
BEGIN CATCH
    PRINT '  -> EXPECTED ERROR CAUGHT: ' + ERROR_MESSAGE();
    PRINT '  -> Error Number: ' + CAST(ERROR_NUMBER() AS NVARCHAR(10));
END CATCH;
GO

-- ----------------------------------------------------------------------------
-- TEST 5: CHECK Constraint on EditOperations.OpType (Expect Failure)
-- ----------------------------------------------------------------------------
PRINT 'Test 5: Attempting to insert invalid OpType (''Formatting'')...';
BEGIN TRY
    INSERT INTO dbo.EditOperations (DocumentID, SessionID, OpType, PositionIndex, Content)
    VALUES (1, 1, N'Formatting', 0, N'Bold');
    PRINT '  -> UNEXPECTED: Insert succeeded when it should have failed.';
END TRY
BEGIN CATCH
    PRINT '  -> EXPECTED ERROR CAUGHT: ' + ERROR_MESSAGE();
    PRINT '  -> Error Number: ' + CAST(ERROR_NUMBER() AS NVARCHAR(10));
END CATCH;
GO

-- ----------------------------------------------------------------------------
-- TEST 6: CHECK Constraint on EditOperations.PositionIndex (Expect Failure)
-- ----------------------------------------------------------------------------
PRINT 'Test 6: Attempting to insert negative PositionIndex (-5)...';
BEGIN TRY
    INSERT INTO dbo.EditOperations (DocumentID, SessionID, OpType, PositionIndex, Content)
    VALUES (1, 1, N'Insert', -5, N'Negative Index Text');
    PRINT '  -> UNEXPECTED: Insert succeeded when it should have failed.';
END TRY
BEGIN CATCH
    PRINT '  -> EXPECTED ERROR CAUGHT: ' + ERROR_MESSAGE();
    PRINT '  -> Error Number: ' + CAST(ERROR_NUMBER() AS NVARCHAR(10));
END CATCH;
GO

-- ----------------------------------------------------------------------------
-- TEST 7: FOREIGN KEY Constraint on EditOperations.SessionID (Expect Failure)
-- ----------------------------------------------------------------------------
PRINT 'Test 7: Attempting to insert EditOperation with non-existent SessionID (8888)...';
BEGIN TRY
    INSERT INTO dbo.EditOperations (DocumentID, SessionID, OpType, PositionIndex, Content)
    VALUES (1, 8888, N'Insert', 0, N'Invalid Session Content');
    PRINT '  -> UNEXPECTED: Insert succeeded when it should have failed.';
END TRY
BEGIN CATCH
    PRINT '  -> EXPECTED ERROR CAUGHT: ' + ERROR_MESSAGE();
    PRINT '  -> Error Number: ' + CAST(ERROR_NUMBER() AS NVARCHAR(10));
END CATCH;
GO

-- ----------------------------------------------------------------------------
-- TEST 8: CHECK Constraint on DocumentSectionLocks.Range (Expect Failure)
-- ----------------------------------------------------------------------------
PRINT 'Test 8: Attempting to insert section lock with StartIndex (100) > EndIndex (50)...';
BEGIN TRY
    INSERT INTO dbo.DocumentSectionLocks (DocumentID, SessionID, StartIndex, EndIndex)
    VALUES (1, 1, 100, 50);
    PRINT '  -> UNEXPECTED: Insert succeeded when it should have failed.';
END TRY
BEGIN CATCH
    PRINT '  -> EXPECTED ERROR CAUGHT: ' + ERROR_MESSAGE();
    PRINT '  -> Error Number: ' + CAST(ERROR_NUMBER() AS NVARCHAR(10));
END CATCH;
GO

-- ----------------------------------------------------------------------------
-- TEST 9: DEFAULT Constraint Verification (Expect Success)
-- ----------------------------------------------------------------------------
PRINT 'Test 9: Testing DEFAULT constraints on Sessions (Status = Active, ConnectedAt = SYSUTCDATETIME)...';
DECLARE @NewSessionID INT;
INSERT INTO dbo.Sessions (DocumentID, UserID)
VALUES (1, 2);
SET @NewSessionID = SCOPE_IDENTITY();

SELECT SessionID, DocumentID, UserID, ConnectedAt, LastSeenAt, Status
FROM dbo.Sessions
WHERE SessionID = @NewSessionID;

-- Clean up test session
DELETE FROM dbo.Sessions WHERE SessionID = @NewSessionID;
PRINT '  -> DEFAULT constraint verified and test row cleaned up.';
GO

PRINT '============================================================================';
PRINT 'PART 5: INDEX VERIFICATION';
PRINT '============================================================================';

SELECT 
    t.name AS TableName,
    i.name AS IndexName,
    i.type_desc AS IndexType,
    i.is_unique AS IsUnique,
    i.is_primary_key AS IsPrimaryKey
FROM sys.indexes i
INNER JOIN sys.tables t ON i.object_id = t.object_id
WHERE t.name IN (N'Users', N'Documents', N'Sessions', N'EditOperations', N'DocumentSnapshots', N'DocumentSectionLocks')
ORDER BY t.name, i.index_id;
GO

PRINT 'Schema verification and constraint validation completed successfully.';
GO
