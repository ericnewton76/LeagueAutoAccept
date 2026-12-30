using System;
using LeagueAutoAccept.Settings;
using LeagueAutoAccept;
using Xunit;

namespace LeagueAutoAccept_Tests
{
    public sealed class IntSettingTests
    {
        private readonly IntSetting plain = new(0, 10, 7);
        private readonly IntSetting special = new(0, 10, 5, new SpecialValue(-1, "test not set", 'N'), new SpecialValue(-2, "test auto", 'A'));

        [Fact]
        public void WhenItIsCreated_ThenItHasItsDefault()
        {
            Assert.Equal((7, 7), (plain.Value, plain.Default));
            Assert.Equal(-1, new IntSetting(0, 10, -1, new SpecialValue(-1, "test", 'N')).Value);
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(10, 10)]
        [InlineData(-1, 0)]
        [InlineData(int.MaxValue, 10)]
        [InlineData(int.MinValue, 0)]
        public void WhenAValueIsNotAllowed_ThenTheNearestOneIsUsed(int value, int expected)
        {
            plain.Value = value;
            Assert.Equal(expected, plain.Value);
            Assert.Null(plain.Special);
        }

        [Theory]
        [InlineData(-1, -1, "test not set")]
        [InlineData(-2, -2, "test auto")]
        [InlineData(-9, -2, "test auto")]
        [InlineData(11, 10, null)]
        public void WhenThereAreSpecialValues_ThenTheyAreAllowedToo(int value, int expected, string name)
        {
            special.Value = value;
            Assert.Equal((expected, name), (special.Value, special.Special?.NameKey));
        }

        [Fact]
        public void WhenSteppingPastTheRange_ThenTheSpecialValuesFollowAndItStopsAtTheEnds()
        {
            special.Value = 1;
            Assert.Equal(new[] { 0, -1, -2, -2 }, Decrease(special, 4));
            Assert.Equal(new[] { -1, 0, 1 }, Increase(special, 3));

            special.Value = 9;
            Assert.Equal(new[] { 10, 10 }, Increase(special, 2));

            plain.Value = 1;
            Assert.Equal(new[] { 0, 0 }, Decrease(plain, 2));
        }

        [Fact]
        public void WhenTwoSettingsHaveTheSameSpecialValue_ThenEachUsesItsOwnNumber()
        {
            var below = new IntSetting(0, 10, 0, new SpecialValue(-1, "test never", 'N'));
            var above = new IntSetting(0, 10, 10, new SpecialValue(15, "test never", 'N'));

            below.Decrease();
            above.Increase();
            Assert.Equal((-1, 15), (below.Value, above.Value));
            Assert.True(below.Is("test never") && above.Is("test never"));

            above.Decrease();
            Assert.Equal(10, above.Value);
            Assert.False(above.Is("test never"));

            above.Choose("test never");
            Assert.Equal(15, above.Value);
            Assert.Throws<InvalidOperationException>(() => plain.Choose("test never"));
        }

        [Fact]
        public void WhenTheSpecialValuesAreOnBothSides_ThenTheArrowsReachThemAtTheEnds()
        {
            var delay = new IntSetting(1, 3, 2, new SpecialValue(0, "test instant", 'I'), new SpecialValue(9, "test never", 'N'));
            Assert.Equal(new[] { 1, 0, 0 }, Decrease(delay, 3));
            Assert.Equal(new[] { 1, 2, 3, 9, 9 }, Increase(delay, 5));

            delay.TypeDigit(0);
            Assert.Equal(0, delay.Value);
            delay.TypeDigit(3);
            Assert.Equal(3, delay.Value);
            delay.RemoveDigit();
            Assert.Equal(0, delay.Value);
        }

        [Theory]
        [InlineData('N', -1)]
        [InlineData('n', -1)]
        [InlineData('a', -2)]
        [InlineData('x', 5)]
        public void WhenAKeyIsPressed_ThenOnlyItsSpecialValueIsChosen(char key, int expected)
        {
            special.ChooseByKey(key);
            Assert.Equal(expected, special.Value);
        }

        private static int[] Decrease(IntSetting setting, int count) => Repeat(setting, setting.Decrease, count);

        private static int[] Increase(IntSetting setting, int count) => Repeat(setting, setting.Increase, count);

        private static int[] Repeat(IntSetting setting, Action change, int count)
        {
            var values = new int[count];
            for (int i = 0; i < count; i++)
            {
                change();
                values[i] = setting.Value;
            }
            return values;
        }

        [Theory]
        [InlineData(0, 5, 5)]
        [InlineData(1, 0, 10)]
        [InlineData(3, 5, 10)]
        [InlineData(-1, 4, 4)] // starts a new number
        public void WhenADigitIsTyped_ThenItIsAddedWithinTheRange(int value, int digit, int expected)
        {
            special.Value = value;
            special.TypeDigit(digit);
            Assert.Equal(expected, special.Value);
        }

        [Theory]
        [InlineData(10, 1)]
        [InlineData(4, 0)]
        [InlineData(0, 0)]
        [InlineData(-1, -1)]
        public void WhenADigitIsRemoved_ThenASpecialValueStays(int value, int expected)
        {
            special.Value = value;
            special.RemoveDigit();
            Assert.Equal(expected, special.Value);
        }

        [Fact]
        public void WhenTheRulesContradictEachOther_ThenItCannotBeCreated()
        {
            Assert.Throws<ArgumentException>(() => new IntSetting(0, 10, 5, new SpecialValue(10, "test", 'N')));
            Assert.Throws<ArgumentOutOfRangeException>(() => new IntSetting(0, 10, 11));
            Assert.Throws<ArgumentException>(() => new IntSetting(10, 0, 5));
            Assert.Throws<ArgumentException>(() => new IntSetting(0, 10, 5, new SpecialValue(-1, "test", '1')));
            Assert.Throws<ArgumentException>(() => new IntSetting(0, 10, 5, new SpecialValue(-1, "test", 'n'), new SpecialValue(-2, "test 2", 'N')));
        }
    }
}
