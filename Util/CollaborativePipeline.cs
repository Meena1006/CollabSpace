using System.Threading.Channels;
using CollabSpace.Dao;
using CollabSpace.Entity;
using CollabSpace.Service;

namespace CollabSpace.Util
{
    /// <summary>
    /// Real-time asynchronous processing pipeline using System.Threading.Channels.
    /// Manages bounded event queuing, concurrent producer tasks, and worker consumer processing.
    /// </summary>
    public class CollaborativePipeline
    {
        private readonly ICollabSpaceService _service;
        private readonly LatencyTracker _latencyTracker;
        private readonly Channel<EditOperation> _eventChannel;
        private readonly List<Task> _consumerTasks = new();
        private readonly CancellationTokenSource _cts = new();

        public CollaborativePipeline(ICollabSpaceService service, LatencyTracker latencyTracker, int channelCapacity = 1000, int consumerCount = 4)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _latencyTracker = latencyTracker ?? throw new ArgumentNullException(nameof(latencyTracker));

            var options = new BoundedChannelOptions(channelCapacity)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = false,
                SingleWriter = false
            };

            _eventChannel = Channel.CreateBounded<EditOperation>(options);

            // Spin up consumer worker pool
            for (int i = 0; i < consumerCount; i++)
            {
                _consumerTasks.Add(Task.Run(() => ConsumerWorkerLoopAsync(_cts.Token)));
            }
        }

        /// <summary>
        /// Publishes an edit operation to the bounded channel asynchronously.
        /// </summary>
        public async ValueTask EnqueueOperationAsync(EditOperation op, CancellationToken token = default)
        {
            await _eventChannel.Writer.WriteAsync(op, token);
        }

        private async Task ConsumerWorkerLoopAsync(CancellationToken token)
        {
            var reader = _eventChannel.Reader;
            while (await reader.WaitToReadAsync(token))
            {
                while (reader.TryRead(out var op))
                {
                    try
                    {
                        _service.SubmitOperation(op.SessionID, op);
                    }
                    catch (Exception ex)
                    {
                        // Handle or log failed operation (e.g. expired session)
                        Console.WriteLine($"[Pipeline Worker Warning] {ex.Message}");
                    }
                }
            }
        }

        /// <summary>
        /// Executes the formal acceptance load simulation:
        /// 30 concurrent editors spread across 10 shared documents.
        /// </summary>
        public async Task<LatencyReport> RunSimulationAsync(
            int editorCount = 30,
            int documentCount = 10,
            int operationsPerEditor = 10,
            int delayBetweenEditsMs = 20)
        {
            _latencyTracker.Reset();
            var sessions = new List<Session>();

            // Open sessions for 30 editors across 10 documents
            for (int i = 0; i < editorCount; i++)
            {
                var docId = (i % documentCount) + 1;
                var userId = (i % 12) + 1;
                try
                {
                    var session = _service.OpenSession(docId, userId);
                    sessions.Add(session);
                }
                catch
                {
                    // Fallback session for mocked environments
                    sessions.Add(new Session(i + 1, docId, userId, DateTime.UtcNow, DateTime.UtcNow, "Active"));
                }
            }

            var samplePhrases = new[]
            {
                "Concurrent edit test line. ",
                "Operational transformation merge verification. ",
                "Inkwell collaborative document sentence. ",
                "Real-time update propagated across editors. ",
                "Fast bounded channel event processed. "
            };

            // Spawn concurrent producer tasks
            var producerTasks = sessions.Select(session => Task.Run(async () =>
            {
                var rnd = new Random(session.SessionID * 37);

                for (int opIdx = 0; opIdx < operationsPerEditor; opIdx++)
                {
                    var isInsert = rnd.Next(10) > 2; // 80% insert, 20% delete
                    var pos = rnd.Next(0, 150);

                    EditOperation op;
                    if (isInsert)
                    {
                        var text = samplePhrases[rnd.Next(samplePhrases.Length)];
                        op = new InsertOperation(session.DocumentID, session.SessionID, pos, text);
                    }
                    else
                    {
                        op = new DeleteOperation(session.DocumentID, session.SessionID, Math.Max(0, pos - 5), "test");
                    }

                    // Enqueue to pipeline
                    await EnqueueOperationAsync(op);

                    if (delayBetweenEditsMs > 0)
                    {
                        await Task.Delay(rnd.Next(delayBetweenEditsMs / 2, delayBetweenEditsMs * 2));
                    }
                }
            })).ToArray();

            // Wait for all producers to finish generating operations
            await Task.WhenAll(producerTasks);

            // Wait for the channel to drain
            while (_eventChannel.Reader.Count > 0)
            {
                await Task.Delay(20);
            }
            await Task.Delay(100);

            // Close all simulated sessions
            foreach (var session in sessions)
            {
                _service.CloseSession(session.SessionID);
            }

            return _latencyTracker.GetReport();
        }

        public void Stop()
        {
            _cts.Cancel();
            _eventChannel.Writer.Complete();
        }
    }
}
