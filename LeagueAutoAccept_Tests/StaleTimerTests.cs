using LeagueAutoAccept;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    public class StaleTimerTests
    {
        [Fact]
        public void WhenTheValueStaysTheSame_ThenTheTimeKeepsCounting()
        {
            var timer = new StaleTimer();

            Assert.Equal(0, timer.MillisecondsSinceChange("22927 left", 1000));
            Assert.Equal(1300, timer.MillisecondsSinceChange("22927 left", 2300));
            Assert.Equal(2600, timer.MillisecondsSinceChange("22927 left", 3600));
        }

        [Fact]
        public void WhenTheValueChanges_ThenTheTimeStartsAgain()
        {
            var timer = new StaleTimer();
            timer.MillisecondsSinceChange("25000 left", 1000);

            Assert.Equal(0, timer.MillisecondsSinceChange("22927 left", 3000));
            Assert.Equal(500, timer.MillisecondsSinceChange("22927 left", 3500));
        }
    }
}
