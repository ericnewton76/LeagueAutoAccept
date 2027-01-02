using System;
using System.Diagnostics;
using System.Threading.Tasks;
using LeagueAutoAccept;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    public class PollSignalTests
    {
        private const int Long = 60_000;

        private static double Measure(Action action)
        {
            var time = Stopwatch.StartNew();
            action();
            return time.Elapsed.TotalMilliseconds;
        }

        [Fact]
        public void WhenNothingChanges_ThenTheWholeWaitPasses()
        {
            var signal = new PollSignal(0);
            Assert.InRange(Measure(() => signal.Wait(100)), 80, Long / 2);
        }

        [Fact]
        public void WhenSomethingChangesDuringTheWait_ThenItEnds()
        {
            var signal = new PollSignal(0);
            _ = Task.Delay(50).ContinueWith(_ => signal.Set());
            Assert.InRange(Measure(() => signal.Wait(Long)), 0, Long / 2);
        }

        [Fact]
        public void WhenManyThingsChangeBeforeTheWait_ThenTheyShareOneShortWait()
        {
            var signal = new PollSignal(100);
            signal.Set();
            signal.Set();
            Assert.InRange(Measure(() => signal.Wait(Long)), 80, Long / 2);
            // Nothing is left of them
            Assert.InRange(Measure(() => signal.Wait(200)), 180, Long / 2);
        }
    }
}
