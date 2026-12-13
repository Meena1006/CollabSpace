using CollabSpace.Dao;
using CollabSpace.Entity;
using CollabSpace.Exceptions;
using CollabSpace.Service;
using CollabSpace.Util;

namespace CollabSpace.Main
{
    /// <summary>
    /// User-facing, Google Docs-style console application.
    /// Provides document creation, live collaborative editing, version recovery, and profile switching.
    /// </summary>
    public class MainModule
    {
        private readonly ICollabSpaceService _service;
        private readonly IUserDao _userDao;
        private readonly IDocumentDao _documentDao;
        private readonly ISessionDao _sessionDao;
        private readonly IDocumentSnapshotDao _snapshotDao;
        private readonly SessionCleanupService _cleanupService;

        private User _currentUser;

        public MainModule(
            ICollabSpaceService service,
            IUserDao userDao,
            IDocumentDao documentDao,
            ISessionDao sessionDao,
            IDocumentSnapshotDao snapshotDao,
            SessionCleanupService cleanupService)
        {
            _service = service;
            _userDao = userDao;
            _documentDao = documentDao;
            _sessionDao = sessionDao;
            _snapshotDao = snapshotDao;
            _cleanupService = cleanupService;

            // Default logged-in user: Arun Kumar (User #1)
            _currentUser = _userDao.GetUserById(1) ?? new User(1, "Arun", "Kumar", "arun.kumar@collabspace.io");
        }

        public async Task RunAsync()
        {
            _cleanupService.Start();
            bool running = true;

            while (running)
            {
                try
                {
                    DisplayMainMenu();
                    Console.Write("Enter Choice (1-8): ");
                    var input = Console.ReadLine();
                    if (input == null)
                    {
                        running = false;
                        continue;
                    }
                    var choice = input.Trim();

                    switch (choice)
                    {
                        case "1":
                            await CreateAndOpenDocumentAsync();
                            break;

                        case "2":
                            await OpenMyDocumentsAsync(collaborativeMode: false);
                            break;

                        case "3":
                            await OpenMyDocumentsAsync(collaborativeMode: true);
                            break;

                        case "4":
                            ShowDocumentHistoryAndRestore();
                            break;

                        case "5":
                            ManageDocuments(rename: true);
                            break;

                        case "6":
                            ManageDocuments(rename: false);
                            break;

                        case "7":
                            SwitchUserProfile();
                            break;

                        case "8":
                            running = false;
                            Console.WriteLine("\nThank you for using CollabSpace. Goodbye!");
                            break;

                        default:
                            Console.ForegroundColor = ConsoleColor.Red;
                            Console.WriteLine("Invalid option. Please choose 1 to 8.");
                            Console.ResetColor();
                            Thread.Sleep(1000);
                            break;
                    }
                }
                catch (DocumentNotFoundException ex)
                {
                    ShowErrorMessage($"[Document Not Found] {ex.Message}");
                }
                catch (SessionExpiredException ex)
                {
                    ShowErrorMessage($"[Session Expired] {ex.Message}");
                }
                catch (Exception ex)
                {
                    ShowErrorMessage($"[Error] {ex.Message}");
                }
            }

            _cleanupService.Stop();
        }

        private void DisplayMainMenu()
        {
            if (!Console.IsOutputRedirected)
                Console.Clear();
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("============================================================");
            Console.WriteLine("              REAL-TIME COLLABORATIVE EDITOR");
            Console.WriteLine("============================================================");
            Console.ResetColor();

            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"\n  Welcome, {_currentUser.FullName}! ({_currentUser.Email})");
            Console.ResetColor();
            Console.WriteLine();

            Console.WriteLine("  1. Create New Document");
            Console.WriteLine("  2. View & Edit My Private Documents");
            Console.WriteLine("  3. Browse Collaborative Documents");
            Console.WriteLine("  4. View Document History & Restore Versions");
            Console.WriteLine("  5. Rename My Documents");
            Console.WriteLine("  6. Delete Documents");
            Console.WriteLine("  7. Switch User Profile");
            Console.WriteLine("  8. Logout / Exit");
            Console.WriteLine();
            Console.WriteLine("------------------------------------------------------------");
        }

