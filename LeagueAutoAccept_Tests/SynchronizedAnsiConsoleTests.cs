using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LeagueAutoAccept.Terminal;
using Spectre.Console;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    public class SynchronizedAnsiConsoleTests
    {
        private static void RunOnThreads(int count, Action<int> action)
        {
            using var start = new Barrier(count);
            Task[] tasks = Enumerable.Range(0, count)
                .Select(id => Task.Factory.StartNew(() =>
                {
                    start.SignalAndWait();
                    action(id);
                }, TaskCreationOptions.LongRunning))
                .ToArray();
            Task.WaitAll(tasks);
        }

        [Fact]
        public void WhenSeveralThreadsUseTheConsole_ThenCallsNeverOverlap()
        {
            var grid = new GridConsole(40, 5);
            var console = new SynchronizedAnsiConsole(grid);

            RunOnThreads(4, id =>
            {
                for (int i = 0; i < 300; i++)
                {
                    console.Synchronize(output =>
                    {
                        output.Cursor.SetPosition(1, id + 1);
                        output.Write(new Text("text"));
                    });
                    console.Cursor.Show(false);
                    console.Cursor.Move(CursorDirection.Up, 1);
                    console.WriteAnsi(_ => { });
                    if (i % 50 == 0)
                    {
                        console.Clear(true);
                    }
                }
            });

            Assert.Equal(0, grid.OverlappingCalls);
        }

        [Fact]
        public void WhenSeveralThreadsSynchronize_ThenCursorMovesAndWritesStayTogether()
        {
            var grid = new GridConsole(20, 4);
            var console = new SynchronizedAnsiConsole(grid);

            RunOnThreads(4, id =>
            {
                for (int i = 0; i < 300; i++)
                {
                    console.Synchronize(output =>
                    {
                        output.Cursor.SetPosition(1, id + 1);
                        output.Write(new Text(new string((char)('a' + id), 10)));
                    });
                }
            });

            Assert.Equal(
                new[] { "aaaaaaaaaa##########", "bbbbbbbbbb##########", "cccccccccc##########", "dddddddddd##########" },
                grid.Lines);
        }

        [Fact]
        public async Task WhenAnotherThreadHoldsTheOutputLock_ThenInputCanStillBeRead()
        {
            var grid = new GridConsole(20, 4);
            var console = new SynchronizedAnsiConsole(grid);

            Assert.Same(grid.Input, console.Input);

            using var entered = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            Task holder = Task.Run(() => console.Synchronize(_ =>
            {
                entered.Set();
                release.Wait();
            }));
            entered.Wait();

            // Input must be reachable while another thread holds the output lock
            Task<bool> read = Task.Run(() => console.Input.IsKeyAvailable());
            bool finished = await Task.WhenAny(read, Task.Delay(5000)) == read;
            release.Set();
            await holder;

            Assert.True(finished);
        }

        [Fact]
        public async Task WhenASynchronizedActionThrows_ThenTheLockIsReleased()
        {
            var console = new SynchronizedAnsiConsole(new GridConsole(20, 4));

            Assert.Throws<InvalidOperationException>(
                () => console.Synchronize(_ => throw new InvalidOperationException()));

            Task write = Task.Run(() => console.Write(new Text("ok")));
            Assert.Same(write, await Task.WhenAny(write, Task.Delay(5000)));
        }
    }
}
