namespace LeagueAutoAccept
{
    /// <summary>
    /// Measures how long a polled value has stayed the same.
    /// </summary>
    internal class StaleTimer
    {
        private string lastSnapshot;
        private long firstSeen;

        /// <param name="snapshot">The value from this poll</param>
        /// <param name="now">Current time in milliseconds, from a clock that never goes backwards</param>
        /// <returns>Milliseconds since this value was first seen, or 0 if it just changed</returns>
        public long MillisecondsSinceChange(string snapshot, long now)
        {
            if (snapshot != lastSnapshot)
            {
                lastSnapshot = snapshot;
                firstSeen = now;
            }
            return now - firstSeen;
        }
    }
}
