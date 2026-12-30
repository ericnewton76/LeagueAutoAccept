using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json.Nodes;
using LeagueAutoAccept.Settings;
using LeagueAutoAccept.Terminal;

namespace LeagueAutoAccept
{
    internal class Updater
    {
        private static readonly NLog.ILogger Log = NLog.LogManager.GetCurrentClassLogger();

        public static string appVersion;

        public static void initialize(IAppUi ui)
        {
            string version = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>().InformationalVersion;
            appVersion = shortVersion(version);
            
            if (!Debugger.IsAttached)
            {
                if (SettingsStore.Current.DisableUpdateCheck.Value == false)
                {
                    versionCheck(ui);
                }
            }
        }

        private static void versionCheck(IAppUi ui)
        {
            string releaseResp;
            using (ui.ShowWhile(Strings.Get("checking_for_update")))
            {
                releaseResp = webRequest("https://api.github.com/repos/sweetriverfish/LeagueAutoAccept/releases/latest");
            }
            if (releaseResp == null)
            {
                // Network error
                showFailure(ui, timeoutSeconds: 2);
            }
            else
            {
                try
                {
                    var latestRelease = JsonNode.Parse(releaseResp);

                    var latestTag = (string)latestRelease["tag_name"];

                    if (isNewer(latestTag, Assembly.GetExecutingAssembly().GetName().Version, isPrerelease: appVersion.Contains('-')) == false)
                    {
                        // Running the latest version, or one that isn't released yet
                        using (ui.ShowWhile(Strings.Get("no_update_found")))
                        {
                            Thread.Sleep(178);
                        }
                        return;
                    }
                    else
                    {
                        // Running an older version than the latest release, suggest an update
                        ui.ShowMessage(new[]
                        {
                            Strings.Get("update_found"),
                            string.Format(Strings.Get("current_latest_version_format"), appVersion, latestTag),
                            "",
                            Strings.Get("latest_version_found_at"),
                            "github.com/sweetriverfish/LeagueAutoAccept/releases/latest",
                            "",
                            Strings.Get("disable_check_in_settings")
                        }, MessageBoxButtons.OK, timeoutSeconds: 5);
                    }
                }
                catch
                {
                    // Default case, in case github changes the json format or something idk
                    showFailure(ui, timeoutSeconds: 5);
                }
            }
        }

        /// <summary>Turns a version such as "4.0.0-beta.12+(commit)" into "4.0-beta.12".</summary>
        internal static string shortVersion(string version)
        {
            string[] parts = version.Split('+')[0].Split('-', 2);
            string number = parts[0].EndsWith(".0") && parts[0].Count(c => c == '.') == 2 ? parts[0][..^2] : parts[0];
            return parts.Length == 2 ? number + "-" + parts[1] : number;
        }

        /// <summary>Whether a release tag such as "v3.7" is a later version than the current one.</summary>
        /// <param name="isPrerelease">Whether the current version is an alpha or beta, which its final release replaces.</param>
        /// <exception cref="FormatException">The tag isn't a version.</exception>
        internal static bool isNewer(string tag, Version current, bool isPrerelease = false)
        {
            string number = tag.TrimStart('v', 'V');
            // Version needs at least two parts
            Version latest = Version.Parse(number.Contains('.') ? number : number + ".0");
            int comparison = withAllParts(latest).CompareTo(withAllParts(current));
            return comparison > 0 || (comparison == 0 && isPrerelease);
        }

        // Version treats 3.7.0 as later than 3.7, because missing parts count as -1
        private static Version withAllParts(Version version)
        {
            return new Version(version.Major, version.Minor, Math.Max(0, version.Build), Math.Max(0, version.Revision));
        }

        private static void showFailure(IAppUi ui, int timeoutSeconds)
        {
            ui.ShowMessage(new[] { Strings.Get("failed_check_update"), Strings.Get("disable_check_in_settings") },
                MessageBoxButtons.OK, timeoutSeconds);
        }

        /// <returns>Null if the request failed.</returns>
        private static string webRequest(string url)
        {
            try
            {
                using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
                client.DefaultRequestHeaders.Add("User-Agent", "League_Auto_Accept/" + appVersion);
                return client.GetStringAsync(url).GetAwaiter().GetResult();
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is OperationCanceledException)
            {
                Log.Warn(ex, "Failed to check for an update.");
                return null;
            }
        }

    }

}
