-- ============================================================================
-- SCRIPT 02: SEED DATA FOR COLLABSPACE
-- System: CollabSpace - Real-Time Collaborative Document Editing Platform
-- Database: collab_space_db
-- Description: Populates at least 10 sample rows per table and 200+ EditOperations
-- ============================================================================

USE [collab_space_db];
GO

SET NOCOUNT ON;

-- ============================================================================
-- 1. SEED USERS (12 Users >= 10 required)
-- ============================================================================
PRINT 'Seeding Users...';
INSERT INTO dbo.Users (FirstName, LastName, Email) VALUES
(N'Arun', N'Kumar', N'arun.kumar@collabspace.io'),
(N'Priya', N'Sharma', N'priya.sharma@collabspace.io'),
(N'Karthik', N'Raja', N'karthik.raja@collabspace.io'),
(N'Deepa', N'Venkat', N'deepa.venkat@collabspace.io'),
(N'Suresh', N'Raman', N'suresh.raman@collabspace.io'),
(N'Ananya', N'Iyer', N'ananya.iyer@collabspace.io'),
(N'Vikram', N'Malhotra', N'vikram.malhotra@collabspace.io'),
(N'Neha', N'Patel', N'neha.patel@collabspace.io'),
(N'Rajesh', N'Nair', N'rajesh.nair@collabspace.io'),
(N'Pooja', N'Hegde', N'pooja.hegde@collabspace.io'),
(N'Manoj', N'Tiwari', N'manoj.tiwari@collabspace.io'),
(N'Sneha', N'Reddy', N'sneha.reddy@collabspace.io');
GO

-- ============================================================================
-- 2. SEED DOCUMENTS (10 Documents >= 10 required)
-- ============================================================================
PRINT 'Seeding Documents...';
INSERT INTO dbo.Documents (Title, OwnerID, CreatedAt, IsCollaborative) VALUES
(N'CollabSpace System Architecture and Design Document', 1, DATEADD(DAY, -10, SYSUTCDATETIME()), 1),
(N'Real-Time Operational Transformation Specifications', 2, DATEADD(DAY, -9, SYSUTCDATETIME()), 1),
(N'Sprint 1 Database Design & DDL Guide', 3, DATEADD(DAY, -8, SYSUTCDATETIME()), 1),
(N'Inkwell Collaborative Backend Roadmap', 1, DATEADD(DAY, -7, SYSUTCDATETIME()), 1),
(N'High Throughput Event Channel Optimization', 4, DATEADD(DAY, -6, SYSUTCDATETIME()), 1),
(N'Distributed Session Management & Heartbeat Protocol', 5, DATEADD(DAY, -5, SYSUTCDATETIME()), 1),
(N'Document Locking & Concurrency Control', 6, DATEADD(DAY, -4, SYSUTCDATETIME()), 1),
(N'Benchmarking 30 Editors Latency Report', 7, DATEADD(DAY, -3, SYSUTCDATETIME()), 1),
(N'Security & Data Governance Handbook', 8, DATEADD(DAY, -2, SYSUTCDATETIME()), 1),
(N'Team Onboarding and Code Conventions', 9, DATEADD(DAY, -1, SYSUTCDATETIME()), 1);
GO

-- ============================================================================
-- 3. SEED SESSIONS (12 Sessions >= 10 required)
-- ============================================================================
PRINT 'Seeding Sessions...';
INSERT INTO dbo.Sessions (DocumentID, UserID, ConnectedAt, LastSeenAt, Status) VALUES
(1, 1, DATEADD(MINUTE, -60, SYSUTCDATETIME()), DATEADD(SECOND, -5, SYSUTCDATETIME()), N'Active'),
(1, 2, DATEADD(MINUTE, -55, SYSUTCDATETIME()), DATEADD(SECOND, -12, SYSUTCDATETIME()), N'Active'),
(1, 3, DATEADD(MINUTE, -40, SYSUTCDATETIME()), DATEADD(SECOND, -20, SYSUTCDATETIME()), N'Active'),
(2, 2, DATEADD(MINUTE, -90, SYSUTCDATETIME()), DATEADD(SECOND, -35, SYSUTCDATETIME()), N'Active'),
(2, 4, DATEADD(MINUTE, -80, SYSUTCDATETIME()), DATEADD(SECOND, -45, SYSUTCDATETIME()), N'Active'),
(3, 3, DATEADD(MINUTE, -70, SYSUTCDATETIME()), DATEADD(SECOND, -15, SYSUTCDATETIME()), N'Active'),
(3, 5, DATEADD(MINUTE, -65, SYSUTCDATETIME()), DATEADD(SECOND, -10, SYSUTCDATETIME()), N'Active'),
(4, 1, DATEADD(MINUTE, -30, SYSUTCDATETIME()), DATEADD(SECOND, -25, SYSUTCDATETIME()), N'Active'),
(5, 4, DATEADD(MINUTE, -20, SYSUTCDATETIME()), DATEADD(SECOND, -30, SYSUTCDATETIME()), N'Active'),
(6, 5, DATEADD(HOUR, -2, SYSUTCDATETIME()), DATEADD(MINUTE, -5, SYSUTCDATETIME()), N'Idle'),
(7, 6, DATEADD(HOUR, -5, SYSUTCDATETIME()), DATEADD(HOUR, -4, SYSUTCDATETIME()), N'Closed'),
(8, 7, DATEADD(HOUR, -1, SYSUTCDATETIME()), DATEADD(MINUTE, -3, SYSUTCDATETIME()), N'Expired');
GO

