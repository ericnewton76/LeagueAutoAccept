using System;
using LeagueAutoAccept;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    public class UpdaterTests
    {
        [Theory]
        [InlineData("v3.6", "3.7.0.0", false)] // running a version that isn't released yet
        [InlineData("v3.7", "3.7.0.0", false)]
        [InlineData("v3.7.0", "3.7", false)]
        [InlineData("v3.8", "3.7.0.0", true)]
        [InlineData("v3.10", "3.9.0.0", true)] // compared as numbers, not as text
        [InlineData("v3.7.1", "3.7.0.0", true)]
        [InlineData("v3.7.1", "3.7.1.0", false)]
        [InlineData("v4", "3.7.0.0", true)]
        [InlineData("3.8", "3.7.0.0", true)]
        public void WhenComparingAReleaseTag_ThenOnlyLaterVersionsAreNewer(string tag, string current, bool expected)
        {
            Assert.Equal(expected, Updater.isNewer(tag, Version.Parse(current)));
        }

        [Fact]
        public void WhenTheTagIsNotAVersion_ThenItIsAnError()
        {
            Assert.Throws<FormatException>(() => Updater.isNewer("vnext", new Version(3, 7)));
        }
    }
}
