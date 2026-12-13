# CollabSpace – Real-Time Collaborative Document Editing Platform

[![.NET 8](https://img.shields.io/badge/.NET-8.0-blue.svg)](https://dotnet.microsoft.com/)
[![C# 12](https://img.shields.io/badge/C%23-12-purple.svg)](https://learn.microsoft.com/dotnet/csharp/)
[![Database](https://img.shields.io/badge/Database-SQL%20Server-red.svg)](https://www.microsoft.com/sql-server)
[![Tests](https://img.shields.io/badge/Unit%20Tests-32%20Passed-brightgreen.svg)]()
[![Latency SLA](https://img.shields.io/badge/Acceptance%20SLA-Avg%200.57ms%20%3C%20300ms-success.svg)]()

**CollabSpace** is a real-time collaborative document editing platform built for **Inkwell Collaborative**. Documents can be private to their owner or collaboratively editable by all users. Collaborative edits are ordered and persisted by Microsoft SQL Server, allowing separate terminal processes connected to the same database to see each other's changes.

---

## 1. Architectural Highlights

### 1.1 Layered Architecture
```
CollabSpace/
├── Entity/
│   ├── User.cs                     # Encapsulated user entity with regex validation
│   ├── Document.cs                 # Document metadata and ownership
│   ├── Session.cs                  # Session tracking, heartbeat, and staleness logic
│   ├── EditOperation.cs            # Abstract base class for OT mutations
│   ├── InsertOperation.cs          # Polymorphic text insertion & transformation
│   ├── DeleteOperation.cs          # Polymorphic text deletion & transformation
│   ├── DocumentSnapshot.cs         # Point-in-time document snapshot for recovery
│   └── DocumentSectionLock.cs      # Granular section range lock entity
│
├── Service/
│   ├── ICollabSpaceService.cs      # Core 8 service contracts + in-memory analytics
│   ├── CollabSpaceServiceImpl.cs   # ADO.NET SQL Server service implementation
├── Dao/
│   ├── IUserDao.cs & UserDao.cs    # User CRUD persistence & in-memory fallback
│   ├── IDocumentDao.cs & DocumentDao.cs
│   ├── ISessionDao.cs & SessionDao.cs
│   ├── IEditOperationDao.cs & EditOperationDao.cs (parameterized batch insert)
│   └── IDocumentSnapshotDao.cs & DocumentSnapshotDao.cs
│
├── Exceptions/
│   ├── DocumentNotFoundException.cs# Thrown when referencing non-existent document
│   └── SessionExpiredException.cs  # Thrown when operation submitted for expired session
│
├── Util/
│   ├── DBConnection.cs             # ADO.NET connection factory & health detection
│   ├── PropertyUtil.cs             # JSON configuration loader for appsettings.json
│   ├── OperationMerger.cs          # Operational Transformation (OT) merge engine
│   ├── PresenceManager.cs          # Live presence and cursor tracking per document
│   ├── SessionCleanupService.cs    # PeriodicTimer sweeping stale sessions every 30s
│   ├── CollaborativePipeline.cs    # Bounded Channel producer-consumer worker pipeline
│   └── LatencyTracker.cs           # High-precision Stopwatch latency instrumentation
│
├── Main/
│   ├── MainModule.cs               # Interactive menu-driven console application
│   └── ConsoleDashboard.cs         # Live text dashboard (presence, throughput, SLA)
│
├── Tests/
│   ├── CollabSpace.Tests.csproj    # xUnit + Moq test project
│   ├── DocumentServiceTests.cs     # Document CRUD, snapshots, exception assertions
│   ├── SessionServiceTests.cs      # Heartbeat, 119s/120s/121s boundary sweep tests
│   ├── OperationMergerTests.cs     # OT inserts, deletes, tie-breaker, polymorphism
│   ├── ConcurrencyTests.cs         # Arrival order convergence, analytics, fan-out
│   └── PerformanceTests.cs         # TC10: 30 editors across 10 shared documents
│
├── sql/
│   ├── 01_CreateDatabaseAndTables.sql     # DDL: document visibility, contents, revisions, and core tables
│   ├── 02_SeedData.sql                    # 12 Users, 10 Docs, 12 Sessions, 10 Snapshots, 220 EditOperations
│   ├── 03_ConstraintsAndVerification.sql  # Schema counts & TRY...CATCH negative test suite
│   ├── 04_CollaborativeDocumentsMigration.sql # Additive migration for existing databases
│   └── RunAllSqlScripts.ps1               # Automated deployment runner for sqlcmd
│
├── appsettings.json                # Host, database, credentials, simulation config
├── Program.cs                      # Application entry point with CLI simulation flag
└── README.md                       # Comprehensive system documentation
```

---



---

## 3. Database Design (`collab_space_db`)

The SQL Server database consists of the 5 required tables and 1 architectural extension table:

| Table | Primary Key | Foreign Keys | Key Constraints & Indexes |
| :--- | :--- | :--- | :--- |
| **`Users`** | `UserID` (INT IDENTITY) | None | `UQ_Users_Email`, `CK_Users_Email` regex |
| **`Documents`** | `DocumentID` (INT IDENTITY) | `OwnerID -> Users(UserID)` | Visibility, current content and revision, `IX_Documents_OwnerID` |
| **`Sessions`** | `SessionID` (INT IDENTITY) | `DocumentID -> Documents`, `UserID -> Users` | `CK_Sessions_Status ('Active','Closed','Expired','Idle')`, Filtered index `IX_Sessions_LastSeenAt WHERE Status='Active'` |
| **`EditOperations`** | `OperationID` (BIGINT IDENTITY) | `DocumentID -> Documents`, `SessionID -> Sessions` | Base/revision sequence for cross-process OT, `IX_EditOperations_DocumentID_Revision` |
| **`DocumentSnapshots`**| `SnapshotID` (INT IDENTITY) | `DocumentID -> Documents` | Clustered PK, `IX_DocumentSnapshots_DocumentID_TakenAt` |
| **`DocumentSectionLocks`** *(Extension)* | `LockID` (INT IDENTITY) | `DocumentID -> Documents`, `SessionID -> Sessions` | `CK_DocumentSectionLocks_Range (StartIndex >= 0 AND EndIndex >= StartIndex)` |

---

## 4. Interactive Google Docs Console Experience

CollabSpace provides a Google Docs-style terminal application where users interact directly with documents—navigating via arrow keys, typing, deleting, and seeing real-time peer updates merge automatically.

### 4.1 Main Menu
```
============================================================
              REAL-TIME COLLABORATIVE EDITOR
============================================================

  Welcome, Arun Kumar! (arun.kumar@collabspace.io)

  1. Create New Document
  2. View & Edit My Private Documents
  3. Browse Collaborative Documents
  4. View Document History & Restore Versions
  5. Rename My Documents
  6. Delete Documents
  7. Switch User Profile
  8. Logout / Exit

------------------------------------------------------------
Enter Choice (1-8):
```

Creating a document prompts for **Private** or **Collaborative**. Option 2 lists only the current user's private documents. Option 3 lists collaborative documents, which any user can open and edit. To collaborate from two terminals, both application instances must use the same SQL Server database; committed edits are polled and shown in the other editor within about 100 ms. Active editor names appear in the editor banner, and the status notification identifies the user behind each remote edit. Option 5 renames documents owned by the current user; option 6 deletes private documents only for their owner and collaborative documents for any user. These changes are persisted in SQL Server.

Restoring a version from document history advances the shared revision. Editors already open on that collaborative document reload the restored content on their next poll.

### 4.2 Terminal Document Editor
When opening or creating a document, the live terminal editor is displayed:

```
================================================================================
  DOCUMENT: PROJECT ARCHITECTURE PROPOSAL
================================================================================
  Connected Editors: Arun Kumar (You), another connected user
--------------------------------------------------------------------------------
                    --- DOCUMENT CONTENT ---

  1 | # CollabSpace System Architecture
  2 | 
  3 | This project delivers a real-time collaborative document platform.
  4 | Updates merge automatically via Operational Transformation (OT).
  5 | 
  6 | Live presence indicates active participants in real-time.
--------------------------------------------------------------------------------
  Status: Connected ● | Chars: 248 | Ln 6, Col 61 | [ESC: Save & Leave]
  >> ● Another user edited the document
```

### 4.3 Editor Keyboard Controls
- **Typing**: Directly type letters, numbers, punctuation, or paste text. Incremental `InsertOperation` events are generated and broadcast.
- **Backspace / Delete**: Deletes previous/current character and transmits incremental `DeleteOperation`.
- **Arrow Keys (Left, Right, Up, Down)**: Smooth cursor positioning across lines and columns.
- **Enter / Return**: Inserts newline and positions cursor on the next line.
- **Home / End**: Jumps immediately to beginning or end of the active line.
- **Escape (ESC)**: Auto-saves document snapshot to version history, releases editing session, and safely returns to main menu.

---

## 5. How to Run

### 4.1 Database Setup (SQL Server)
Open PowerShell in `d:\INC_PROJECT\CollabSpace\sql` and execute (creates and seeds `collab_space_db`; the previous `CollabSpaceDB` database is left untouched):
```powershell
.\RunAllSqlScripts.ps1 -ServerInstance "localhost"
# Or for SQL Server Express:
.\RunAllSqlScripts.ps1 -ServerInstance "localhost\SQLEXPRESS"
```
For an existing `collab_space_db`, apply only the additive migration (the full setup script recreates the tables):
```powershell
sqlcmd -S localhost -E -C -d collab_space_db -i .\04_CollaborativeDocumentsMigration.sql
```

### 4.2 Build Application
```powershell
dotnet build CollabSpace.csproj
```

### 4.3 Run the Interactive Console Application
```powershell
dotnet run --project CollabSpace.csproj
```
Run that command in two terminals, switch to different user profiles, and open the same document from option 3 to edit collaboratively.

### 4.4 Run the Automated 30-Editor Concurrency Benchmark
```powershell
dotnet run --project CollabSpace.csproj -- --simulate
```
Sample benchmark output:
```text
Running automated 30-editor concurrency simulation benchmark...

Benchmark Latency Report: Count=300, Avg=0.57ms, Min=0.00ms, Max=40.39ms, P50=0.01ms, P95=0.09ms, P99=40.24ms
SLA Test Result (< 300ms target): PASSED
```

### 4.5 Run the Unit Test Suite
```powershell
dotnet test Tests/CollabSpace.Tests.csproj
```

---

## 5. Unit Test Suite Summary

The test suite covers all 10 core scenarios (TC01–TC10) plus boundary and domain rule tests:

| Test ID | Area | Scenario | Result |
| :--- | :--- | :--- | :--- |
| **TC01** | Merge | Two non-overlapping concurrent inserts on same document | **PASSED** |
| **TC02** | Merge | Overlapping insert and delete at same position | **PASSED** |
| **TC03** | Session | Stale session sweep with ages 119s, 120s, 121s (data-driven boundary) | **PASSED** |
| **TC04** | Exceptions | Submit operation for expired session raises `SessionExpiredException` | **PASSED** |
| **TC05** | Exceptions | Snapshot for missing doc raises `DocumentNotFoundException` | **PASSED** |
| **TC06** | Polymorphism | Mixed `List<EditOperation>` processed without type checking | **PASSED** |
| **TC07** | Concurrency | Simultaneous operations in different arrival orders converge identically | **PASSED** |
| **TC08** | Analytics | `GetStaleSessions` & `GetMostActiveDocuments` on empty list, normal, ties | **PASSED** |
| **TC09** | Service | Open session through service with DAO interface mocked via Moq | **PASSED** |
| **TC10** | Latency | 30 concurrent editors across 10 shared documents stay under 300ms SLA | **PASSED** |

---
