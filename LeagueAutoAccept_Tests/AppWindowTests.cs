using LeagueAutoAccept.Terminal;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    public class AppWindowTests
    {
        [Fact]
        public void WhenStartedOutsideWindowsTerminal_ThenANewWindowIsNeeded()
        {
            Assert.True(AppWindow.IsNeeded(new string[0], isWindowsTerminal: false));
        }

        [Fact]
        public void WhenStartedInWindowsTerminal_ThenItStaysThere()
        {
            Assert.False(AppWindow.IsNeeded(new string[0], isWindowsTerminal: true));
        }

        [Fact]
        public void WhenStartedAgainInEitherConsole_ThenNoOtherWindowIsNeeded()
        {
            Assert.False(AppWindow.IsNeeded(AppWindow.WindowsTerminalArguments(@"C:\app.exe", "App", 120, 30), isWindowsTerminal: false));
            Assert.False(AppWindow.IsNeeded(AppWindow.ConhostArguments(@"C:\app.exe"), isWindowsTerminal: false));
        }

        [Fact]
        public void WhenOpeningWindowsTerminal_ThenTheSizeIsPassed()
        {
            string[] arguments = AppWindow.WindowsTerminalArguments(@"C:\app.exe", "App", 120, 30);

            Assert.Equal(new[] { "-w", "new", "--size", "120,30", "new-tab", "--title", "App", @"C:\app.exe", "--in-window" }, arguments);
        }

        [Fact]
        public void WhenThePathHasASemicolon_ThenItIsEscapedForWindowsTerminal()
        {
            string[] arguments = AppWindow.WindowsTerminalArguments(@"C:\a;b\app.exe", "App", 120, 30);

            Assert.Contains(@"C:\a\;b\app.exe", arguments);
        }
    }
}
