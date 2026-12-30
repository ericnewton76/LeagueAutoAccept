using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using RestSharp;
using System.Text.Json.Nodes;

namespace LeagueAutoAccept
{
    internal class Updater
    {
        public static string appVersion;

        public static void initialize()
        {
            Version appVersionTmp = Assembly.GetExecutingAssembly().GetName().Version;
            appVersion = appVersionTmp.Major + "." + appVersionTmp.Minor;
            
            if (!Debugger.IsAttached)
            {
                if (!Settings.Current.DisableUpdateCheck)
                {
                    versionCheck();
                }
            }
        }

        private static void versionCheck()
        {
            RestResponse releaseResp;
            using (AppStatus.Current.Show(Strings.Get("checking_for_update")))
            {
                releaseResp = webRequest("https://api.github.com/repos/sweetriverfish/LeagueAutoAccept/releases/latest");
            }
            if (releaseResp == null || releaseResp.IsSuccessStatusCode == false)
            {
                // Network error
                showFor(1500,
                    Strings.Get("failed_check_update"),
                    Strings.Get("disable_check_in_settings"),
                    Strings.Get("app_launch_shortly"));
            }
            else
            {
                try
                {
                    var latestRelease = JsonNode.Parse(releaseResp.Content);

                    var latestTag = (string)latestRelease["tag_name"];

                    if (isNewer(latestTag, Assembly.GetExecutingAssembly().GetName().Version) == false)
                    {
                        // Running the latest version, or one that isn't released yet
                        showFor(178, Strings.Get("no_update_found"));
                        return;
                    }
                    else
                    {
                        // Running an older version than the latest release, suggest an update
                        showFor(5000,
                            Strings.Get("update_found"),
                            string.Format(Strings.Get("current_latest_version_format"), appVersion, latestTag),
                            "",
                            Strings.Get("latest_version_found_at"),
                            "github.com/sweetriverfish/LeagueAutoAccept/releases/latest",
                            "",
                            Strings.Get("disable_check_in_settings"),
                            Strings.Get("app_launch_5_seconds"));
                    }
                }
                catch
                {
                    // Default case, in case github changes the json format or something idk
                    showFor(5000,
                        Strings.Get("failed_check_update"),
                        Strings.Get("disable_check_in_settings"),
                        Strings.Get("app_launch_5_seconds"));
                }
            }
        }

        /// <summary>Whether a release tag such as "v3.7" is a later version than the current one.</summary>
        /// <exception cref="FormatException">The tag isn't a version.</exception>
        internal static bool isNewer(string tag, Version current)
        {
            string number = tag.TrimStart('v', 'V');
            // Version needs at least two parts
            Version latest = Version.Parse(number.Contains('.') ? number : number + ".0");
            return withAllParts(latest) > withAllParts(current);
        }

        // Version treats 3.7.0 as later than 3.7, because missing parts count as -1
        private static Version withAllParts(Version version)
        {
            return new Version(version.Major, version.Minor, Math.Max(0, version.Build), Math.Max(0, version.Revision));
        }

        private static void showFor(int milliseconds, params string[] lines)
        {
            using (AppStatus.Current.Show(lines))
            {
                Thread.Sleep(milliseconds);
            }
        }

        public static RestResponse webRequest(string url)
        {
            RestResponse resp = null;
            
            try
            {
                using (var client = new RestClient(configureDefaultHeaders: headers => {
                    headers.Add("User-Agent", "League_Auto_Accept/" + appVersion);
                }))
                {

                    var request = new RestRequest(url)
                    {
                        Timeout = TimeSpan.FromMilliseconds(5000)
                    };

                    // Get the response
                    resp = client.ExecuteGet(request);
                    resp.ThrowIfError();
                    return resp;
                }
            }
            catch
            {
                return resp;
            }
        } 

    }

}