        private async Task CreateAndOpenDocumentAsync()
        {
            if (!Console.IsOutputRedirected)
                Console.Clear();
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("============================================================");
            Console.WriteLine("                   CREATE NEW DOCUMENT");
            Console.WriteLine("============================================================");
            Console.ResetColor();

            Console.WriteLine("\n  1. Private document (only you can access it)");
            Console.WriteLine("  2. Collaborative document (all users can edit it)");
            Console.Write("Choose document type (1-2): ");
            var visibilityChoice = Console.ReadLine()?.Trim();
            if (visibilityChoice != "1" && visibilityChoice != "2")
            {
                ShowErrorMessage("Invalid document type. Choose 1 for Private or 2 for Collaborative.");
                return;
            }
            if (visibilityChoice == "2" && !_documentDao.SupportsCrossProcessCollaboration)
            {
                ShowErrorMessage("Collaborative documents require an available SQL Server database shared by all terminal instances.");
                return;
            }

            Console.Write("\nEnter Document Title: ");
            var title = Console.ReadLine()?.Trim();
            if (string.IsNullOrWhiteSpace(title))
            {
                title = "Untitled Document";
            }

            var doc = new Document(title, _currentUser.UserID, isCollaborative: visibilityChoice == "2");
            var docId = _documentDao.CreateDocument(doc);
            doc.DocumentID = docId;

            // Initial blank snapshot
            _snapshotDao.CreateSnapshot(new DocumentSnapshot(docId, ""));

            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"\nDocument '{title}' created successfully! Opening editor...");
            Console.ResetColor();
            await Task.Delay(1000);

            // Open session and launch terminal editor
            var session = _service.OpenSession(docId, _currentUser.UserID);
            var editor = new TerminalEditor(
                _service,
                _snapshotDao,
                docId,
                title,
                _currentUser,
                session);

