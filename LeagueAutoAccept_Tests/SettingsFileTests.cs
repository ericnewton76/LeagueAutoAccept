using System;
using System.IO;
using System.Linq;
using System.Text;
using LeagueAutoAccept.Settings;
using LeagueAutoAccept;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    [Collection("Static state")]
    public sealed class SettingsFileTests : IDisposable
    {
        public SettingsFileTests()
        {
            Assert.Equal(TestSettingsFile.Path, SettingsJsonFile.FilePath);
            SettingsJsonFile.Delete();
        }

        public void Dispose() => SettingsJsonFile.Delete();

        private static string Base64(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text));

        [Fact]
        public void WhenThereIsNoFile_ThenNothingIsLoadedOrCreated()
        {
            Assert.Null(SettingsJsonFile.Load(out bool isImported));
            Assert.False(isImported);
            Assert.False(File.Exists(SettingsJsonFile.FilePath));
        }

        [Theory]
        [InlineData(null, "LeagueAutoAccept.settings.json")]
        [InlineData("", "LeagueAutoAccept.settings.json")]
        [InlineData("main", "LeagueAutoAccept.settings.json")]
        [InlineData("feature/role-picks", "LeagueAutoAccept.feature-role-picks.settings.json")]
        [InlineData("fix_1.2#a", "LeagueAutoAccept.fix_1.2-a.settings.json")]
        public void WhenABranchIsBuilt_ThenOnlyMainUsesTheDefaultFile(string branch, string name)
        {
            Assert.Equal(name, SettingsJsonFile.FileName(branch));
        }

        [Fact]
        public void WhenABranchHasNoFileYet_ThenItStartsWithACopyAndLeavesTheOtherFilesAlone()
        {
            SettingsJsonFile.Save(new AppSettings { AutoRestartQueue = { Value = true } });
            string original = File.ReadAllText(TestSettingsFile.Path);
            File.WriteAllText(SettingsJsonFile.TextPaths[0], "champName:Briar,champId:233");
            SettingsJsonFile.branch = "feature/a";
            try
            {
                Assert.True(SettingsJsonFile.Load(out _).AutoRestartQueue.Value);

                SettingsJsonFile.Save(new AppSettings { AutoPickOrderTrade = { Value = true } });
                AppSettings loaded = SettingsJsonFile.Load(out _);
                Assert.Equal((false, true), (loaded.AutoRestartQueue.Value, loaded.AutoPickOrderTrade.Value));

                SettingsJsonFile.Delete();
                Assert.False(File.Exists(SettingsJsonFile.FilePath));
            }
            finally
            {
                SettingsJsonFile.Delete();
                SettingsJsonFile.branch = null;
            }

            Assert.Equal(original, File.ReadAllText(TestSettingsFile.Path));
            Assert.True(File.Exists(SettingsJsonFile.TextPaths[0]));
        }

        [Fact]
        public void WhenSettingsAreSaved_ThenEveryFieldIsLoadedAgain()
        {
            // Gives every field a value that isn't its default, so that a field added later is covered too
            var data = new AppSettings();
            int number = 1;
            foreach (var field in typeof(AppSettings).GetFields().Where(field => field.IsLiteral == false))
            {
                number++;
                if (field.GetValue(data) is IntSetting setting)
                {
                    setting.Value = number;
                    Assert.NotEqual(setting.Default, setting.Value);
                    continue;
                }
                if (field.GetValue(data) is BoolSetting boolSetting)
                {
                    boolSetting.Value = true;
                    continue;
                }
                field.SetValue(data, field.FieldType switch
                {
                    var type when type == typeof(Role?) => Role.Support,
                    var type when type == typeof(string) => "text" + number,
                    var type when type == typeof(Choice) => new Choice { Name = "a:b,c|\"é'" + number, Id = number.ToString() },
                    _ => field.GetValue(data)
                });
            }
            data.ChatMessages.AddRange(new[] { "a|b", "olá, \"c\"" });
            foreach (Role role in RolePicks.Roles)
            {
                data.PicksFor(role)[2] = new ChampionPick
                {
                    Champion = new Choice { Name = "Vel'Koz", Id = "161" },
                    Runes = new Choice { Name = role + " runes", Id = "9" },
                    Spell1 = new Choice { Name = "Flash", Id = "4" },
                    Spell2 = role == Role.Jungle ? new Choice { Name = "Smite", Id = "11" } : new Choice { Name = "Ignite", Id = "14" }
                };
            }
            data.JungleBans[0].Set("Viego", "234");
            data.JungleBans[1].Set("Wukong", "62");
            data.CrowdFavourites[4] = new Choice { Name = "Kai'Sa", Id = "145" };

            SettingsJsonFile.Save(data);
            string saved = File.ReadAllText(SettingsJsonFile.FilePath);
            AppSettings loaded = SettingsJsonFile.Load(out _);
            SettingsJsonFile.Save(loaded);

            Assert.Equal(saved, File.ReadAllText(SettingsJsonFile.FilePath));
            Assert.Contains("Kai'Sa", saved);
            Assert.Equal("Support runes", loaded.SupportPicks[2].Runes.Name);
            Assert.Equal(new[] { "Viego", "Wukong" }, loaded.JungleBans.Select(ban => ban.Name));
            Assert.Equal(data.ChatMessages, loaded.ChatMessages);
            Assert.True(loaded.AutoRestartQueue.Value);
            Assert.Equal(data.MaxQueueTimeSeconds.Value, loaded.MaxQueueTimeSeconds.Value);
            Assert.False(File.Exists(SettingsJsonFile.BrokenPath));
        }

        [Fact]
        public void WhenOneValueIsWrong_ThenOnlyThatSettingIsLostAndTheFileIsCopied()
        {
            const string Json = """{ "instaLock": "maybe", "instaBan": true, "pickHoverDelay": 1.5, "topBans": [{ "name": "Teemo", "id": "17" }], "new": 1, }""";
            File.WriteAllText(SettingsJsonFile.FilePath, Json);

            AppSettings data = SettingsJsonFile.Load(out _);

            Assert.True(data.PickLockDelayStartSeconds.Is("never"));
            Assert.True(data.BanLockDelayStartSeconds.Is("instant"));
            Assert.Equal(10, data.PickHoverDelaySeconds.Value);
            Assert.Equal("Teemo", data.TopBans[0].Name);
            Assert.Equal(Json, File.ReadAllText(SettingsJsonFile.BrokenPath));
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(100, 1)]
        [InlineData(1500, 2)]
        [InlineData(7000, 7)]
        [InlineData(999999999, 999999)]
        public void WhenADelayWasSavedInMilliseconds_ThenItIsRoundedUpToSeconds(int milliseconds, int seconds)
        {
            AppSettings data = SettingsJsonFile.Parse($$"""{ "banHoverDelay": {{milliseconds}} }""", out bool isComplete);
            Assert.True(isComplete);
            Assert.Equal(seconds, data.BanHoverDelaySeconds.Value);
            Assert.Equal(seconds, SettingsTxtFile.Parse("banStartHoverDelay:" + milliseconds).BanHoverDelaySeconds.Value);

            // The new name wins
            data = SettingsJsonFile.Parse($$"""{ "banHoverDelay": {{milliseconds}}, "banHoverDelaySeconds": 4 }""", out _);
            Assert.Equal(4, data.BanHoverDelaySeconds.Value);
        }

        [Theory]
        [InlineData("""{ "pickLockDelayStartSeconds": 999999, "pickHoverDelaySeconds": 999999 }""")]
        [InlineData("""{ "pickLockDelayStart": 999999999, "pickHoverDelay": 999999999 }""")]
        [InlineData("""{ "pickLockDelayStartSeconds": -1, "pickHoverDelaySeconds": -1 }""")]
        public void WhenADelayWasSavedAsNever_ThenItIsStillNever(string json)
        {
            AppSettings data = SettingsJsonFile.Parse(json, out _);
            Assert.True(data.PickLockDelayStartSeconds.Is("never"));
            Assert.True(data.PickHoverDelaySeconds.Is("never"));
            Assert.True(SettingsTxtFile.Parse("banStartlockDelay:999999999").BanLockDelayStartSeconds.Is("never"));
        }

        [Theory]
        [InlineData("true", "instant")]
        [InlineData("false", null)]
        [InlineData("null", null)]
        public void WhenAnInstantSwitchWasSaved_ThenItsDelayIsInstantOnlyIfItWasOn(string value, string expected)
        {
            AppSettings data = SettingsJsonFile.Parse($$"""
                {
                    "instaLock": {{value}}, "instaBan": {{value}}, "instantHover": {{value}},
                    "pickLockDelayStartSeconds": 3, "banLockDelayStartSeconds": 3, "pickHoverDelaySeconds": 3
                }
                """, out bool isComplete);

            Assert.True(isComplete);
            Assert.All(new[] { data.PickLockDelayStartSeconds, data.BanLockDelayStartSeconds, data.PickHoverDelaySeconds }, delay =>
            {
                Assert.Equal(expected, delay.Special?.NameKey);
                Assert.Equal(expected == null ? 3 : 0, delay.Value);
            });
        }

        [Fact]
        public void WhenAnInstantSwitchIsImported_ThenTheDelayAfterItDoesNotReplaceIt()
        {
            AppSettings data = SettingsTxtFile.Parse("instaLock:True,pickStartlockDelay:3000,instaBan:False,banStartlockDelay:3000");
            Assert.True(data.PickLockDelayStartSeconds.Is("instant"));
            Assert.Equal(3, data.BanLockDelayStartSeconds.Value);
        }

        [Fact]
        public void WhenASavedDelayIsOutOfRange_ThenTheNearestAllowedOneIsUsed()
        {
            AppSettings data = SettingsJsonFile.Parse("""{ "acceptDelaySeconds": 60, "banHoverDelaySeconds": -5 }""", out _);
            Assert.Equal((10, 0), (data.AcceptDelaySeconds.Value, data.BanHoverDelaySeconds.Value));
        }

        [Theory]
        [InlineData("")]
        [InlineData("[]")]
        [InlineData("{ \"instaLock\": tr")]
        public void WhenTheFileIsNotAJsonObject_ThenTheDefaultsAreUsedAndTheFileIsCopied(string json)
        {
            File.WriteAllText(SettingsJsonFile.FilePath, json);

            Assert.Equal("Unselected", SettingsJsonFile.Load(out _).TopPicks[0].Champion.Name);
            Assert.Equal(json, File.ReadAllText(SettingsJsonFile.BrokenPath));
        }

        [Fact]
        public void WhenTheFileHasNulls_ThenTheAppStillGetsUsableValues()
        {
            AppSettings data = SettingsJsonFile.Parse(
                """{ "topBans": [null, { "name": null }, { "name": "Teemo", "id": "17" }], "topPicks": [null, { "runes": null, "spell1": { "name": null } }], "junglePicks": [{ "champion": { "name": "Briar", "id": "233" }, "spell1": { "name": "Flash", "id": "4" } }], "chatMessages": [null, "a"], "crowdFavourites": [null, { "name": "Teemo", "id": "17" }] }""",
                out _);

            Assert.Equal("Unselected", data.TopBans[0].Name);
            Assert.All(RolePicks.Roles, role => Assert.Equal((3, 2), (data.PicksFor(role).Count, data.BansFor(role).Count)));
            Assert.All(data.TopBans, ban => Assert.Equal("Unselected", ban.Name));
            Assert.Equal("Unselected", data.TopPicks[1].Runes.Name);
            Assert.Equal("Unselected", data.TopPicks[1].Spell1.Name);
            Assert.Equal("Briar", data.JunglePicks[0].Champion.Name);
            Assert.Equal("Smite", data.JunglePicks[0].Spell2.Name);
            Assert.Equal("Smite", data.JunglePicks[2].Spell1.Name);
            Assert.Equal(new[] { "a" }, data.ChatMessages);
            Assert.Equal(new[] { "0", "17", "0", "0", "0" }, data.CrowdFavourites.Select(choice => choice.Id));
        }

        [Fact]
        public void WhenSmiteIsSavedForAnotherRole_ThenOnlyJunglersKeepIt()
        {
            const string Picks = """[{ "spell1": { "name": "Smite", "id": "11" }, "spell2": { "name": "Flash", "id": "4" } }]""";
            AppSettings data = SettingsJsonFile.Parse($$"""{ "topPicks": {{Picks}}, "junglePicks": {{Picks}} }""", out _);

            foreach (Role role in new[] { Role.Top, Role.Jungle })
            {
                ChampionPick pick = data.PicksFor(role)[0];
                Assert.Equal((role == Role.Jungle ? "Smite" : "Unselected", "Flash"), (pick.Spell1.Name, pick.Spell2.Name));
            }
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        public void WhenOnlyATextFileExists_ThenItIsImportedOnceWithoutPicksAndBansAndKept(int index)
        {
            string text = "champName:Briar,champId:233,banName:Viego,banId:234,autoAcceptOn:True,queueMaxTime:5000";
            File.WriteAllText(SettingsJsonFile.TextPaths[index], text);

            AppSettings data = SettingsJsonFile.Load(out bool isImported);
            Assert.True(isImported);
            Assert.Equal(5, data.MaxQueueTimeSeconds.Value);
            Assert.Equal(("Unselected", "Unselected"), (data.TopPicks[0].Champion.Name, data.TopBans[0].Name));
            Assert.True(File.Exists(SettingsJsonFile.FilePath));
            Assert.Equal(text, File.ReadAllText(SettingsJsonFile.TextPaths[index]));

            SettingsJsonFile.Save(new AppSettings { TopBans = { [0] = new Choice { Name = "Teemo", Id = "17" } } });
            Assert.Equal("Teemo", SettingsJsonFile.Load(out isImported).TopBans[0].Name);
            Assert.False(isImported);
        }

        [Fact]
        public void WhenSettingsAreDeleted_ThenTheTextFileIsNotImportedAgain()
        {
            File.WriteAllText(SettingsJsonFile.TextPaths[0], "champName:Briar,champId:233");
            SettingsJsonFile.Load(out _);

            SettingsJsonFile.Delete();

            Assert.Null(SettingsJsonFile.Load(out _));
        }

        [Fact]
        public void WhenTheOldFormatIsParsed_ThenEverythingExceptPicksAndBansIsRead()
        {
            string[] choices =
            {
                "champ", "champRune", "champBackup", "champBackupRune", "secondaryChamp", "secondaryChampRune",
                "secondaryBackupChamp", "secondaryBackupChampRune", "ban", "backupBan", "spell1", "spell2"
            };
            string[] switches =
            {
                "arenaBravery", "banCrowdFavourite", "autoAcceptOn", "preloadData", "instaLock", "instaBan", "disableUpdateCheck",
                "autoPickOrderTrade", "instantHover", "autoRestartQueue", "cancelQueueAfterDodge"
            };
            string[] delays =
            {
                "pickStartHoverDelay", "pickStartlockDelay", "pickEndlockDelay", "banStartHoverDelay", "banStartlockDelay",
                "banEndlockDelay", "queueMaxTime", "chatMessagesDelay"
            };
            string text = string.Join(',', choices.Select((name, i) => $"{name}Name:n{i},{name}Id:{i + 1}")
                .Concat(Enumerable.Range(1, 5).Select(i => $"arenaCrowdFavourite{i}Name:c{i},arenaCrowdFavourite{i}ChampId:{i}"))
                .Concat(switches.Select(name => name + ":True"))
                .Concat(delays.Select((name, i) => $"{name}:{(i + 1) * 1000}"))
                .Append("chatMessages:" + Base64("hi|olá"))
                .Append("language:pt_BR"));

            AppSettings data = SettingsTxtFile.Parse(text);

            Assert.All(RolePicks.Roles, role =>
            {
                Assert.Equivalent(RolePicks.CreateDefault(role), data.PicksFor(role), strict: true);
                Assert.Equivalent(RolePicks.CreateBans(), data.BansFor(role), strict: true);
            });
            Assert.Equal(new[] { "c1 1", "c2 2", "c3 3", "c4 4", "c5 5" }, data.CrowdFavourites.Select(choice => $"{choice.Name} {choice.Id}"));
            // The old format is from before there were roles
            Assert.All(typeof(AppSettings).GetFields().Where(field => field.FieldType == typeof(BoolSetting) && field.Name != nameof(AppSettings.ShowEveryRole)),
                field => Assert.True(((BoolSetting)field.GetValue(data)).Value));
            // The instant switches are on, whatever their delays are
            Assert.Equal(new[] { 0, 0, 3, 4, 0, 6, 7, 8 }, new[]
            {
                data.PickHoverDelaySeconds.Value, data.PickLockDelayStartSeconds.Value, data.PickLockDelayEndSeconds.Value, data.BanHoverDelaySeconds.Value, data.BanLockDelayStartSeconds.Value,
                data.BanLockDelayEndSeconds.Value, data.MaxQueueTimeSeconds.Value, data.ChatMessagesDelaySeconds.Value
            });
            Assert.Equal(new[] { "hi", "olá" }, data.ChatMessages);
            Assert.Equal("pt_BR", data.Language);
        }

        [Fact]
        public void WhenAnOldRunePageHasColonsOrCommas_ThenTheSettingsAroundItAreStillRead()
        {
            AppSettings data = SettingsTxtFile.Parse("language:pt_BR,champRuneName:Moba: lethal, fast,champRuneId:5,autoRestartQueue:True");

            Assert.Equal("pt_BR", data.Language);
            Assert.True(data.AutoRestartQueue.Value);
        }

        [Fact]
        public void WhenAnOldValueIsWrong_ThenTheOthersAreStillRead()
        {
            AppSettings data = SettingsTxtFile.Parse("instaLock:maybe,chatMessages:%,queueMaxTime:99999999999,instaBan:True");

            Assert.True(data.PickLockDelayStartSeconds.Is("never"));
            Assert.Empty(data.ChatMessages);
            Assert.Equal(300, data.MaxQueueTimeSeconds.Value);
            Assert.True(data.BanLockDelayStartSeconds.Is("instant"));
            Assert.Null(data.Language);
        }
    }
}
