using System.Collections.Concurrent;
using System.Diagnostics;

namespace CollabSpace.Util
{
    /// <summary>
    /// Measures and calculates end-to-end latency metrics (submission -> OT merge -> broadcast fan-out).
    /// </summary>
    public class LatencyTracker
    {
        private readonly ConcurrentBag<double> _latenciesMs = new();
        private long _totalOperationsMerged;

        public void RecordOperationLatency(double elapsedMs)
        {
            _latenciesMs.Add(elapsedMs);
            Interlocked.Increment(ref _totalOperationsMerged);
        }

        public long TotalOperationsMerged => Interlocked.Read(ref _totalOperationsMerged);

        public LatencyReport GetReport()
        {
            var snapshot = _latenciesMs.ToArray();
            if (snapshot.Length == 0)
            {
                return new LatencyReport
                {
                    TotalCount = 0,
                    AverageMs = 0,
                    MinMs = 0,
                    MaxMs = 0,
                    P50Ms = 0,
                    P95Ms = 0,
                    P99Ms = 0
                };
            }

            Array.Sort(snapshot);
            var count = snapshot.Length;
            var sum = snapshot.Sum();

            return new LatencyReport
            {
                TotalCount = count,
                AverageMs = sum / count,
                MinMs = snapshot[0],
                MaxMs = snapshot[^1],
                P50Ms = snapshot[(int)(count * 0.50)],
                P95Ms = snapshot[(int)Math.Min(count - 1, count * 0.95)],
                P99Ms = snapshot[(int)Math.Min(count - 1, count * 0.99)]
            };
        }

        public void Reset()
        {
            _latenciesMs.Clear();
            Interlocked.Exchange(ref _totalOperationsMerged, 0);
        }
    }

    public record LatencyReport
    {
        public int TotalCount { get; init; }
        public double AverageMs { get; init; }
        public double MinMs { get; init; }
        public double MaxMs { get; init; }
        public double P50Ms { get; init; }
        public double P95Ms { get; init; }
        public double P99Ms { get; init; }

        public override string ToString()
        {
            return $"Count={TotalCount}, Avg={AverageMs:F2}ms, Min={MinMs:F2}ms, Max={MaxMs:F2}ms, P50={P50Ms:F2}ms, P95={P95Ms:F2}ms, P99={P99Ms:F2}ms";
        }
    }
}
