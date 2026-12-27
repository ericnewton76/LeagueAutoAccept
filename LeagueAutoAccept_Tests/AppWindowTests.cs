using LeagueAutoAccept.Terminal;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    public class AppWindowTests
    {
        [Fact]
        public void WhenStartedByTheUser_ThenItIsNotTheOwnWindow()
        {
            Assert.False(AppWindow.IsOwnWindow(new string[0]));
        }

        [Fact]
        public void WhenStartedWithEitherTerminal_ThenItIsTheOwnWindow()
        {
            Assert.True(AppWindow.IsOwnWindow(AppWindow.WindowsTerminalArguments(@"C:\app.exe", "App", 120, 30)));
            Assert.True(AppWindow.IsOwnWindow(AppWindow.ConhostArguments(@"C:\app.exe")));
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
