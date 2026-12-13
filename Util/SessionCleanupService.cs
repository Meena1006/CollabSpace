using CollabSpace.Dao;
using CollabSpace.Entity;

namespace CollabSpace.Util
{
    /// <summary>
    /// Background scheduled task running a PeriodicTimer every 30 seconds to clean up stale sessions.
    /// Closes sessions inactive past 120 seconds and releases any held section locks.
    /// </summary>
    public class SessionCleanupService : IDisposable
    {
        private readonly ISessionDao _sessionDao;
        private readonly PresenceManager? _presenceManager;
        private readonly TimeSpan _sweepInterval;
        private readonly TimeSpan _staleThreshold;
        private CancellationTokenSource? _cts;
        private Task? _timerTask;

        public event Action<int>? OnSessionExpired;

        public SessionCleanupService(
            ISessionDao sessionDao,
            PresenceManager? presenceManager = null,
            TimeSpan? sweepInterval = null,
            TimeSpan? staleThreshold = null)
        {
            _sessionDao = sessionDao ?? throw new ArgumentNullException(nameof(sessionDao));
            _presenceManager = presenceManager;
            _sweepInterval = sweepInterval ?? TimeSpan.FromSeconds(30);
            _staleThreshold = staleThreshold ?? TimeSpan.FromSeconds(120);
        }

        public void Start()
        {
            if (_timerTask != null) return;
            _cts = new CancellationTokenSource();
            _timerTask = Task.Run(() => RunTimerLoopAsync(_cts.Token));
        }

        public void Stop()
        {
            _cts?.Cancel();
            try
            {
                _timerTask?.Wait(TimeSpan.FromSeconds(2));
            }
            catch (AggregateException)
            {
                // Expected on cancellation
            }
            _timerTask = null;
        }

        private async Task RunTimerLoopAsync(CancellationToken token)
        {
            using var timer = new PeriodicTimer(_sweepInterval);
            try
            {
                while (await timer.WaitForNextTickAsync(token))
                {
                    PerformSweep(DateTime.UtcNow);
                }
            }
            catch (OperationCanceledException)
            {
                // Clean shutdown
            }
        }

        /// <summary>
        /// Performs a sweep to identify and expire stale sessions. Can be invoked directly in unit tests.
        /// </summary>
        public int PerformSweep(DateTime now)
        {
            var activeSessions = _sessionDao.GetSessionsByStatus("Active");
            var expiredCount = 0;

            foreach (var session in activeSessions)
            {
                if (session.IsStale(now, _staleThreshold))
                {
                    session.Status = "Expired";
                    _sessionDao.UpdateSession(session);
                    _presenceManager?.RemoveSession(session.SessionID);
                    OnSessionExpired?.Invoke(session.SessionID);
                    expiredCount++;
                }
            }

            return expiredCount;
        }

        public void Dispose()
        {
            Stop();
            _cts?.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}
