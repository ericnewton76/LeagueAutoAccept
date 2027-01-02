using System.Diagnostics;
using System.Threading;

namespace LeagueAutoAccept
{
    /// <summary>Waits between two polls, but not longer than until something changes in League.</summary>
    internal sealed class PollSignal
    {
        private readonly int minimumMilliseconds;
        private readonly AutoResetEvent changed = new(false);

        /// <param name="minimumMilliseconds">
        /// Changes often come in bursts, also because of what the app does itself. They share one poll.
        /// </param>
        public PollSignal(int minimumMilliseconds = 250)
        {
            this.minimumMilliseconds = minimumMilliseconds;
        }

        /// <summary>Ends the current wait, or else the next one. Safe to call from any thread.</summary>
        public void Set() => changed.Set();

        public void Wait(int milliseconds)
        {
            long start = Stopwatch.GetTimestamp();
            if (changed.WaitOne(milliseconds) == false)
            {
                return;
            }

            int remaining = minimumMilliseconds - (int)Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            if (remaining > 0)
            {
                Thread.Sleep(remaining);
            }
            // The next poll sees everything that changed until now
            changed.Reset();
        }
    }
}