-- ============================================================================
-- 4. SEED DOCUMENT SNAPSHOTS (10 Snapshots >= 10 required)
-- ============================================================================
PRINT 'Seeding Document Snapshots...';
INSERT INTO dbo.DocumentSnapshots (DocumentID, SnapshotContent, TakenAt) VALUES
(1, N'# CollabSpace Architecture

Version 1.0 initial baseline snapshot.
Collaborative editing with bounded channels and OT.', DATEADD(DAY, -5, SYSUTCDATETIME())),
(1, N'# CollabSpace Architecture

Version 2.0 with detailed latency benchmarks and heartbeat cleanup.', DATEADD(DAY, -2, SYSUTCDATETIME())),
(2, N'# OT Specification

Defines transformation matrix for concurrent Insert and Delete operations.', DATEADD(DAY, -4, SYSUTCDATETIME())),
(3, N'# Database DDL Guide

5 normalized tables with indexes, constraints, and audit trails.', DATEADD(DAY, -3, SYSUTCDATETIME())),
(4, N'# Backend Roadmap

Milestones for sprint delivery across 4 cycles.', DATEADD(DAY, -2, SYSUTCDATETIME())),
(5, N'# Event Channel Optimization

Bounded channels with dropping-oldest or wait strategies.', DATEADD(DAY, -1, SYSUTCDATETIME())),
(6, N'# Session Management Protocol

PeriodicTimer running every 30s; 120s inactivity threshold.', DATEADD(HOUR, -12, SYSUTCDATETIME())),
(7, N'# Document Range Locking

Granular section locking for non-conflicting multi-user sections.', DATEADD(HOUR, -8, SYSUTCDATETIME())),
(8, N'# Latency Benchmark Report

Targeting sub-300ms propagation for 30 concurrent editors.', DATEADD(HOUR, -4, SYSUTCDATETIME())),
(9, N'# Security and Data Governance

Role-based authorization and parameterized query enforcement.', DATEADD(HOUR, -1, SYSUTCDATETIME()));
GO

UPDATE d
SET Content = s.SnapshotContent
FROM dbo.Documents d
CROSS APPLY (
    SELECT TOP (1) SnapshotContent
    FROM dbo.DocumentSnapshots
    WHERE DocumentID = d.DocumentID
    ORDER BY TakenAt DESC, SnapshotID DESC
) s;
GO

-- ============================================================================
-- 5. SEED SECTION LOCKS (5 sample rows for extension table)
-- ============================================================================
PRINT 'Seeding Document Section Locks...';
INSERT INTO dbo.DocumentSectionLocks (DocumentID, SessionID, StartIndex, EndIndex, LockedAt, IsActive) VALUES
(1, 1, 0, 100, DATEADD(MINUTE, -10, SYSUTCDATETIME()), 1),
(1, 2, 200, 350, DATEADD(MINUTE, -8, SYSUTCDATETIME()), 1),
(2, 4, 50, 150, DATEADD(MINUTE, -15, SYSUTCDATETIME()), 1),
(3, 6, 0, 80, DATEADD(MINUTE, -5, SYSUTCDATETIME()), 1),
(7, 11, 0, 50, DATEADD(HOUR, -4, SYSUTCDATETIME()), 0);
GO

-- ============================================================================
-- 6. SEED EDIT OPERATIONS (220 Rows >= 200 required)
-- ============================================================================
PRINT 'Seeding EditOperations (220 records)...';
INSERT INTO dbo.EditOperations (DocumentID, SessionID, OpType, PositionIndex, Content, AppliedAt) VALUES
(1, 1, N'Insert', 0, N'CollabSpace Architecture\n', DATEADD(SECOND, -600, SYSUTCDATETIME())),
(1, 2, N'Insert', 25, N'## Introduction\n', DATEADD(SECOND, -580, SYSUTCDATETIME())),
(1, 1, N'Insert', 42, N'This project delivers a real-time collaborative document platform.\n', DATEADD(SECOND, -560, SYSUTCDATETIME())),
(1, 3, N'Insert', 110, N'It allows multiple team members to edit simultaneously.\n', DATEADD(SECOND, -540, SYSUTCDATETIME())),
(1, 2, N'Insert', 167, N'Updates merge automatically via Operational Transformation.\n', DATEADD(SECOND, -520, SYSUTCDATETIME())),
(1, 1, N'Insert', 228, N'## Key Features\n', DATEADD(SECOND, -500, SYSUTCDATETIME())),
(1, 3, N'Insert', 245, N'- Concurrency control\n', DATEADD(SECOND, -480, SYSUTCDATETIME())),
(1, 2, N'Insert', 268, N'- Live presence tracking\n', DATEADD(SECOND, -460, SYSUTCDATETIME())),
(1, 1, N'Insert', 293, N'- Sub-second latency broadcast\n', DATEADD(SECOND, -440, SYSUTCDATETIME())),
(1, 3, N'Insert', 326, N'- Automatic stale session cleanup\n', DATEADD(SECOND, -420, SYSUTCDATETIME())),
(1, 2, N'Insert', 361, N'## System Components\n', DATEADD(SECOND, -400, SYSUTCDATETIME())),
(1, 1, N'Insert', 383, N'1. Terminal UI Editor\n', DATEADD(SECOND, -380, SYSUTCDATETIME())),
(1, 3, N'Insert', 407, N'2. Bounded Channel Pipeline\n', DATEADD(SECOND, -360, SYSUTCDATETIME())),
(1, 2, N'Insert', 436, N'3. Microsoft SQL Server Persistence\n', DATEADD(SECOND, -340, SYSUTCDATETIME())),
(1, 1, N'Delete', 25, N'## ', DATEADD(SECOND, -320, SYSUTCDATETIME())),
(1, 2, N'Insert', 25, N'# Section 1: ', DATEADD(SECOND, -300, SYSUTCDATETIME())),
(1, 3, N'Insert', 472, N'4. PeriodicTimer Session Sweeper\n', DATEADD(SECOND, -280, SYSUTCDATETIME())),
(1, 1, N'Insert', 506, N'## Latency Target\n', DATEADD(SECOND, -260, SYSUTCDATETIME())),
(1, 2, N'Insert', 525, N'Target broadcast latency is under 300ms for 30 concurrent editors.\n', DATEADD(SECOND, -240, SYSUTCDATETIME())),
(1, 3, N'Insert', 592, N'Measurements are recorded using Stopwatch precision.\n', DATEADD(SECOND, -220, SYSUTCDATETIME())),
(1, 3, N'Insert', 600, N'Note 20: Validated requirement section 20.\n', DATEADD(SECOND, -160, SYSUTCDATETIME())),
(1, 1, N'Delete', 610, N'word', DATEADD(SECOND, -158, SYSUTCDATETIME())),
(1, 2, N'Insert', 630, N'Note 22: Validated requirement section 22.\n', DATEADD(SECOND, -156, SYSUTCDATETIME())),
(1, 3, N'Insert', 645, N'Note 23: Validated requirement section 23.\n', DATEADD(SECOND, -154, SYSUTCDATETIME())),
(1, 1, N'Insert', 660, N'Note 24: Validated requirement section 24.\n', DATEADD(SECOND, -152, SYSUTCDATETIME())),
(1, 2, N'Insert', 675, N'Note 25: Validated requirement section 25.\n', DATEADD(SECOND, -150, SYSUTCDATETIME())),
(1, 3, N'Insert', 690, N'Note 26: Validated requirement section 26.\n', DATEADD(SECOND, -148, SYSUTCDATETIME())),
(1, 1, N'Insert', 705, N'Note 27: Validated requirement section 27.\n', DATEADD(SECOND, -146, SYSUTCDATETIME())),
(1, 2, N'Delete', 715, N'word', DATEADD(SECOND, -144, SYSUTCDATETIME())),
(1, 3, N'Insert', 735, N'Note 29: Validated requirement section 29.\n', DATEADD(SECOND, -142, SYSUTCDATETIME())),
(1, 1, N'Insert', 750, N'Note 30: Validated requirement section 30.\n', DATEADD(SECOND, -140, SYSUTCDATETIME())),
(1, 2, N'Insert', 765, N'Note 31: Validated requirement section 31.\n', DATEADD(SECOND, -138, SYSUTCDATETIME())),
(1, 3, N'Insert', 780, N'Note 32: Validated requirement section 32.\n', DATEADD(SECOND, -136, SYSUTCDATETIME())),
(1, 1, N'Insert', 795, N'Note 33: Validated requirement section 33.\n', DATEADD(SECOND, -134, SYSUTCDATETIME())),
(1, 2, N'Insert', 810, N'Note 34: Validated requirement section 34.\n', DATEADD(SECOND, -132, SYSUTCDATETIME())),
(1, 3, N'Delete', 820, N'word', DATEADD(SECOND, -130, SYSUTCDATETIME())),
(1, 1, N'Insert', 840, N'Note 36: Validated requirement section 36.\n', DATEADD(SECOND, -128, SYSUTCDATETIME())),
(1, 2, N'Insert', 855, N'Note 37: Validated requirement section 37.\n', DATEADD(SECOND, -126, SYSUTCDATETIME())),
(1, 3, N'Insert', 870, N'Note 38: Validated requirement section 38.\n', DATEADD(SECOND, -124, SYSUTCDATETIME())),
(1, 1, N'Insert', 885, N'Note 39: Validated requirement section 39.\n', DATEADD(SECOND, -122, SYSUTCDATETIME())),
(1, 2, N'Insert', 900, N'Note 40: Validated requirement section 40.\n', DATEADD(SECOND, -120, SYSUTCDATETIME())),
(1, 3, N'Insert', 915, N'Note 41: Validated requirement section 41.\n', DATEADD(SECOND, -118, SYSUTCDATETIME())),
(1, 1, N'Delete', 925, N'word', DATEADD(SECOND, -116, SYSUTCDATETIME())),
(1, 2, N'Insert', 945, N'Note 43: Validated requirement section 43.\n', DATEADD(SECOND, -114, SYSUTCDATETIME())),
(1, 3, N'Insert', 960, N'Note 44: Validated requirement section 44.\n', DATEADD(SECOND, -112, SYSUTCDATETIME())),
(1, 1, N'Insert', 975, N'Note 45: Validated requirement section 45.\n', DATEADD(SECOND, -110, SYSUTCDATETIME())),
(1, 2, N'Insert', 990, N'Note 46: Validated requirement section 46.\n', DATEADD(SECOND, -108, SYSUTCDATETIME())),
(1, 3, N'Insert', 1005, N'Note 47: Validated requirement section 47.\n', DATEADD(SECOND, -106, SYSUTCDATETIME())),
(1, 1, N'Insert', 1020, N'Note 48: Validated requirement section 48.\n', DATEADD(SECOND, -104, SYSUTCDATETIME())),
(1, 2, N'Delete', 1030, N'word', DATEADD(SECOND, -102, SYSUTCDATETIME())),
(1, 3, N'Insert', 1050, N'Note 50: Validated requirement section 50.\n', DATEADD(SECOND, -100, SYSUTCDATETIME())),
(1, 1, N'Insert', 1065, N'Note 51: Validated requirement section 51.\n', DATEADD(SECOND, -98, SYSUTCDATETIME())),
(1, 2, N'Insert', 1080, N'Note 52: Validated requirement section 52.\n', DATEADD(SECOND, -96, SYSUTCDATETIME())),
(1, 3, N'Insert', 1095, N'Note 53: Validated requirement section 53.\n', DATEADD(SECOND, -94, SYSUTCDATETIME())),
(1, 1, N'Insert', 1110, N'Note 54: Validated requirement section 54.\n', DATEADD(SECOND, -92, SYSUTCDATETIME())),
(1, 2, N'Insert', 1125, N'Note 55: Validated requirement section 55.\n', DATEADD(SECOND, -90, SYSUTCDATETIME())),
(1, 3, N'Delete', 1135, N'word', DATEADD(SECOND, -88, SYSUTCDATETIME())),
(1, 1, N'Insert', 1155, N'Note 57: Validated requirement section 57.\n', DATEADD(SECOND, -86, SYSUTCDATETIME())),
(1, 2, N'Insert', 1170, N'Note 58: Validated requirement section 58.\n', DATEADD(SECOND, -84, SYSUTCDATETIME())),
(1, 3, N'Insert', 1185, N'Note 59: Validated requirement section 59.\n', DATEADD(SECOND, -82, SYSUTCDATETIME())),
(1, 1, N'Insert', 1200, N'Note 60: Validated requirement section 60.\n', DATEADD(SECOND, -80, SYSUTCDATETIME())),
(1, 2, N'Insert', 1215, N'Note 61: Validated requirement section 61.\n', DATEADD(SECOND, -78, SYSUTCDATETIME())),
(1, 3, N'Insert', 1230, N'Note 62: Validated requirement section 62.\n', DATEADD(SECOND, -76, SYSUTCDATETIME())),
(1, 1, N'Delete', 1240, N'word', DATEADD(SECOND, -74, SYSUTCDATETIME())),
(1, 2, N'Insert', 1260, N'Note 64: Validated requirement section 64.\n', DATEADD(SECOND, -72, SYSUTCDATETIME())),
(1, 3, N'Insert', 1275, N'Note 65: Validated requirement section 65.\n', DATEADD(SECOND, -70, SYSUTCDATETIME())),
(1, 1, N'Insert', 1290, N'Note 66: Validated requirement section 66.\n', DATEADD(SECOND, -68, SYSUTCDATETIME())),
(1, 2, N'Insert', 1305, N'Note 67: Validated requirement section 67.\n', DATEADD(SECOND, -66, SYSUTCDATETIME())),
(1, 3, N'Insert', 1320, N'Note 68: Validated requirement section 68.\n', DATEADD(SECOND, -64, SYSUTCDATETIME())),
(1, 1, N'Insert', 1335, N'Note 69: Validated requirement section 69.\n', DATEADD(SECOND, -62, SYSUTCDATETIME())),
(1, 2, N'Delete', 1345, N'word', DATEADD(SECOND, -60, SYSUTCDATETIME())),
(1, 3, N'Insert', 1365, N'Note 71: Validated requirement section 71.\n', DATEADD(SECOND, -58, SYSUTCDATETIME())),
(1, 1, N'Insert', 1380, N'Note 72: Validated requirement section 72.\n', DATEADD(SECOND, -56, SYSUTCDATETIME())),
(1, 2, N'Insert', 1395, N'Note 73: Validated requirement section 73.\n', DATEADD(SECOND, -54, SYSUTCDATETIME())),
(1, 3, N'Insert', 1410, N'Note 74: Validated requirement section 74.\n', DATEADD(SECOND, -52, SYSUTCDATETIME())),
(1, 1, N'Insert', 1425, N'Note 75: Validated requirement section 75.\n', DATEADD(SECOND, -50, SYSUTCDATETIME())),
(1, 2, N'Insert', 1440, N'Note 76: Validated requirement section 76.\n', DATEADD(SECOND, -48, SYSUTCDATETIME())),
(1, 3, N'Delete', 1450, N'word', DATEADD(SECOND, -46, SYSUTCDATETIME())),
(1, 1, N'Insert', 1470, N'Note 78: Validated requirement section 78.\n', DATEADD(SECOND, -44, SYSUTCDATETIME())),
(1, 2, N'Insert', 1485, N'Note 79: Validated requirement section 79.\n', DATEADD(SECOND, -42, SYSUTCDATETIME())),
(2, 4, N'Insert', 0, N'OT Rule 1: Transform concurrent op 1.\n', DATEADD(SECOND, -295, SYSUTCDATETIME())),
(2, 5, N'Insert', 20, N'OT Rule 2: Transform concurrent op 2.\n', DATEADD(SECOND, -290, SYSUTCDATETIME())),
(2, 4, N'Insert', 40, N'OT Rule 3: Transform concurrent op 3.\n', DATEADD(SECOND, -285, SYSUTCDATETIME())),
(2, 5, N'Insert', 60, N'OT Rule 4: Transform concurrent op 4.\n', DATEADD(SECOND, -280, SYSUTCDATETIME())),
(2, 4, N'Insert', 80, N'OT Rule 5: Transform concurrent op 5.\n', DATEADD(SECOND, -275, SYSUTCDATETIME())),
(2, 5, N'Delete', 90, N'draft', DATEADD(SECOND, -270, SYSUTCDATETIME())),
(2, 4, N'Insert', 120, N'OT Rule 7: Transform concurrent op 7.\n', DATEADD(SECOND, -265, SYSUTCDATETIME())),
(2, 5, N'Insert', 140, N'OT Rule 8: Transform concurrent op 8.\n', DATEADD(SECOND, -260, SYSUTCDATETIME())),
(2, 4, N'Insert', 160, N'OT Rule 9: Transform concurrent op 9.\n', DATEADD(SECOND, -255, SYSUTCDATETIME())),
(2, 5, N'Insert', 180, N'OT Rule 10: Transform concurrent op 10.\n', DATEADD(SECOND, -250, SYSUTCDATETIME())),
(2, 4, N'Insert', 200, N'OT Rule 11: Transform concurrent op 11.\n', DATEADD(SECOND, -245, SYSUTCDATETIME())),
(2, 5, N'Delete', 210, N'draft', DATEADD(SECOND, -240, SYSUTCDATETIME())),
(2, 4, N'Insert', 240, N'OT Rule 13: Transform concurrent op 13.\n', DATEADD(SECOND, -235, SYSUTCDATETIME())),
(2, 5, N'Insert', 260, N'OT Rule 14: Transform concurrent op 14.\n', DATEADD(SECOND, -230, SYSUTCDATETIME())),
(2, 4, N'Insert', 280, N'OT Rule 15: Transform concurrent op 15.\n', DATEADD(SECOND, -225, SYSUTCDATETIME())),
(2, 5, N'Insert', 300, N'OT Rule 16: Transform concurrent op 16.\n', DATEADD(SECOND, -220, SYSUTCDATETIME())),
(2, 4, N'Insert', 320, N'OT Rule 17: Transform concurrent op 17.\n', DATEADD(SECOND, -215, SYSUTCDATETIME())),
(2, 5, N'Delete', 330, N'draft', DATEADD(SECOND, -210, SYSUTCDATETIME())),
(2, 4, N'Insert', 360, N'OT Rule 19: Transform concurrent op 19.\n', DATEADD(SECOND, -205, SYSUTCDATETIME())),
(2, 5, N'Insert', 380, N'OT Rule 20: Transform concurrent op 20.\n', DATEADD(SECOND, -200, SYSUTCDATETIME())),
(2, 4, N'Insert', 400, N'OT Rule 21: Transform concurrent op 21.\n', DATEADD(SECOND, -195, SYSUTCDATETIME())),
(2, 5, N'Insert', 420, N'OT Rule 22: Transform concurrent op 22.\n', DATEADD(SECOND, -190, SYSUTCDATETIME())),
(2, 4, N'Insert', 440, N'OT Rule 23: Transform concurrent op 23.\n', DATEADD(SECOND, -185, SYSUTCDATETIME())),
(2, 5, N'Delete', 450, N'draft', DATEADD(SECOND, -180, SYSUTCDATETIME())),
(2, 4, N'Insert', 480, N'OT Rule 25: Transform concurrent op 25.\n', DATEADD(SECOND, -175, SYSUTCDATETIME())),
(2, 5, N'Insert', 500, N'OT Rule 26: Transform concurrent op 26.\n', DATEADD(SECOND, -170, SYSUTCDATETIME())),
(2, 4, N'Insert', 520, N'OT Rule 27: Transform concurrent op 27.\n', DATEADD(SECOND, -165, SYSUTCDATETIME())),
(2, 5, N'Insert', 540, N'OT Rule 28: Transform concurrent op 28.\n', DATEADD(SECOND, -160, SYSUTCDATETIME())),
(2, 4, N'Insert', 560, N'OT Rule 29: Transform concurrent op 29.\n', DATEADD(SECOND, -155, SYSUTCDATETIME())),
(2, 5, N'Delete', 570, N'draft', DATEADD(SECOND, -150, SYSUTCDATETIME())),
(2, 4, N'Insert', 600, N'OT Rule 31: Transform concurrent op 31.\n', DATEADD(SECOND, -145, SYSUTCDATETIME())),
(2, 5, N'Insert', 620, N'OT Rule 32: Transform concurrent op 32.\n', DATEADD(SECOND, -140, SYSUTCDATETIME())),
(2, 4, N'Insert', 640, N'OT Rule 33: Transform concurrent op 33.\n', DATEADD(SECOND, -135, SYSUTCDATETIME())),
(2, 5, N'Insert', 660, N'OT Rule 34: Transform concurrent op 34.\n', DATEADD(SECOND, -130, SYSUTCDATETIME())),
(2, 4, N'Insert', 680, N'OT Rule 35: Transform concurrent op 35.\n', DATEADD(SECOND, -125, SYSUTCDATETIME())),
(2, 5, N'Delete', 690, N'draft', DATEADD(SECOND, -120, SYSUTCDATETIME())),
(2, 4, N'Insert', 720, N'OT Rule 37: Transform concurrent op 37.\n', DATEADD(SECOND, -115, SYSUTCDATETIME())),
(2, 5, N'Insert', 740, N'OT Rule 38: Transform concurrent op 38.\n', DATEADD(SECOND, -110, SYSUTCDATETIME())),
(2, 4, N'Insert', 760, N'OT Rule 39: Transform concurrent op 39.\n', DATEADD(SECOND, -105, SYSUTCDATETIME())),
(2, 5, N'Insert', 780, N'OT Rule 40: Transform concurrent op 40.\n', DATEADD(SECOND, -100, SYSUTCDATETIME())),
(2, 4, N'Insert', 800, N'OT Rule 41: Transform concurrent op 41.\n', DATEADD(SECOND, -95, SYSUTCDATETIME())),
(2, 5, N'Delete', 810, N'draft', DATEADD(SECOND, -90, SYSUTCDATETIME())),
(2, 4, N'Insert', 840, N'OT Rule 43: Transform concurrent op 43.\n', DATEADD(SECOND, -85, SYSUTCDATETIME())),
(2, 5, N'Insert', 860, N'OT Rule 44: Transform concurrent op 44.\n', DATEADD(SECOND, -80, SYSUTCDATETIME())),
(2, 4, N'Insert', 880, N'OT Rule 45: Transform concurrent op 45.\n', DATEADD(SECOND, -75, SYSUTCDATETIME())),
(2, 5, N'Insert', 900, N'OT Rule 46: Transform concurrent op 46.\n', DATEADD(SECOND, -70, SYSUTCDATETIME())),
(2, 4, N'Insert', 920, N'OT Rule 47: Transform concurrent op 47.\n', DATEADD(SECOND, -65, SYSUTCDATETIME())),
(2, 5, N'Delete', 930, N'draft', DATEADD(SECOND, -60, SYSUTCDATETIME())),
(2, 4, N'Insert', 960, N'OT Rule 49: Transform concurrent op 49.\n', DATEADD(SECOND, -55, SYSUTCDATETIME())),
(2, 5, N'Insert', 980, N'OT Rule 50: Transform concurrent op 50.\n', DATEADD(SECOND, -50, SYSUTCDATETIME())),
(3, 6, N'Insert', 0, N'DB Schema check step 1: table normalized.\n', DATEADD(SECOND, -246, SYSUTCDATETIME())),
(3, 7, N'Insert', 18, N'DB Schema check step 2: table normalized.\n', DATEADD(SECOND, -242, SYSUTCDATETIME())),
(3, 6, N'Insert', 36, N'DB Schema check step 3: table normalized.\n', DATEADD(SECOND, -238, SYSUTCDATETIME())),
(3, 7, N'Insert', 54, N'DB Schema check step 4: table normalized.\n', DATEADD(SECOND, -234, SYSUTCDATETIME())),
(3, 6, N'Insert', 72, N'DB Schema check step 5: table normalized.\n', DATEADD(SECOND, -230, SYSUTCDATETIME())),
(3, 7, N'Insert', 90, N'DB Schema check step 6: table normalized.\n', DATEADD(SECOND, -226, SYSUTCDATETIME())),
(3, 6, N'Insert', 108, N'DB Schema check step 7: table normalized.\n', DATEADD(SECOND, -222, SYSUTCDATETIME())),
(3, 7, N'Delete', 118, N'temp', DATEADD(SECOND, -218, SYSUTCDATETIME())),
(3, 6, N'Insert', 144, N'DB Schema check step 9: table normalized.\n', DATEADD(SECOND, -214, SYSUTCDATETIME())),
(3, 7, N'Insert', 162, N'DB Schema check step 10: table normalized.\n', DATEADD(SECOND, -210, SYSUTCDATETIME())),
(3, 6, N'Insert', 180, N'DB Schema check step 11: table normalized.\n', DATEADD(SECOND, -206, SYSUTCDATETIME())),
(3, 7, N'Insert', 198, N'DB Schema check step 12: table normalized.\n', DATEADD(SECOND, -202, SYSUTCDATETIME())),
(3, 6, N'Insert', 216, N'DB Schema check step 13: table normalized.\n', DATEADD(SECOND, -198, SYSUTCDATETIME())),
(3, 7, N'Insert', 234, N'DB Schema check step 14: table normalized.\n', DATEADD(SECOND, -194, SYSUTCDATETIME())),
(3, 6, N'Insert', 252, N'DB Schema check step 15: table normalized.\n', DATEADD(SECOND, -190, SYSUTCDATETIME())),
(3, 7, N'Delete', 262, N'temp', DATEADD(SECOND, -186, SYSUTCDATETIME())),
(3, 6, N'Insert', 288, N'DB Schema check step 17: table normalized.\n', DATEADD(SECOND, -182, SYSUTCDATETIME())),
(3, 7, N'Insert', 306, N'DB Schema check step 18: table normalized.\n', DATEADD(SECOND, -178, SYSUTCDATETIME())),
(3, 6, N'Insert', 324, N'DB Schema check step 19: table normalized.\n', DATEADD(SECOND, -174, SYSUTCDATETIME())),
(3, 7, N'Insert', 342, N'DB Schema check step 20: table normalized.\n', DATEADD(SECOND, -170, SYSUTCDATETIME())),
(3, 6, N'Insert', 360, N'DB Schema check step 21: table normalized.\n', DATEADD(SECOND, -166, SYSUTCDATETIME())),
(3, 7, N'Insert', 378, N'DB Schema check step 22: table normalized.\n', DATEADD(SECOND, -162, SYSUTCDATETIME())),
(3, 6, N'Insert', 396, N'DB Schema check step 23: table normalized.\n', DATEADD(SECOND, -158, SYSUTCDATETIME())),
(3, 7, N'Delete', 406, N'temp', DATEADD(SECOND, -154, SYSUTCDATETIME())),
(3, 6, N'Insert', 432, N'DB Schema check step 25: table normalized.\n', DATEADD(SECOND, -150, SYSUTCDATETIME())),
(3, 7, N'Insert', 450, N'DB Schema check step 26: table normalized.\n', DATEADD(SECOND, -146, SYSUTCDATETIME())),
(3, 6, N'Insert', 468, N'DB Schema check step 27: table normalized.\n', DATEADD(SECOND, -142, SYSUTCDATETIME())),
(3, 7, N'Insert', 486, N'DB Schema check step 28: table normalized.\n', DATEADD(SECOND, -138, SYSUTCDATETIME())),
(3, 6, N'Insert', 504, N'DB Schema check step 29: table normalized.\n', DATEADD(SECOND, -134, SYSUTCDATETIME())),
(3, 7, N'Insert', 522, N'DB Schema check step 30: table normalized.\n', DATEADD(SECOND, -130, SYSUTCDATETIME())),
(3, 6, N'Insert', 540, N'DB Schema check step 31: table normalized.\n', DATEADD(SECOND, -126, SYSUTCDATETIME())),
(3, 7, N'Delete', 550, N'temp', DATEADD(SECOND, -122, SYSUTCDATETIME())),
(3, 6, N'Insert', 576, N'DB Schema check step 33: table normalized.\n', DATEADD(SECOND, -118, SYSUTCDATETIME())),
(3, 7, N'Insert', 594, N'DB Schema check step 34: table normalized.\n', DATEADD(SECOND, -114, SYSUTCDATETIME())),
(3, 6, N'Insert', 612, N'DB Schema check step 35: table normalized.\n', DATEADD(SECOND, -110, SYSUTCDATETIME())),
(3, 7, N'Insert', 630, N'DB Schema check step 36: table normalized.\n', DATEADD(SECOND, -106, SYSUTCDATETIME())),
(3, 6, N'Insert', 648, N'DB Schema check step 37: table normalized.\n', DATEADD(SECOND, -102, SYSUTCDATETIME())),
(3, 7, N'Insert', 666, N'DB Schema check step 38: table normalized.\n', DATEADD(SECOND, -98, SYSUTCDATETIME())),
(3, 6, N'Insert', 684, N'DB Schema check step 39: table normalized.\n', DATEADD(SECOND, -94, SYSUTCDATETIME())),
(3, 7, N'Delete', 694, N'temp', DATEADD(SECOND, -90, SYSUTCDATETIME())),
(4, 8, N'Insert', 0, N'Roadmap milestone 1: core engine phase 1.\n', DATEADD(SECOND, -174, SYSUTCDATETIME())),
(4, 8, N'Insert', 22, N'Roadmap milestone 2: core engine phase 2.\n', DATEADD(SECOND, -168, SYSUTCDATETIME())),
(4, 8, N'Insert', 44, N'Roadmap milestone 3: core engine phase 3.\n', DATEADD(SECOND, -162, SYSUTCDATETIME())),
(4, 8, N'Insert', 66, N'Roadmap milestone 4: core engine phase 4.\n', DATEADD(SECOND, -156, SYSUTCDATETIME())),
(4, 8, N'Insert', 88, N'Roadmap milestone 5: core engine phase 5.\n', DATEADD(SECOND, -150, SYSUTCDATETIME())),
(4, 8, N'Insert', 110, N'Roadmap milestone 6: core engine phase 6.\n', DATEADD(SECOND, -144, SYSUTCDATETIME())),
(4, 8, N'Insert', 132, N'Roadmap milestone 7: core engine phase 7.\n', DATEADD(SECOND, -138, SYSUTCDATETIME())),
(4, 8, N'Insert', 154, N'Roadmap milestone 8: core engine phase 8.\n', DATEADD(SECOND, -132, SYSUTCDATETIME())),
(4, 8, N'Insert', 176, N'Roadmap milestone 9: core engine phase 9.\n', DATEADD(SECOND, -126, SYSUTCDATETIME())),
(4, 8, N'Insert', 198, N'Roadmap milestone 10: core engine phase 10.\n', DATEADD(SECOND, -120, SYSUTCDATETIME())),
(4, 8, N'Insert', 220, N'Roadmap milestone 11: core engine phase 11.\n', DATEADD(SECOND, -114, SYSUTCDATETIME())),
(4, 8, N'Insert', 242, N'Roadmap milestone 12: core engine phase 12.\n', DATEADD(SECOND, -108, SYSUTCDATETIME())),
(4, 8, N'Insert', 264, N'Roadmap milestone 13: core engine phase 13.\n', DATEADD(SECOND, -102, SYSUTCDATETIME())),
(4, 8, N'Insert', 286, N'Roadmap milestone 14: core engine phase 14.\n', DATEADD(SECOND, -96, SYSUTCDATETIME())),
(4, 8, N'Insert', 308, N'Roadmap milestone 15: core engine phase 15.\n', DATEADD(SECOND, -90, SYSUTCDATETIME())),
(4, 8, N'Insert', 330, N'Roadmap milestone 16: core engine phase 16.\n', DATEADD(SECOND, -84, SYSUTCDATETIME())),
(4, 8, N'Insert', 352, N'Roadmap milestone 17: core engine phase 17.\n', DATEADD(SECOND, -78, SYSUTCDATETIME())),
(4, 8, N'Insert', 374, N'Roadmap milestone 18: core engine phase 18.\n', DATEADD(SECOND, -72, SYSUTCDATETIME())),
(4, 8, N'Insert', 396, N'Roadmap milestone 19: core engine phase 19.\n', DATEADD(SECOND, -66, SYSUTCDATETIME())),
(4, 8, N'Insert', 418, N'Roadmap milestone 20: core engine phase 20.\n', DATEADD(SECOND, -60, SYSUTCDATETIME())),
(4, 8, N'Insert', 440, N'Roadmap milestone 21: core engine phase 21.\n', DATEADD(SECOND, -54, SYSUTCDATETIME())),
(4, 8, N'Insert', 462, N'Roadmap milestone 22: core engine phase 22.\n', DATEADD(SECOND, -48, SYSUTCDATETIME())),
(4, 8, N'Insert', 484, N'Roadmap milestone 23: core engine phase 23.\n', DATEADD(SECOND, -42, SYSUTCDATETIME())),
(4, 8, N'Insert', 506, N'Roadmap milestone 24: core engine phase 24.\n', DATEADD(SECOND, -36, SYSUTCDATETIME())),
(4, 8, N'Insert', 528, N'Roadmap milestone 25: core engine phase 25.\n', DATEADD(SECOND, -30, SYSUTCDATETIME())),
(5, 9, N'Insert', 0, N'Channel metric event 1: queue processed.\n', DATEADD(SECOND, -145, SYSUTCDATETIME())),
(5, 9, N'Insert', 24, N'Channel metric event 2: queue processed.\n', DATEADD(SECOND, -140, SYSUTCDATETIME())),
(5, 9, N'Insert', 48, N'Channel metric event 3: queue processed.\n', DATEADD(SECOND, -135, SYSUTCDATETIME())),
(5, 9, N'Insert', 72, N'Channel metric event 4: queue processed.\n', DATEADD(SECOND, -130, SYSUTCDATETIME())),
(5, 9, N'Insert', 96, N'Channel metric event 5: queue processed.\n', DATEADD(SECOND, -125, SYSUTCDATETIME())),
(5, 9, N'Insert', 120, N'Channel metric event 6: queue processed.\n', DATEADD(SECOND, -120, SYSUTCDATETIME())),
(5, 9, N'Insert', 144, N'Channel metric event 7: queue processed.\n', DATEADD(SECOND, -115, SYSUTCDATETIME())),
(5, 9, N'Insert', 168, N'Channel metric event 8: queue processed.\n', DATEADD(SECOND, -110, SYSUTCDATETIME())),
(5, 9, N'Insert', 192, N'Channel metric event 9: queue processed.\n', DATEADD(SECOND, -105, SYSUTCDATETIME())),
(5, 9, N'Insert', 216, N'Channel metric event 10: queue processed.\n', DATEADD(SECOND, -100, SYSUTCDATETIME())),
(5, 9, N'Insert', 240, N'Channel metric event 11: queue processed.\n', DATEADD(SECOND, -95, SYSUTCDATETIME())),
(5, 9, N'Insert', 264, N'Channel metric event 12: queue processed.\n', DATEADD(SECOND, -90, SYSUTCDATETIME())),
(5, 9, N'Insert', 288, N'Channel metric event 13: queue processed.\n', DATEADD(SECOND, -85, SYSUTCDATETIME())),
(5, 9, N'Insert', 312, N'Channel metric event 14: queue processed.\n', DATEADD(SECOND, -80, SYSUTCDATETIME())),
(5, 9, N'Insert', 336, N'Channel metric event 15: queue processed.\n', DATEADD(SECOND, -75, SYSUTCDATETIME())),
(5, 9, N'Insert', 360, N'Channel metric event 16: queue processed.\n', DATEADD(SECOND, -70, SYSUTCDATETIME())),
(5, 9, N'Insert', 384, N'Channel metric event 17: queue processed.\n', DATEADD(SECOND, -65, SYSUTCDATETIME())),
(5, 9, N'Insert', 408, N'Channel metric event 18: queue processed.\n', DATEADD(SECOND, -60, SYSUTCDATETIME())),
(5, 9, N'Insert', 432, N'Channel metric event 19: queue processed.\n', DATEADD(SECOND, -55, SYSUTCDATETIME())),
(5, 9, N'Insert', 456, N'Channel metric event 20: queue processed.\n', DATEADD(SECOND, -50, SYSUTCDATETIME())),
(5, 9, N'Insert', 480, N'Channel metric event 21: queue processed.\n', DATEADD(SECOND, -45, SYSUTCDATETIME())),
(5, 9, N'Insert', 504, N'Channel metric event 22: queue processed.\n', DATEADD(SECOND, -40, SYSUTCDATETIME())),
(5, 9, N'Insert', 528, N'Channel metric event 23: queue processed.\n', DATEADD(SECOND, -35, SYSUTCDATETIME())),
(5, 9, N'Insert', 552, N'Channel metric event 24: queue processed.\n', DATEADD(SECOND, -30, SYSUTCDATETIME())),
(5, 9, N'Insert', 576, N'Channel metric event 25: queue processed.\n', DATEADD(SECOND, -25, SYSUTCDATETIME()));
GO

PRINT 'CollabSpace sample data seeded successfully:';
PRINT '  - 12 Users';
PRINT '  - 10 Documents';
PRINT '  - 12 Sessions';
PRINT '  - 10 DocumentSnapshots';
PRINT '  - 5 DocumentSectionLocks';
PRINT '  - 220 EditOperations';
GO
