using CollabSpace.Dao;
using CollabSpace.Main;
using CollabSpace.Service;
using CollabSpace.Util;

namespace CollabSpace
{
    internal class Program
    {
        private static async Task Main(string[] args)
        {
            Console.Title = "CollabSpace - Real-Time Collaborative Document Editor";

            // Wire up dependencies
            var userDao = new UserDao();
            var documentDao = new DocumentDao();
            var sessionDao = new SessionDao();
            var editOpDao = new EditOperationDao();
            var snapshotDao = new DocumentSnapshotDao();

            var merger = new OperationMerger();
            var presenceManager = new PresenceManager();
            var latencyTracker = new LatencyTracker();

            var service = new CollabSpaceServiceImpl(
                userDao,
                documentDao,
                sessionDao,
                editOpDao,
                snapshotDao,
                merger,
                presenceManager,
                latencyTracker);

            var pipeline = new CollaborativePipeline(service, latencyTracker);
            var cleanupService = new SessionCleanupService(sessionDao, presenceManager);

            // Optional automated benchmark flag for grading or pipeline performance testing
            if (args.Length > 0 && args[0].Equals("--simulate", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine("Running automated 30-editor concurrency benchmark...");
                var report = await pipeline.RunSimulationAsync(30, 10, 10, 5);
                Console.WriteLine($"\nBenchmark Latency Report: {report}");
                var pass = report.AverageMs < 300;
                Console.WriteLine($"SLA Test Result (< 300ms target): {(pass ? "PASSED" : "FAILED")}");
                Environment.Exit(pass ? 0 : 1);
                return;
            }

            var mainModule = new MainModule(
                service,
                userDao,
                documentDao,
                sessionDao,
                snapshotDao,
                cleanupService);

            await mainModule.RunAsync();
        }
    }
}
