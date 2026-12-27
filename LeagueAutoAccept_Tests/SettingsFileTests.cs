using System;
using System.IO;
using System.Linq;
using System.Text;
using LeagueAutoAccept;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    [Collection("Static state")]
    public sealed class SettingsFileTests : IDisposable
    {
        public SettingsFileTests()
        {
            Assert.Equal(TestSettingsFile.Path, SettingsFile.FilePath);
            SettingsFile.Delete();
        }

        public void Dispose() => SettingsFile.Delete();

        private static string Base64(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text));

        [Fact]
        public void WhenThereIsNoFile_ThenNothingIsLoadedOrCreated()
        {
            Assert.Null(SettingsFile.Load());
            Assert.False(File.Exists(SettingsFile.FilePath));
        }

        [Theory]
        [InlineData(null, "LeagueAutoAccept.settings.json")]
        [InlineData("", "LeagueAutoAccept.settings.json")]
        [InlineData("main", "LeagueAutoAccept.settings.json")]
        [InlineData("feature/role-picks", "LeagueAutoAccept.feature-role-picks.settings.json")]
        [InlineData("fix_1.2#a", "LeagueAutoAccept.fix_1.2-a.settings.json")]
        public void WhenABranchIsBuilt_ThenOnlyMainUsesTheDefaultFile(string branch, string name)
        {
            Assert.Equal(name, SettingsFile.FileName(branch));
        }

        [Fact]
        public void WhenABranchHasNoFileYet_ThenItStartsWithACopyAndLeavesTheOtherFilesAlone()
        {
            SettingsFile.Save(new SettingsData { InstaLock = true });
            string original = File.ReadAllText(TestSettingsFile.Path);
            File.WriteAllText(SettingsFile.TextPaths[0], "champName:Briar,champId:233");
            SettingsFile.branch = "feature/a";
            try
            {
                Assert.True(SettingsFile.Load().InstaLock);

                SettingsFile.Save(new SettingsData { InstaBan = true });
                SettingsData loaded = SettingsFile.Load();
                Assert.Equal((false, true), (loaded.InstaLock, loaded.InstaBan));

                SettingsFile.Delete();
                Assert.False(File.Exists(SettingsFile.FilePath));
            }
            finally
            {
                SettingsFile.Delete();
                SettingsFile.branch = null;
            }

            Assert.Equal(original, File.ReadAllText(TestSettingsFile.Path));
            Assert.True(File.Exists(SettingsFile.TextPaths[0]));
        }

        [Fact]
        public void WhenSettingsAreSaved_ThenEveryFieldIsLoadedAgain()
        {
            // Gives every field a value that isn't its default, so that a field added later is covered too
            var data = new SettingsData();
            int number = 1;
            foreach (var field in typeof(SettingsData).GetFields().Where(field => field.IsLiteral == false))
            {
                number++;
                field.SetValue(data, field.FieldType switch
                {
                    var type when type == typeof(bool) => true,
                    var type when type == typeof(int) => number,
                    var type when type == typeof(Role?) => Role.Support,
                    var type when type == typeof(string) => "text" + number,
                    var type when type == typeof(Choice) => new Choice { Name = "a:b,c|\"é'" + number, Id = number.ToString() },
                    _ => field.GetValue(data)
                });
            }
            data.ChatMessages.AddRange(new[] { "a|b", "olá, \"c\"" });
            foreach (Role role in Enum.GetValues<Role>())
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

            SettingsFile.Save(data);
            string saved = File.ReadAllText(SettingsFile.FilePath);
            SettingsData loaded = SettingsFile.Load();
            SettingsFile.Save(loaded);

            Assert.Equal(saved, File.ReadAllText(SettingsFile.FilePath));
            Assert.Contains("Kai'Sa", saved);
            Assert.Equal("Support runes", loaded.SupportPicks[2].Runes.Name);
            Assert.Equal(new[] { "Viego", "Wukong" }, loaded.JungleBans.Select(ban => ban.Name));
            Assert.False(File.Exists(SettingsFile.BeforeRolesPath));
            Assert.Equal(data.ChatMessages, loaded.ChatMessages);
            Assert.True(loaded.InstaLock);
            Assert.Equal(data.MaxQueueTime, loaded.MaxQueueTime);
            Assert.False(File.Exists(SettingsFile.BrokenPath));
        }

        [Fact]
        public void WhenOneValueIsWrong_ThenOnlyThatSettingIsLostAndTheFileIsCopied()
        {
            const string Json = """{ "instaLock": "maybe", "instaBan": true, "pickHoverDelay": 1.5, "ban": { "name": "Teemo", "id": "17" }, "new": 1, }""";
            File.WriteAllText(SettingsFile.FilePath, Json);

            SettingsData data = SettingsFile.Load();

            Assert.False(data.InstaLock);
            Assert.True(data.InstaBan);
            Assert.Equal(10000, data.PickHoverDelay);
            Assert.Equal("Teemo", data.AnyRoleBans[0].Name);
            Assert.Equal(Json, File.ReadAllText(SettingsFile.BrokenPath));
        }

        [Theory]
        [InlineData("")]
        [InlineData("[]")]
        [InlineData("{ \"instaLock\": tr")]
        public void WhenTheFileIsNotAJsonObject_ThenTheDefaultsAreUsedAndTheFileIsCopied(string json)
        {
            File.WriteAllText(SettingsFile.FilePath, json);

            Assert.Equal("Unselected", SettingsFile.Load().TopPicks[0].Champion.Name);
            Assert.Equal(json, File.ReadAllText(SettingsFile.BrokenPath));
        }

        [Fact]
        public void WhenTheFileHasNulls_ThenTheAppStillGetsUsableValues()
        {
            SettingsData data = SettingsFile.Parse(
                """{ "ban": null, "topBans": [null, { "name": null }, { "name": "Teemo", "id": "17" }], "topPicks": [null, { "runes": null, "spell1": { "name": null } }], "junglePicks": [{ "champion": { "name": "Briar", "id": "233" }, "spell1": { "name": "Flash", "id": "4" } }], "chatMessages": [null, "a"], "crowdFavourites": [null, { "name": "Teemo", "id": "17" }] }""",
                out _, out bool hasOldPicks);

            Assert.Equal("Unselected", data.AnyRoleBans[0].Name);
            Assert.False(hasOldPicks);
            Assert.All(Enum.GetValues<Role>(), role => Assert.Equal((3, 2), (data.PicksFor(role).Count, data.BansFor(role).Count)));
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
            SettingsData data = SettingsFile.Parse($$"""{ "anyRolePicks": {{Picks}}, "topPicks": {{Picks}}, "junglePicks": {{Picks}} }""", out _, out _);

            foreach (Role role in new[] { Role.Any, Role.Top, Role.Jungle })
            {
                ChampionPick pick = data.PicksFor(role)[0];
                Assert.Equal((role == Role.Jungle ? "Smite" : "Unselected", "Flash"), (pick.Spell1.Name, pick.Spell2.Name));
            }
        }

        [Fact]
        public void WhenTheFileIsFromBeforeThereWereRoles_ThenThePrimaryPicksAreForAnyRoleAndTheFileIsCopied()
        {
            const string Json = """
                {
                  "primaryChampion": { "name": "Briar", "id": "233" }, "primaryRunes": { "name": "Lethal", "id": "5" },
                  "primaryBackupChampion": { "name": "Viego", "id": "234" }, "secondaryChampion": { "name": "Ahri", "id": "103" },
                  "spell1": { "name": "Flash", "id": "4" }, "ban": { "name": "Teemo", "id": "17" }
                }
                """;
            File.WriteAllText(SettingsFile.FilePath, Json);

            SettingsData data = SettingsFile.Load();

            Assert.Equal(new[] { "Briar", "Viego", "Unselected" }, data.AnyRolePicks.Select(pick => pick.Champion.Name));
            Assert.Equal("Lethal", data.AnyRolePicks[0].Runes.Name);
            Assert.All(data.AnyRolePicks, pick => Assert.Equal("Flash", pick.Spell1.Name));
            Assert.Equal("Teemo", data.AnyRoleBans[0].Name);
            Assert.Equal(Json, File.ReadAllText(SettingsFile.BeforeRolesPath));

            SettingsFile.Save(data);
            Assert.Equal("Briar", SettingsFile.Load().AnyRolePicks[0].Champion.Name);
            Assert.False(File.Exists(SettingsFile.BrokenPath));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        public void WhenOnlyATextFileExists_ThenItIsImportedOnceAndKept(int index)
        {
            string text = "champName:Briar,champId:233,banName:Viego,banId:234,autoAcceptOn:True";
            File.WriteAllText(SettingsFile.TextPaths[index], text);

            Assert.Equal("Briar", SettingsFile.Load().AnyRolePicks[0].Champion.Name);
            Assert.True(File.Exists(SettingsFile.FilePath));
            Assert.Equal(text, File.ReadAllText(SettingsFile.TextPaths[index]));

            SettingsFile.Save(new SettingsData { AnyRoleBans = { [0] = new Choice { Name = "Teemo", Id = "17" } } });
            Assert.Equal("Teemo", SettingsFile.Load().AnyRoleBans[0].Name);
        }

        [Fact]
        public void WhenSettingsAreDeleted_ThenTheTextFileIsNotImportedAgain()
        {
            File.WriteAllText(SettingsFile.TextPaths[0], "champName:Briar,champId:233");
            SettingsFile.Load();

            SettingsFile.Delete();

            Assert.Null(SettingsFile.Load());
        }

        [Fact]
        public void WhenTheOldFormatIsParsed_ThenEverySettingIsRead()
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
                .Concat(delays.Select((name, i) => $"{name}:{i + 1}"))
                .Append("chatMessages:" + Base64("hi|olá"))
                .Append("language:pt-BR"));

            SettingsData data = TextSettings.Parse(text);

            Choice[] read =
            {
                data.AnyRolePicks[0].Champion, data.AnyRolePicks[0].Runes, data.AnyRolePicks[1].Champion, data.AnyRolePicks[1].Runes,
                data.AnyRoleBans[0], data.AnyRoleBans[1], data.AnyRolePicks[0].Spell1, data.AnyRolePicks[1].Spell2
            };
            Assert.Equal(new[] { 0, 1, 2, 3, 8, 9, 10, 11 }.Select(i => $"n{i} {i + 1}"), read.Select(choice => $"{choice.Name} {choice.Id}"));
            Assert.Equal(new[] { "c1 1", "c2 2", "c3 3", "c4 4", "c5 5" }, data.CrowdFavourites.Select(choice => $"{choice.Name} {choice.Id}"));
            // The old format is from before there were roles
            Assert.All(typeof(SettingsData).GetFields().Where(field => field.FieldType == typeof(bool) && field.Name != nameof(SettingsData.ShowEveryRole)),
                field => Assert.True((bool)field.GetValue(data)));
            Assert.Equal(Enumerable.Range(1, 8), new[]
            {
                data.PickHoverDelay, data.PickLockDelayStart, data.PickLockDelayEnd, data.BanHoverDelay, data.BanLockDelayStart,
                data.BanLockDelayEnd, data.MaxQueueTime, data.ChatMessagesDelay
            });
            Assert.Equal(new[] { "hi", "olá" }, data.ChatMessages);
            Assert.Equal("pt-BR", data.Language);
        }

        [Fact]
        public void WhenAnOldNameHasColonsOrCommas_ThenItIsNotCutOff()
        {
            SettingsData data = TextSettings.Parse("champName:Briar,champRuneName:Moba: lethal, fast,champRuneId:5");

            Assert.Equal("Moba: lethal, fast", data.AnyRolePicks[0].Runes.Name);
            Assert.Equal("5", data.AnyRolePicks[0].Runes.Id);
        }

        [Fact]
        public void WhenAnOldValueIsWrong_ThenTheOthersAreStillRead()
        {
            SettingsData data = TextSettings.Parse("instaLock:maybe,chatMessages:%,queueMaxTime:99999999999,instaBan:True");

            Assert.False(data.InstaLock);
            Assert.Empty(data.ChatMessages);
            Assert.Equal(300000, data.MaxQueueTime);
            Assert.True(data.InstaBan);
            Assert.Null(data.Language);
        }
    }
}
