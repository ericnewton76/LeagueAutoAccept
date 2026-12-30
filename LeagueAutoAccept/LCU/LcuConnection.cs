namespace LeagueAutoAccept.LCU
{
    /// <summary>How to reach one running League client. A restarted client gets a new one.</summary>
    internal sealed record LcuConnection(int ProcessId, int Port, string Token)
    {
        // Keeps the token out of the logs
        public override string ToString() => $"process {ProcessId}, port {Port}";
    }
}
