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

        [Theory]
        [InlineData("v3.7", false)]
        [InlineData("v4.0", true)] // the final release of the beta
        [InlineData("v4.1", true)]
        public void WhenRunningABeta_ThenItsFinalReleaseIsNewer(string tag, bool expected)
        {
            Assert.Equal(expected, Updater.isNewer(tag, new Version(4, 0, 0, 0), isPrerelease: true));
        }

        [Theory]
        [InlineData("4.0.0-beta.274+f87b7ef5", "4.0-beta.274")]
        [InlineData("4.0.0-beta.274", "4.0-beta.274")]
        [InlineData("4.0.0-my-branch.1", "4.0-my-branch.1")]
        [InlineData("4.0.0", "4.0")]
        [InlineData("4.0.1", "4.0.1")]
        [InlineData("4.0.10", "4.0.10")]
        [InlineData("4.0", "4.0")]
        public void WhenTheVersionIsShown_ThenItIsShort(string version, string expected)
        {
            Assert.Equal(expected, Updater.shortVersion(version));
        }

        [Fact]
        public void WhenTheTagIsNotAVersion_ThenItIsAnError()
        {
            Assert.Throws<FormatException>(() => Updater.isNewer("vnext", new Version(3, 7)));
        }
    }
}
