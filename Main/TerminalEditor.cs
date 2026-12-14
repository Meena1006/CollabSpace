using System.Collections.Concurrent;
using System.Text;
using CollabSpace.Dao;
using CollabSpace.Entity;
using CollabSpace.Exceptions;
using CollabSpace.Service;
using CollabSpace.Util;

namespace CollabSpace.Main
{
    /// <summary>
    /// High-performance Google Docs-style interactive console editor.
    /// Provides non-scrolling full-screen rendering, bright white visible text,
    /// arrow navigation, incremental operation generation, and real-time OT synchronization.
    /// </summary>
    public class TerminalEditor
    {
        private static readonly TimeSpan InactivityTimeout = TimeSpan.FromSeconds(10);

        private readonly ICollabSpaceService _service;
        private readonly IDocumentSnapshotDao _snapshotDao;

        private readonly int _documentId;
        private readonly string _documentTitle;
        private readonly User _currentUser;
        private readonly Session _session;

        private readonly StringBuilder _content = new();
        private int _cursorIndex = 0;
        private int _scrollOffset = 0;
        private string _statusMessage = "Ready";
        private DateTime _lastStatusTime = DateTime.UtcNow;
        private DateTime _lastUserActivityAt = DateTime.UtcNow;
        private bool _isRunning = true;
        private bool _sessionExpired;
        private bool _sessionClosed;
        private readonly object _renderLock = new();
        private readonly object _pendingOperationsLock = new();
        private readonly SortedDictionary<long, EditOperation> _pendingOperations = new();
        private long _documentRevision;
        private DateTime _lastOperationPollAt = DateTime.MinValue;
        private int _horizontalScrollOffset;
        private List<EditorPresenceInfo> _cachedEditorPresence = new();
        private DateTime _lastPresenceRefreshAt = DateTime.MinValue;

        private int _lastWidth = -1;
        private int _lastHeight = -1;

        public TerminalEditor(
            ICollabSpaceService service,
            IDocumentSnapshotDao snapshotDao,
            int documentId,
            string documentTitle,
            User currentUser,
            Session session)
        {
            _service = service;
            _snapshotDao = snapshotDao;
            _documentId = documentId;
            _documentTitle = documentTitle;
            _currentUser = currentUser;
            _session = session;

            // Load initial content and sanitize line breaks (never allow raw \r)
            var existingContent = _service.GetDocumentSnapshot(documentId) ?? string.Empty;
            existingContent = existingContent.Replace("\r\n", "\n").Replace("\r", "\n");
            _content.Append(existingContent);
            _cursorIndex = _content.Length;
        }

        public async Task StartAsync()
        {
            try
            {
                Console.Clear();
                Console.CursorVisible = true;
            }
            catch { }

            // Subscribe to live broadcast from peers
            _documentRevision = _service.Subscribe(_documentId, _session.SessionID, OnRemoteOperationReceived, out var initialContent);
            lock (_renderLock)
            {
                _content.Clear();
                _content.Append(initialContent.Replace("\r\n", "\n").Replace("\r", "\n"));
                _cursorIndex = _content.Length;
            }
            DiscardPendingTerminalInput();
            _lastUserActivityAt = DateTime.UtcNow;

            RenderScreen();

            // Main interactive keystroke loop
            var documentWasDeleted = false;
            while (_isRunning)
            {
                if (!_sessionExpired && DateTime.UtcNow - _lastUserActivityAt >= InactivityTimeout)
                {
                    ExpireSession();
                    RenderScreen();
                }

                var shouldPoll = (DateTime.UtcNow - _lastOperationPollAt).TotalMilliseconds >= 100;
                if (shouldPoll)
                {
                    foreach (var operation in _service.GetOperationsAfterRevision(_documentId, _documentRevision))
                        EnqueueOperation(operation);
                    _lastOperationPollAt = DateTime.UtcNow;
                }

                var shouldRender = ApplyPendingOperations();
                if (shouldPoll)
                {
                    try
                    {
                        if (_service.GetDocumentRevision(_documentId) > _documentRevision)
                            shouldRender = RefreshFromSharedState() || shouldRender;
                    }
                    catch (DocumentNotFoundException)
                    {
                        documentWasDeleted = true;
                        _isRunning = false;
                        break;
                    }
                }

                if (shouldRender)
                {
                    RenderScreen();
                }

                if (Console.KeyAvailable)
                {
                    var keyInfo = Console.ReadKey(intercept: true);
                    if (!_sessionExpired)
                    {
                        _lastUserActivityAt = DateTime.UtcNow;
                        _service.Heartbeat(_session.SessionID);
                    }
                    HandleKeyPress(keyInfo);
                    ApplyPendingOperations();
                    RenderScreen();
                }
                else
                {
                    await Task.Delay(25);
                }
            }

            // Cleanup when leaving editor
            _service.Unsubscribe(_documentId, _session.SessionID);

            // Auto-save snapshot on exit
            if (!documentWasDeleted && !_sessionExpired)
            {
                try
                {
                    var finalContent = _service.GetDocumentSnapshot(_documentId);
                    _snapshotDao.CreateSnapshot(new DocumentSnapshot(_documentId, finalContent));
                }
                catch (DocumentNotFoundException)
                {
                    documentWasDeleted = true;
                }
            }
            if (!_sessionClosed)
                _service.CloseSession(_session.SessionID);

            try
            {
                Console.Clear();
            }
            catch { }

            if (documentWasDeleted)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine($"\n[Document Deleted] '{_documentTitle}' was deleted by another user. This editor is closed.\n");
                Console.ResetColor();
                return;
            }

