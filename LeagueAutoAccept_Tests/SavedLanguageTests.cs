using System;
using LeagueAutoAccept;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    [Collection("Static state")]
    public sealed class SavedLanguageTests : IDisposable
    {
        private readonly SettingsData originalSettings = Settings.Current;
        private readonly bool originalSaveSettings = Settings.saveSettings;

        public SavedLanguageTests()
        {
            Strings.AvailableLanguages.Clear();
            Strings.AvailableLanguages.AddRange(new[] { ("en", "English"), ("xx", "Test language") });
            Strings.CurrentLanguage = "en";
        }

        public void Dispose()
        {
            SettingsFile.Delete();
            Settings.Current = originalSettings;
            Settings.saveSettings = originalSaveSettings;
            Strings.LoadLanguages();
            Strings.CurrentLanguage = "en";
        }

        [Theory]
        [InlineData("xx", "xx", "xx")]
        [InlineData("removed", null, "en")]
        [InlineData(null, null, "en")]
        public void WhenTheSavedLanguageHasNoFile_ThenItIsIgnored(string saved, string expectedSetting, string expectedLanguage)
        {
            SettingsFile.Save(new SettingsData { Language = saved, AutoRestartQueue = { Value = true } });

            Settings.loadSettings();

            Assert.Equal(expectedSetting, Settings.Current.Language);
            Assert.Equal(expectedLanguage, Strings.CurrentLanguage);
            Assert.True(Settings.Current.AutoRestartQueue.Value);
        }
    }
}
