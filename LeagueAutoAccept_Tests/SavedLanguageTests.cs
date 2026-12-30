using System;
using LeagueAutoAccept.Settings;
using LeagueAutoAccept;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    [Collection("Static state")]
    public sealed class SavedLanguageTests : IDisposable
    {
        private readonly AppSettings originalSettings = SettingsStore.Current;
        private readonly bool originalSaveSettings = SettingsStore.saveSettings;

        public SavedLanguageTests()
        {
            Strings.AvailableLanguages.Clear();
            Strings.AvailableLanguages.AddRange(new[] { ("en", "English"), ("xx", "Test language") });
            Strings.CurrentLanguage = "en";
        }

        public void Dispose()
        {
            SettingsJsonFile.Delete();
            SettingsStore.Current = originalSettings;
            SettingsStore.saveSettings = originalSaveSettings;
            Strings.LoadLanguages();
            Strings.CurrentLanguage = "en";
        }

        [Theory]
        [InlineData("xx", "xx", "xx")]
        [InlineData("removed", null, "en")]
        [InlineData(null, null, "en")]
        public void WhenTheSavedLanguageHasNoFile_ThenItIsIgnored(string saved, string expectedSetting, string expectedLanguage)
        {
            SettingsJsonFile.Save(new AppSettings { Language = saved, AutoRestartQueue = { Value = true } });

            SettingsStore.loadSettings();

            Assert.Equal(expectedSetting, SettingsStore.Current.Language);
            Assert.Equal(expectedLanguage, Strings.CurrentLanguage);
            Assert.True(SettingsStore.Current.AutoRestartQueue.Value);
        }
    }
}
