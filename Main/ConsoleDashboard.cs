using CollabSpace.Dao;
using CollabSpace.Entity;
using CollabSpace.Service;

namespace CollabSpace.Main
{
    /// <summary>
    /// Renders a live-updating text dashboard in the console.
    /// Displays presence, throughput, active documents, and version info.
    /// </summary>
    public class ConsoleDashboard
    {
        private readonly ICollabSpaceService _service;
        private readonly IDocumentDao _documentDao;
        private readonly IEditOperationDao _editOpDao;

        public ConsoleDashboard(ICollabSpaceService service, IDocumentDao documentDao, IEditOperationDao editOpDao)
        {
            _service = service;
            _documentDao = documentDao;
            _editOpDao = editOpDao;
        }

        public void RenderHeader(string title)
        {
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("================================================================================");
            Console.WriteLine($"  COLLABSPACE - REAL-TIME COLLABORATIVE DOCUMENT PLATFORM");
            Console.WriteLine($"  {title}");
            Console.WriteLine("================================================================================");
            Console.ResetColor();
        }

        public void DisplayLivePresence(int documentId)
        {
            var doc = _documentDao.GetDocumentById(documentId);
            var title = doc != null ? doc.Title : $"Document #{documentId}";

            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"--- LIVE PRESENCE FOR: {title} (Doc #{documentId}) ---");
            Console.ResetColor();

            var editors = _service.GetLivePresence(documentId);
            if (editors.Count == 0)
            {
                Console.ForegroundColor = ConsoleColor.DarkGray;
                Console.WriteLine("  No active editors currently in this document.");
                Console.ResetColor();
                return;
            }

            Console.WriteLine($"{"User Name",-20} {"Session ID",-12} {"Status",-10} {"Cursor Index",-15} {"Last Active",-20}");
            Console.WriteLine(new string('-', 77));

            foreach (var editor in editors)
            {
                Console.WriteLine($"{editor.UserName,-20} #{editor.SessionID,-11} {editor.Status,-10} Position {editor.CursorPosition,-6} {editor.LastActiveAt:HH:mm:ss}");
            }
        }

        public void DisplayThroughputAndLatency()
        {
            var report = _service.GetLatencyReport();
            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("--- RUNNING REAL-TIME PERFORMANCE METRICS ---");
            Console.ResetColor();

            Console.WriteLine($"  Total Operations Processed: {report.TotalCount}");
            Console.WriteLine($"  Average Latency:            {report.AverageMs:F2} ms");
            Console.WriteLine($"  Min / Max Latency:          {report.MinMs:F2} ms / {report.MaxMs:F2} ms");
            Console.WriteLine($"  Median Latency (P50):       {report.P50Ms:F2} ms");
            Console.WriteLine($"  95th Percentile (P95):      {report.P95Ms:F2} ms");
            Console.WriteLine($"  99th Percentile (P99):      {report.P99Ms:F2} ms");

            var status = report.AverageMs < 300 ? "PASS (< 300 ms target)" : "EXCEEDED";
            var color = report.AverageMs < 300 ? ConsoleColor.Green : ConsoleColor.Red;
            Console.ForegroundColor = color;
            Console.WriteLine($"  SLA Acceptance Status:      {status}");
            Console.ResetColor();
        }

        public void DisplayMostActiveDocuments(int topN = 5)
        {
            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Magenta;
            Console.WriteLine($"--- TOP {topN} MOST ACTIVELY EDITED DOCUMENTS ---");
            Console.ResetColor();

            var docs = _documentDao.GetAllDocuments();
            var ops = _editOpDao.GetAllOperations();

            var activeStats = _service.GetMostActiveDocuments(docs, ops, topN);

            if (activeStats.Count == 0)
            {
                Console.ForegroundColor = ConsoleColor.DarkGray;
                Console.WriteLine("  No document activity recorded yet.");
                Console.ResetColor();
                return;
            }

            Console.WriteLine($"{"Rank",-6} {"Doc ID",-8} {"Document Title",-45} {"Operations",-12}");
            Console.WriteLine(new string('-', 75));

            int rank = 1;
            foreach (var stat in activeStats)
            {
                var title = stat.Title.Length > 42 ? stat.Title[..39] + "..." : stat.Title;
                Console.WriteLine($"#{rank,-5} #{stat.DocumentID,-7} {title,-45} {stat.OperationCount,-12}");
                rank++;
            }
        }
    }
}