            await editor.StartAsync();
        }

        private async Task OpenMyDocumentsAsync(bool collaborativeMode)
        {
            if (collaborativeMode && !_documentDao.SupportsCrossProcessCollaboration)
            {
                ShowErrorMessage("Collaborative documents require an available SQL Server database shared by all terminal instances.");
                return;
            }

            if (!Console.IsOutputRedirected)
                Console.Clear();
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("============================================================");
            Console.WriteLine(collaborativeMode 
                ? "         COLLABORATIVE DOCUMENTS (LIVE EDITING)" 
                : "                 MY PRIVATE DOCUMENTS");
            Console.WriteLine("============================================================");
            Console.ResetColor();

            var docs = _documentDao.GetAllDocuments()
                .Where(d => collaborativeMode
                    ? d.IsCollaborative
                    : !d.IsCollaborative && d.OwnerID == _currentUser.UserID)
                .ToList();
            if (docs.Count == 0)
            {
                Console.WriteLine(collaborativeMode
                    ? "\nNo collaborative documents are available."
                    : "\nYou have no private documents. Create one first.");
                Console.WriteLine("\nPress ENTER to return...");
                Console.ReadLine();
                return;
            }

            Console.WriteLine();
            Console.WriteLine($"{"ID",-5} {"Title",-45} {"Created",-20}");
            Console.WriteLine(new string('-', 72));

            foreach (var d in docs)
            {
                var title = d.Title.Length > 42 ? d.Title[..39] + "..." : d.Title;
                Console.WriteLine($"#{d.DocumentID,-4} {title,-45} {d.CreatedAt:yyyy-MM-dd HH:mm}");
            }

            Console.WriteLine(new string('-', 72));
            Console.Write("\nEnter Document ID to open (or press ENTER to go back): ");
            var input = Console.ReadLine()?.Trim();
            if (string.IsNullOrEmpty(input)) return;

            if (int.TryParse(input, out var docId))
            {
                var doc = _documentDao.GetDocumentById(docId);
                if (doc == null)
                {
                    ShowErrorMessage($"Document #{docId} does not exist.");
                    return;
                }
                if (collaborativeMode != doc.IsCollaborative ||
                    (!doc.IsCollaborative && doc.OwnerID != _currentUser.UserID))
                {
                    ShowErrorMessage("That document is not available in this list.");
                    return;
                }

                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine($"\nOpening '{doc.Title}'...");
                Console.ResetColor();
                await Task.Delay(800);

                var session = _service.OpenSession(doc.DocumentID, _currentUser.UserID);
                var editor = new TerminalEditor(
                    _service,
                    _snapshotDao,
                    doc.DocumentID,
                    doc.Title,
                    _currentUser,
                    session);

                await editor.StartAsync();
            }
            else
            {
                ShowErrorMessage("Invalid Document ID.");
            }
        }

        private void ManageDocuments(bool rename)
        {
            if (!Console.IsOutputRedirected)
                Console.Clear();

            var action = rename ? "RENAME" : "DELETE";
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("============================================================");
            Console.WriteLine($"                    {action} DOCUMENT");
            Console.WriteLine("============================================================");
            Console.ResetColor();

            var documents = _documentDao.GetAllDocuments()
                .Where(document => rename
                    ? document.OwnerID == _currentUser.UserID
                    : document.IsCollaborative || document.OwnerID == _currentUser.UserID)
                .OrderBy(document => document.DocumentID)
                .ToList();

            if (documents.Count == 0)
            {
                Console.WriteLine(rename
                    ? "\nYou do not own any documents that can be renamed."
                    : "\nYou do not have any documents that can be deleted.");
                Console.WriteLine("\nPress ENTER to return...");
                Console.ReadLine();
                return;
            }

            Console.WriteLine();
            Console.WriteLine($"{"ID",-5} {"Type",-16} {"Title",-45}");
            Console.WriteLine(new string('-', 70));
            foreach (var document in documents)
            {
                Console.WriteLine($"#{document.DocumentID,-4} {(document.IsCollaborative ? "Collaborative" : "Private"),-16} {document.Title}");
            }

            Console.Write("\nEnter Document ID (or press ENTER to cancel): ");
            var input = Console.ReadLine()?.Trim();
            if (string.IsNullOrEmpty(input))
                return;
            if (!int.TryParse(input, out var documentId) ||
                documents.All(document => document.DocumentID != documentId))
            {
                ShowErrorMessage("Choose a valid document from the list.");
                return;
            }

            var selectedDocument = documents.First(document => document.DocumentID == documentId);
            if (rename)
            {
                Console.Write($"Enter new title for '{selectedDocument.Title}': ");
                var newTitle = Console.ReadLine();
                if (string.IsNullOrWhiteSpace(newTitle))
                {
                    ShowErrorMessage("Document title cannot be empty.");
                    return;
                }

                if (_service.RenameDocument(documentId, _currentUser.UserID, newTitle))
                {
                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine($"\nDocument renamed to '{newTitle.Trim()}'.");
                    Console.ResetColor();
                }
                else
                {
                    ShowErrorMessage("Document could not be renamed.");
                    return;
                }
            }
            else
            {
                Console.Write($"Delete '{selectedDocument.Title}'? Type Y to confirm: ");
                if (!string.Equals(Console.ReadLine()?.Trim(), "Y", StringComparison.OrdinalIgnoreCase))
                    return;

                if (_service.DeleteDocument(documentId, _currentUser.UserID))
                {
                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine($"\nDocument '{selectedDocument.Title}' deleted.");
                    Console.ResetColor();
                }
                else
                {
                    ShowErrorMessage("Document could not be deleted.");
                    return;
                }
            }

            Console.WriteLine("\nPress ENTER to return...");
            Console.ReadLine();
        }

        private void ShowDocumentHistoryAndRestore()
        {
            if (!Console.IsOutputRedirected)
                Console.Clear();
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("============================================================");
            Console.WriteLine("              DOCUMENT VERSION HISTORY & RESTORE");
            Console.WriteLine("============================================================");
            Console.ResetColor();

            var docs = _documentDao.GetAllDocuments()
                .Where(d => d.CanBeAccessedBy(_currentUser.UserID))
                .ToList();
            Console.WriteLine();
            foreach (var d in docs)
            {
                Console.WriteLine($"  #{d.DocumentID}: {d.Title}");
            }

            Console.Write("\nEnter Document ID to view history: ");
            if (!int.TryParse(Console.ReadLine(), out var docId)) return;

            var doc = _documentDao.GetDocumentById(docId);
            if (doc == null || !doc.CanBeAccessedBy(_currentUser.UserID))
            {
                ShowErrorMessage($"Document #{docId} not found or you do not have access.");
                return;
            }

            var snapshots = _snapshotDao.GetSnapshotsByDocument(docId);
            if (snapshots.Count == 0)
            {
                Console.WriteLine($"\nNo version snapshots recorded for '{doc.Title}'.");
                Console.WriteLine("\nPress ENTER to return...");
                Console.ReadLine();
                return;
            }

            Console.WriteLine($"\nVersion Snapshots for '{doc.Title}':");
            Console.WriteLine($"{"Snapshot ID",-15} {"Saved At",-25} {"Preview",-35}");
            Console.WriteLine(new string('-', 75));

            foreach (var s in snapshots)
            {
                var preview = s.SnapshotContent.Replace("\n", " ");
                if (preview.Length > 32) preview = preview[..32] + "...";
                Console.WriteLine($"#{s.SnapshotID,-14} {s.TakenAt:yyyy-MM-dd HH:mm:ss,-25} \"{preview}\"");
            }

            Console.WriteLine(new string('-', 75));
            Console.Write("\nEnter Snapshot ID to restore (or press ENTER to cancel): ");
            var snapInput = Console.ReadLine()?.Trim();
            if (string.IsNullOrEmpty(snapInput)) return;

            if (int.TryParse(snapInput, out var snapId))
            {
                var success = _service.RestoreVersion(docId, snapId);
                if (success)
                {
                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine($"\n[SUCCESS] Document '{doc.Title}' has been restored to Snapshot #{snapId} as a new version!");
                    Console.ResetColor();
                    Console.WriteLine("\nRestored Content Preview:");
                    Console.WriteLine(_service.GetDocumentSnapshot(docId));
                }
                else
                {
                    ShowErrorMessage("Failed to restore version.");
                }
            }
            Console.WriteLine("\nPress ENTER to return to menu...");
            Console.ReadLine();
        }

        private void SwitchUserProfile()
        {
            if (!Console.IsOutputRedirected)
                Console.Clear();
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("============================================================");
            Console.WriteLine("                    SWITCH USER PROFILE");
            Console.WriteLine("============================================================");
            Console.ResetColor();

            var users = _userDao.GetAllUsers();
            Console.WriteLine("\nAvailable Profiles:");
            Console.WriteLine($"{"ID",-5} {"Name",-25} {"Email",-35}");
            Console.WriteLine(new string('-', 65));

            foreach (var u in users)
            {
                var isCurrent = u.UserID == _currentUser.UserID ? " <- [ACTIVE]" : "";
                Console.WriteLine($"#{u.UserID,-4} {u.FullName,-25} {u.Email,-25}{isCurrent}");
            }

            Console.WriteLine(new string('-', 65));
            Console.WriteLine("  [N] Register a New User Profile");
            Console.Write("\nEnter User ID to switch to (or 'N' to register new): ");
            var input = Console.ReadLine()?.Trim();

            if (string.Equals(input, "N", StringComparison.OrdinalIgnoreCase))
            {
                Console.Write("First Name: ");
                var fn = Console.ReadLine() ?? "";
                Console.Write("Last Name: ");
                var ln = Console.ReadLine() ?? "";
                Console.Write("Email: ");
                var em = Console.ReadLine() ?? "";

                var newUser = new User(fn, ln, em);
                var newId = _userDao.AddUser(newUser);
                _currentUser = newUser;

                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine($"\nCreated and switched to profile: {_currentUser.FullName}!");
                Console.ResetColor();
                Thread.Sleep(1200);
            }
            else if (int.TryParse(input, out var uid))
            {
                var user = _userDao.GetUserById(uid);
                if (user != null)
                {
                    _currentUser = user;
                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine($"\nSwitched active profile to: {_currentUser.FullName}!");
                    Console.ResetColor();
                    Thread.Sleep(1200);
                }
                else
                {
                    ShowErrorMessage($"User #{uid} not found.");
                }
            }
        }

        private static void ShowErrorMessage(string message)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"\n{message}");
            Console.ResetColor();
            Console.WriteLine("Press ENTER to continue...");
            Console.ReadLine();
        }
    }
}
