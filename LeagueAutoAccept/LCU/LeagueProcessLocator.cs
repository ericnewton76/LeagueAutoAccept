using System;
using System.Diagnostics;
using System.Management;
using System.Text.RegularExpressions;

namespace LeagueAutoAccept.LCU
{
    /// <summary>Finds the League client, and reads how to reach it from its command line.</summary>
    internal static class LeagueProcessLocator
    {
        private const string ProcessName = "LeagueClientUx";

        private static readonly NLog.ILogger Log = NLog.LogManager.GetCurrentClassLogger();

        /// <returns>Null if League isn't running.</returns>
        public static int? FindProcessId()
        {
            Process[] processes = Process.GetProcessesByName(ProcessName);
            try
            {
                return processes.Length == 0 ? null : processes[0].Id;
            }
            finally
            {
                Array.ForEach(processes, process => process.Dispose());
            }
        }

        public static bool IsRunning() => FindProcessId() != null;

        /// <returns>Null if the command line can't be read, or not yet.</returns>
        public static LcuConnection ReadConnection(int processId)
        {
            string commandLine = null;
            using (var searcher = new ManagementObjectSearcher($"SELECT CommandLine FROM Win32_Process where ProcessId = {processId}"))
            using (var results = searcher.Get())
            {
                foreach (var result in results)
                {
                    commandLine = result["CommandLine"]?.ToString();
                    break;
                }
            }
            return Parse(processId, commandLine);
        }

        internal static LcuConnection Parse(int processId, string commandLine)
        {
            var port = Regex.Match(commandLine ?? "", @"--app-port=""?(\d+)""?");
            var token = Regex.Match(commandLine ?? "", @"--remoting-auth-token=([a-zA-Z0-9_-]+)");
            if (port.Success == false || token.Success == false)
            {
                Log.Warn("Failed to parse LCU auth data. portFound={0} tokenFound={1}", port.Success, token.Success);
                return null;
            }
            return new LcuConnection(processId, int.Parse(port.Groups[1].Value), token.Groups[1].Value);
        }
    }
}
