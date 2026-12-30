using System;
using System.Collections.Generic;
using System.Linq;
using LeagueAutoAccept;
using LeagueAutoAccept.Screens;
using LeagueAutoAccept.Settings;
using LeagueAutoAccept.Terminal;
using Spectre.Console;
using Spectre.Console.Rendering;
using Spectre.Console.Testing;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    [Collection("Static state")]
    public sealed class ColorTests : IDisposable
    {
        private static readonly Size WindowSize = new(120, 30);

        private readonly bool banCrowdFavourite = SettingsStore.Current.BanCrowdFavourite.Value;
        private readonly Choice crowdFavourite = SettingsStore.Current.CrowdFavourites[0];

        public ColorTests()
        {
            Strings.LoadLanguages();
            Strings.CurrentLanguage = "en";
        }

        public void Dispose()
        {
            SettingsStore.Current.BanCrowdFavourite.Value = banCrowdFavourite;
            SettingsStore.Current.CrowdFavourites[0] = crowdFavourite;
        }

        private static List<Segment> SegmentsOf(IRenderable content)
        {
            return content.Render(RenderOptions.Create(new TestConsole()), WindowSize.Width).ToList();
        }

        private static List<Segment> RowWith(string label, IScreen screen)
        {
            return Segment.SplitLines(SegmentsOf(screen.Render(WindowSize)))
                .Single(line => string.Concat(line.Select(segment => segment.Text)).Contains(label))
                .Where(segment => string.IsNullOrWhiteSpace(segment.Text) == false)
                .ToList();
        }

        [Fact]
        public void WhenARowIsSelected_ThenItsPointerAndLabelStandOut()
        {
            List<Segment> row = RowWith("Enable Bravery", new ArenaScreen(SettingsStore.Current));

            Assert.Equal("->", row[0].Text);
            Assert.Equal(Theme.Pointer, row[0].Style);
            Assert.Equal(Theme.Selected, row.Single(segment => segment.Text.Contains("Enable Bravery")).Style);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void WhenASettingIsOnOrOff_ThenItsValueHasTheMatchingColor(bool isOn)
        {
            SettingsStore.Current.BanCrowdFavourite.Value = isOn;

            Assert.Equal(isOn ? Theme.On : Theme.Muted, RowWith("Ban crowd favourite", new ArenaScreen(SettingsStore.Current)).Last().Style);
        }

        [Fact]
        public void WhenAChampionIsChosen_ThenItsNameIsNotMutedAnymore()
        {
            SettingsStore.Current.CrowdFavourites[0] = new Choice();
            Assert.Equal(Theme.Muted, RowWith("Crowd favourite 1st", new ArenaScreen(SettingsStore.Current)).Last().Style);

            SettingsStore.Current.CrowdFavourites[0] = new Choice { Name = "Teemo", Id = "17" };
            Segment value = RowWith("Crowd favourite 1st", new ArenaScreen(SettingsStore.Current)).Last();
            Assert.Equal("Teemo", value.Text);
            Assert.Equal(Theme.Value, value.Style);
        }

        [Fact]
        public void WhenNeighboringTextHasTheSameStyle_ThenItIsOneSegment()
        {
            var grid = new TextGrid(new Size(6, 1));
            grid.Write(0, 0, "ab", Theme.On);
            grid.Write(2, 0, "cd", Theme.On);

            Assert.Equal(new[] { "abcd", "  ", "\n" }, SegmentsOf(grid).Select(segment => segment.Text));
        }
    }
}
