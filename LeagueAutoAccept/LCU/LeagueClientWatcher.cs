using System;
using System.Threading;

namespace LeagueAutoAccept.LCU
{
    /// <summary>Reports when League opens and closes. A restart is reported as both.</summary>
    internal sealed class LeagueClientWatcher
    {
        private const int PauseMilliseconds = 2000;

        private static readonly NLog.ILogger Log = NLog.LogManager.GetCurrentClassLogger();

        private readonly Func<int?> findProcessId;
        private readonly Func<int, LcuConnection> readConnection;
        private readonly Action<LcuConnection> opened;
        private readonly Action stillOpen;
        private readonly Action closed;

        // Null while League is closed
        private int? currentProcessId;
        private bool isClosedReported;

        /// <param name="readConnection">Returns null if League can't be reached yet.</param>
        /// <param name="stillOpen">Called every time that nothing changed since League opened.</param>
        public LeagueClientWatcher(Func<int?> findProcessId, Func<int, LcuConnection> readConnection, Action<LcuConnection> opened, Action stillOpen, Action closed)
        {
            this.findProcessId = findProcessId;
            this.readConnection = readConnection;
            this.opened = opened;
            this.stillOpen = stillOpen;
            this.closed = closed;
        }

        public void Run()
        {
            while (true)
            {
                Check();
                Thread.Sleep(PauseMilliseconds);
            }
        }

        /// <summary>Looks once. What fails is tried again the next time.</summary>
        internal void Check()
        {
            try
            {
                int? processId = findProcessId();
                if (processId != null && processId == currentProcessId)
                {
                    stillOpen();
                    return;
                }

                currentProcessId = null;
                if (isClosedReported == false)
                {
                    closed();
                    isClosedReported = true;
                }

                LcuConnection connection = processId == null ? null : readConnection(processId.Value);
                if (connection != null)
                {
                    // Also after a failure halfway, closing has to be reported again
                    isClosedReported = false;
                    opened(connection);
                    currentProcessId = processId;
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Checking whether League is open failed.");
            }
        }
    }
}