            if (_sessionExpired)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine($"\n[Session Expired] Editing session for '{_documentTitle}' expired. Returning to the main menu.\n");
                Console.ResetColor();
                return;
            }

            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"\n[Auto-Saved] Document '{_documentTitle}' saved successfully. Version updated.\n");
            Console.ResetColor();
        }

        private void HandleKeyPress(ConsoleKeyInfo key)
        {
            lock (_renderLock)
            {
                if (_sessionExpired)
                {
                    if (key.Key == ConsoleKey.Enter)
                    {
                        _isRunning = false;
                    }
                    else
                    {
                        SetStatus("Session expired. Press ENTER to return to the menu.");
                    }
                    return;
                }

                switch (key.Key)
                {
                    case ConsoleKey.Escape:
                        _isRunning = false;
                        break;

                    case ConsoleKey.LeftArrow:
                        if (_cursorIndex > 0) _cursorIndex--;
                        break;

                    case ConsoleKey.RightArrow:
                        if (_cursorIndex < _content.Length) _cursorIndex++;
                        break;

                    case ConsoleKey.UpArrow:
                        MoveCursorVertical(-1);
                        break;

                    case ConsoleKey.DownArrow:
                        MoveCursorVertical(1);
                        break;

                    case ConsoleKey.Home:
                        MoveCursorToLineStart();
                        break;

                    case ConsoleKey.End:
                        MoveCursorToLineEnd();
                        break;

                    case ConsoleKey.Backspace:
                        if (_cursorIndex > 0)
                        {
                            var delChar = _content[_cursorIndex - 1];
                            SubmitLocalOperation(new DeleteOperation(_documentId, _session.SessionID, _cursorIndex - 1, delChar.ToString()));
                        }
                        break;

                    case ConsoleKey.Delete:
                        if (_cursorIndex < _content.Length)
                        {
                            var delChar = _content[_cursorIndex];
                            SubmitLocalOperation(new DeleteOperation(_documentId, _session.SessionID, _cursorIndex, delChar.ToString()));
                        }
                        break;

                    case ConsoleKey.Enter:
                        InsertText("\n");
                        break;

                    case ConsoleKey.Tab:
                        InsertText("    ");
                        break;

                    default:
                        if (!char.IsControl(key.KeyChar))
                        {
                            InsertText(key.KeyChar.ToString());
                        }
                        break;
                }
            }
        }

        private void InsertText(string text)
        {
            text = text.Replace("\r", "");
            var op = new InsertOperation(_documentId, _session.SessionID, _cursorIndex, text);
            SubmitLocalOperation(op);
        }

        private void SubmitLocalOperation(EditOperation operation)
        {
            operation.BaseRevision = _documentRevision;
            try
            {
                var acceptedOperation = _service.SubmitOperation(_session.SessionID, operation);
                EnqueueOperation(acceptedOperation);
                SetStatus("Auto-saved");
            }
            catch (DocumentRevisionConflictException)
            {
                RefreshFromSharedState();
                SetStatus("Document changed; your last edit was not saved. Please try again.");
            }
            catch (DocumentNotFoundException)
            {
                _isRunning = false;
                SetStatus("Document was deleted by another user.");
            }
            catch (SessionExpiredException)
            {
                _sessionExpired = true;
                _sessionClosed = true;
                SetStatus("Session expired. Press ENTER to return to the menu.");
            }
        }

        private void ExpireSession()
        {
            _sessionExpired = true;
            _sessionClosed = true;
            SetStatus("Session expired. Press ENTER to return to the menu.");
            _service.CloseSession(_session.SessionID);
        }

        private void OnRemoteOperationReceived(EditOperation remoteOp)
        {
            if (remoteOp.SessionID != _session.SessionID)
            {
                EnqueueOperation(remoteOp);
            }
        }

        private void EnqueueOperation(EditOperation operation)
        {
            lock (_pendingOperationsLock)
            {
                if (operation.Revision > _documentRevision)
                    _pendingOperations[operation.Revision] = operation;
            }
        }

        private bool ApplyPendingOperations()
        {
            var appliedAny = false;
            lock (_renderLock)
            {
                while (true)
                {
                    EditOperation? operation;
                    lock (_pendingOperationsLock)
                    {
                        if (!_pendingOperations.Remove(_documentRevision + 1, out operation))
                            break;
                    }

                    var currentText = _content.ToString();
                    _content.Clear();
                    _content.Append(operation.ApplyTo(currentText));

                    if (operation.SessionID == _session.SessionID)
                    {
                        _cursorIndex = operation is InsertOperation
                            ? operation.PositionIndex + operation.Content.Length
                            : operation.PositionIndex;
                        SetStatus("Auto-saved");
                    }
                    else
                    {
                        if (operation is InsertOperation insertOp && insertOp.PositionIndex <= _cursorIndex)
                            _cursorIndex += insertOp.Content.Length;
                        else if (operation is DeleteOperation deleteOp && deleteOp.PositionIndex < _cursorIndex)
                            _cursorIndex = Math.Max(deleteOp.PositionIndex, _cursorIndex - deleteOp.Content.Length);

                        var peerName = GetPeerName(operation.SessionID);
                        var preview = operation.Content.Replace("\n", " ");
                        if (preview.Length > 20) preview = preview[..20] + "...";
                        SetStatus($"● {peerName} typed: \"{preview}\"");
                    }

                    _documentRevision = operation.Revision;
                    _cursorIndex = Math.Clamp(_cursorIndex, 0, _content.Length);
                    appliedAny = true;
                }
            }
            return appliedAny;
        }

        private bool RefreshFromSharedState()
        {
            var state = _service.GetDocumentState(_documentId);
            lock (_renderLock)
            {
                if (state.Revision < _documentRevision)
                    return false;

                _content.Clear();
                _content.Append(state.Content.Replace("\r\n", "\n").Replace("\r", "\n"));
                _documentRevision = state.Revision;
                _cursorIndex = Math.Clamp(_cursorIndex, 0, _content.Length);
                _horizontalScrollOffset = 0;

                lock (_pendingOperationsLock)
                {
                    foreach (var revision in _pendingOperations.Keys
                                 .Where(revision => revision <= _documentRevision)
                                 .ToArray())
                    {
                        _pendingOperations.Remove(revision);
                    }
                }
            }
            SetStatus("Document refreshed from latest shared version");
            return true;
        }

        private string GetPeerName(int sessionId)
        {
            return _service.GetEditorName(sessionId);
        }

        private void MoveCursorVertical(int lineDelta)
        {
            var text = _content.ToString();
            var (curLine, curCol) = GetLineAndColumn(text, _cursorIndex);
            var lines = text.Split('\n');
            var targetLine = Math.Clamp(curLine + lineDelta, 0, lines.Length - 1);
            var targetCol = Math.Min(curCol, lines[targetLine].Length);

            var newIndex = 0;
            for (int i = 0; i < targetLine; i++)
            {
                newIndex += lines[i].Length + 1; // +1 for '\n'
            }
            newIndex += targetCol;
            _cursorIndex = Math.Clamp(newIndex, 0, _content.Length);
        }

        private void MoveCursorToLineStart()
        {
            var text = _content.ToString();
            var lastNewline = _cursorIndex == 0 ? -1 : text.LastIndexOf('\n', _cursorIndex - 1);
            _cursorIndex = lastNewline == -1 ? 0 : lastNewline + 1;
        }

        private void MoveCursorToLineEnd()
        {
            var text = _content.ToString();
            var nextNewline = text.IndexOf('\n', _cursorIndex);
            _cursorIndex = nextNewline == -1 ? text.Length : nextNewline;
        }

        private static (int Line, int Column) GetLineAndColumn(string text, int index)
        {
            int line = 0;
            int col = 0;
            index = Math.Clamp(index, 0, text.Length);

            for (int i = 0; i < index; i++)
            {
                if (text[i] == '\n')
                {
                    line++;
                    col = 0;
                }
                else
                {
                    col++;
                }
            }
            return (line, col);
        }

        private void SetStatus(string message)
        {
            _statusMessage = message;
            _lastStatusTime = DateTime.UtcNow;
        }

        private void RenderScreen()
        {
            lock (_renderLock)
            {
                try
                {
                    int windowWidth = 80;
                    int windowHeight = 25;
                    try
                    {
                        if (Console.WindowWidth > 20) windowWidth = Console.WindowWidth;
                        if (Console.WindowHeight > 10) windowHeight = Console.WindowHeight;
                    }
                    catch { }

                    // If terminal size changed, clear completely to avoid leftover artifacts
                    if (windowWidth != _lastWidth || windowHeight != _lastHeight)
                    {
                        Console.Clear();
                        _lastWidth = windowWidth;
                        _lastHeight = windowHeight;
                    }

                    // Reset cursor to top-left of the viewport
                    Console.SetCursorPosition(0, 0);

                    var ruleWidth = Math.Min(windowWidth - 1, 80);
                    var rule = new string('=', ruleWidth);
                    var subrule = new string('-', ruleWidth);

                    // 1. Header Line 0: Document Title & Controls
                    Console.ForegroundColor = ConsoleColor.Cyan;
                    Console.Write("  COLLABSPACE DOCUMENT: ");
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    var titleSnippet = _documentTitle.Length > 28 ? _documentTitle[..25] + "..." : _documentTitle;
                    Console.Write(titleSnippet);
                    Console.ForegroundColor = ConsoleColor.DarkCyan;
                    Console.Write(" | [ESC: Save & Exit]");
                    Console.WriteLine(new string(' ', Math.Max(0, windowWidth - (46 + titleSnippet.Length) - 1)));

                    // 2. Header Line 1: Connected Users Banner
                    if ((DateTime.UtcNow - _lastPresenceRefreshAt).TotalMilliseconds >= 500)
                    {
                        _cachedEditorPresence = _service.GetLivePresence(_documentId);
                        _lastPresenceRefreshAt = DateTime.UtcNow;
                    }
                    var editors = _cachedEditorPresence;
                    var editorNames = editors.Select(e => e.UserID == _currentUser.UserID ? $"{e.UserName} (You)" : e.UserName).ToList();
                    if (!editorNames.Contains($"{_currentUser.FullName} (You)"))
                        editorNames.Insert(0, $"{_currentUser.FullName} (You)");

                    Console.ForegroundColor = ConsoleColor.White;
                    Console.Write("  Editors: ");
                    Console.ForegroundColor = ConsoleColor.Green;
                    var namesStr = string.Join(", ", editorNames);
                    if (namesStr.Length > windowWidth - 14) namesStr = namesStr[..(windowWidth - 17)] + "...";
                    Console.Write(namesStr);
                    Console.WriteLine(new string(' ', Math.Max(0, windowWidth - (11 + namesStr.Length) - 1)));

                    // 3. Header Line 2: Divider
                    Console.ForegroundColor = ConsoleColor.DarkGray;
                    Console.WriteLine(subrule.PadRight(windowWidth - 1));

                    // 4. Header Line 3: Column Banner
                    Console.ForegroundColor = ConsoleColor.DarkYellow;
                    Console.Write("   LN | ");
                    Console.ForegroundColor = ConsoleColor.Cyan;
                    Console.Write("DOCUMENT CONTENT");
                    Console.WriteLine(new string(' ', Math.Max(0, windowWidth - 25)));
                    Console.ResetColor();

                    // Calculate viewport boundaries
                    int contentStartRow = 4;
                    int footerRowCount = 3;
                    int maxVisibleLines = Math.Max(1, windowHeight - contentStartRow - footerRowCount - 1);

                    var contentText = _content.ToString();
                    var lines = contentText.Split('\n');
                    var (curLine, curCol) = GetLineAndColumn(contentText, _cursorIndex);
                    var lineNumberWidth = Math.Max(5, lines.Length.ToString().Length);
                    var contentPrefixWidth = lineNumberWidth + 3;
                    var visibleTextWidth = Math.Max(1, windowWidth - contentPrefixWidth - 1);

                    // Viewport follow cursor logic
                    if (curLine < _scrollOffset)
                    {
                        _scrollOffset = curLine;
                    }
                    else if (curLine >= _scrollOffset + maxVisibleLines)
                    {
                        _scrollOffset = curLine - maxVisibleLines + 1;
                    }

                    if (curCol < _horizontalScrollOffset)
                    {
                        _horizontalScrollOffset = curCol;
                    }
                    else if (curCol >= _horizontalScrollOffset + visibleTextWidth)
                    {
                        _horizontalScrollOffset = curCol - visibleTextWidth + 1;
                    }

                    // 5. Document Content Rows (Rows 4 to 4 + maxVisibleLines - 1)
                    for (int i = 0; i < maxVisibleLines; i++)
                    {
                        int lineIndex = _scrollOffset + i;
                        if (lineIndex < lines.Length)
                        {
                            var cleanLine = lines[lineIndex].Replace("\r", "");
                            var lineOffset = lineIndex == curLine ? _horizontalScrollOffset : 0;
                            if (lineOffset >= cleanLine.Length)
                                cleanLine = string.Empty;
                            else if (lineOffset > 0)
                                cleanLine = cleanLine[lineOffset..];
                            if (cleanLine.Length > visibleTextWidth)
                                cleanLine = cleanLine[..visibleTextWidth];
                            Console.ForegroundColor = ConsoleColor.DarkGray;
                            Console.Write((lineIndex + 1).ToString().PadLeft(lineNumberWidth));
                            Console.Write(" | ");

                            // PRINT DOCUMENT TEXT IN BRIGHT WHITE!
                            Console.ForegroundColor = ConsoleColor.White;
                            Console.Write(cleanLine);

                            int lineChars = contentPrefixWidth + cleanLine.Length;
                            int pad = Math.Max(0, windowWidth - lineChars - 1);
                            Console.WriteLine(new string(' ', pad));
                        }
                        else
                        {
                            // Blank row below content
                            Console.ForegroundColor = ConsoleColor.DarkGray;
                            Console.Write(new string(' ', lineNumberWidth - 2));
                            Console.Write("LN | ");
                            Console.WriteLine(new string(' ', Math.Max(0, windowWidth - contentPrefixWidth - 1)));
                        }
                    }

                    // 6. Footer Line 1: Divider
                    Console.ForegroundColor = ConsoleColor.DarkGray;
                    Console.WriteLine(subrule.PadRight(windowWidth - 1));

                    // 7. Footer Line 2: Status Bar
                    Console.ForegroundColor = ConsoleColor.White;
                    Console.Write("  Status: ");
                    Console.ForegroundColor = _sessionExpired ? ConsoleColor.Red : ConsoleColor.Green;
                    Console.Write(_sessionExpired ? "Session Expired " : "Connected ● ");
                    Console.ForegroundColor = ConsoleColor.White;
                    Console.Write($"| Ln {curLine + 1}, Col {curCol + 1} | Chars: {_content.Length} | ");
                    Console.ForegroundColor = ConsoleColor.Cyan;
                    Console.Write("Auto-save: ON ");
                    Console.WriteLine(new string(' ', Math.Max(0, windowWidth - 65)));

                    // 8. Footer Line 3: Notification Banner
                    if (_sessionExpired || (DateTime.UtcNow - _lastStatusTime).TotalSeconds < 5)
                    {
                        Console.ForegroundColor = ConsoleColor.Yellow;
                        var notification = $"  >> {_statusMessage}";
                        if (notification.Length >= windowWidth)
                            notification = notification[..(windowWidth - 1)];
                        Console.Write(notification.PadRight(windowWidth - 1));
                    }
                    else
                    {
                        Console.Write(new string(' ', windowWidth - 1));
                    }
                    Console.ResetColor();

                    // Position the hardware cursor at user's current insertion position
                    int targetRow = contentStartRow + (curLine - _scrollOffset);
                    int targetCol = contentPrefixWidth + curCol - _horizontalScrollOffset;
                    if (targetRow >= contentStartRow && targetRow < contentStartRow + maxVisibleLines &&
                        targetCol >= contentPrefixWidth && targetCol < windowWidth)
                    {
                        Console.SetCursorPosition(targetCol, targetRow);
                    }
                }
                catch
                {
                    // Guard against fast terminal resizing
                }
            }
        }

        private static void DiscardPendingTerminalInput()
        {
            if (Console.IsInputRedirected)
                return;

            while (Console.KeyAvailable)
                Console.ReadKey(intercept: true);
        }

    }
}
