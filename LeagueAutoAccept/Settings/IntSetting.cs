using System;
using System.Collections.Generic;
using System.Linq;

namespace LeagueAutoAccept.Settings
{
    /// <summary>A number that means something else in one setting. Another setting can use another number for the same.</summary>
    /// <param name="NameKey">What it means, which is also its translation key.</param>
    /// <param name="Key">The letter on the keyboard that chooses it. Upper or lower case doesn't matter.</param>
    internal sealed record SpecialValue(int Value, string NameKey, char Key);

    /// <summary>A setting with a number, which knows what it can be set to.</summary>
    internal sealed class IntSetting
    {
        private int value;

        /// <param name="specialValues">
        /// Can also be chosen. They must be outside the range, so that a number never has two meanings.
        /// </param>
        public IntSetting(int min, int max, int defaultValue, params SpecialValue[] specialValues)
        {
            if (min > max)
            {
                throw new ArgumentException($"The range {min} to {max} is empty.");
            }

            Min = min;
            Max = max;
            SpecialValues = specialValues;
            if (specialValues.Any(special => IsInRange(special.Value)))
            {
                throw new ArgumentException($"The special values must be outside {min} to {max}.", nameof(specialValues));
            }
            if (specialValues.Any(special => char.IsLetter(special.Key) == false)
                || specialValues.DistinctBy(special => char.ToUpperInvariant(special.Key)).Count() < specialValues.Length)
            {
                throw new ArgumentException("Every special value needs a letter of its own.", nameof(specialValues));
            }
            if (IsAllowed(defaultValue) == false)
            {
                throw new ArgumentOutOfRangeException(nameof(defaultValue), defaultValue, null);
            }

            Default = defaultValue;
            value = defaultValue;
        }

        public int Min { get; }

        public int Max { get; }

        public int Default { get; }

        public IReadOnlyList<SpecialValue> SpecialValues { get; }

        /// <summary>A value that isn't allowed becomes the nearest one that is.</summary>
        public int Value
        {
            get => value;
            set => this.value = IsAllowed(value) ? value : AllowedOutsideRange().Append(Min).Append(Max).MinBy(allowed => Math.Abs((long)allowed - value));
        }

        /// <summary>The special value that is chosen, or null if it is a normal number.</summary>
        public SpecialValue Special => SpecialValues.FirstOrDefault(special => special.Value == value);

        /// <param name="nameKey">The name of a special value.</param>
        public bool Is(string nameKey) => Special?.NameKey == nameKey;

        /// <param name="nameKey">The name of one of the special values of this setting.</param>
        public void Choose(string nameKey) => value = SpecialValues.Single(special => special.NameKey == nameKey).Value;

        /// <summary>Chooses the special value with this key, if there is one.</summary>
        public void ChooseByKey(char key)
        {
            SpecialValue chosen = SpecialValues.FirstOrDefault(special => char.ToUpperInvariant(special.Key) == char.ToUpperInvariant(key));
            if (chosen != null)
            {
                value = chosen.Value;
            }
        }

        public bool IsAllowed(int number) => IsInRange(number) || AllowedOutsideRange().Contains(number);

        /// <summary>Goes to the next lower value that is allowed, including the special ones, if there is one.</summary>
        public void Decrease() => Step(-1);

        /// <summary>Goes to the next higher value that is allowed, including the special ones, if there is one.</summary>
        public void Increase() => Step(1);

        private void Step(int step)
        {
            if (IsInRange(value) && IsInRange((long)value + step))
            {
                value += step;
                return;
            }

            IEnumerable<int> next = AllowedOutsideRange().Append(Min).Append(Max).Where(allowed => step < 0 ? allowed < value : allowed > value);
            value = next.DefaultIfEmpty(value).MinBy(allowed => Math.Abs((long)allowed - value));
        }

        /// <summary>Adds a digit at the end. After a special value it starts a new number.</summary>
        public void TypeDigit(int digit)
        {
            long number = (Special == null ? value * 10L : 0) + digit;
            Value = (int)Math.Min(number, Max);
        }

        /// <summary>Removes the last digit. A special value has none, so it stays.</summary>
        public void RemoveDigit()
        {
            if (Special == null)
            {
                Value = value / 10;
            }
        }

        private bool IsInRange(long number) => number >= Min && number <= Max;

        private IEnumerable<int> AllowedOutsideRange() => SpecialValues.Select(special => special.Value);
    }
}
