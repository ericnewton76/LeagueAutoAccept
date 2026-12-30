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
                    var type when type == typeof(string) => "text" + number,
                    var type when type == typeof(Choice) => new Choice { Name = "a:b,c|\"é'" + number, Id = number.ToString() },
                    _ => field.GetValue(data)
                });
            }
            data.ChatMessages.AddRange(new[] { "a|b", "olá, \"c\"" });
            data.CrowdFavourites[4] = new Choice { Name = "Kai'Sa", Id = "145" };

            SettingsFile.Save(data);
            string saved = File.ReadAllText(SettingsFile.FilePath);
            SettingsData loaded = SettingsFile.Load();
            SettingsFile.Save(loaded);

            Assert.Equal(saved, File.ReadAllText(SettingsFile.FilePath));
            Assert.Contains("Kai'Sa", saved);
            Assert.Equal(data.PrimaryRunes.Name, loaded.PrimaryRunes.Name);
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
            Assert.Equal("Teemo", data.Ban.Name);
            Assert.Equal(Json, File.ReadAllText(SettingsFile.BrokenPath));
        }

        [Theory]
        [InlineData("")]
        [InlineData("[]")]
        [InlineData("{ \"instaLock\": tr")]
        public void WhenTheFileIsNotAJsonObject_ThenTheDefaultsAreUsedAndTheFileIsCopied(string json)
        {
            File.WriteAllText(SettingsFile.FilePath, json);

            Assert.Equal("Unselected", SettingsFile.Load().PrimaryChampion.Name);
            Assert.Equal(json, File.ReadAllText(SettingsFile.BrokenPath));
        }

        [Fact]
        public void WhenTheFileHasNulls_ThenTheAppStillGetsUsableValues()
        {
            SettingsData data = SettingsFile.Parse(
                """{ "ban": null, "spell1": { "name": null }, "chatMessages": [null, "a"], "crowdFavourites": [null, { "name": "Teemo", "id": "17" }] }""",
                out _);

            Assert.Equal("Unselected", data.Ban.Name);
            Assert.Equal("Unselected", data.Spell1.Name);
            Assert.Equal(new[] { "a" }, data.ChatMessages);
            Assert.Equal(new[] { "0", "17", "0", "0", "0" }, data.CrowdFavourites.Select(choice => choice.Id));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        public void WhenOnlyATextFileExists_ThenItIsImportedOnceAndKept(int index)
        {
            string text = "champName:Briar,champId:233,banName:Viego,banId:234,autoAcceptOn:True";
            File.WriteAllText(SettingsFile.TextPaths[index], text);

            Assert.Equal("Briar", SettingsFile.Load().PrimaryChampion.Name);
            Assert.True(File.Exists(SettingsFile.FilePath));
            Assert.Equal(text, File.ReadAllText(SettingsFile.TextPaths[index]));

            SettingsFile.Save(new SettingsData { Ban = new Choice { Name = "Teemo", Id = "17" } });
            Assert.Equal("Teemo", SettingsFile.Load().Ban.Name);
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
                data.PrimaryChampion, data.PrimaryRunes, data.PrimaryBackupChampion, data.PrimaryBackupRunes, data.SecondaryChampion,
                data.SecondaryRunes, data.SecondaryBackupChampion, data.SecondaryBackupRunes, data.Ban, data.BackupBan, data.Spell1, data.Spell2
            };
            Assert.Equal(Enumerable.Range(0, 12).Select(i => $"n{i} {i + 1}"), read.Select(choice => $"{choice.Name} {choice.Id}"));
            Assert.Equal(new[] { "c1 1", "c2 2", "c3 3", "c4 4", "c5 5" }, data.CrowdFavourites.Select(choice => $"{choice.Name} {choice.Id}"));
            Assert.All(typeof(SettingsData).GetFields().Where(field => field.FieldType == typeof(bool)), field => Assert.True((bool)field.GetValue(data)));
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

            Assert.Equal("Moba: lethal, fast", data.PrimaryRunes.Name);
            Assert.Equal("5", data.PrimaryRunes.Id);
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
