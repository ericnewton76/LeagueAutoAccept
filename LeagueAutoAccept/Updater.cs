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

namespace League_Auto_Accept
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
                if (!Settings.disableUpdateCheck)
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

                    if ('v' + appVersion == latestTag)
                    {
                        // Running latest version, no update found/needed
                        showFor(178, Strings.Get("no_update_found"));
                        return;
                    }
                    else
                    {
                        // Running an different version than the latest release, suggest an update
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
