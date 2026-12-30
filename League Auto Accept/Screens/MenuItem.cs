using System;
using System.Collections.Generic;

namespace League_Auto_Accept.Screens
{
    /// <summary>What one row of a menu shows. What it does is up to the <see cref="MenuHandler"/>.</summary>
    internal record MenuItem
    {
        private const int LongestDelay = 9;
        private const int LongestChampionName = 15;

        /// <summary>Tells the handler which item it is. The translation key of the label, unless that isn't unique.</summary>
        public string Id { get; init; }

        public string Label { get; init; }

        public string Value { get; init; } = "";

        /// <summary>Room to keep for the value, so that the menu doesn't change width when it changes.</summary>
        public int ValueWidth { get; init; }

        /// <summary>Translation keys of the lines shown while the item is selected.</summary>
        public IReadOnlyList<string> DescriptionKeys { get; init; } = Array.Empty<string>();

        /// <summary>An item that opens something.</summary>
        public static MenuItem Open(string labelKey, params string[] descriptionKeys)
        {
            return new MenuItem { Id = labelKey, Label = Strings.Get(labelKey), DescriptionKeys = descriptionKeys };
        }

        /// <summary>An item that opens something and shows what is chosen there.</summary>
        public static MenuItem OpenWithValue(string labelKey, string value, params string[] descriptionKeys)
        {
            return Open(labelKey, descriptionKeys) with { Value = value, ValueWidth = LongestChampionName };
        }

        public static MenuItem Toggle(string labelKey, bool isOn, params string[] descriptionKeys)
        {
            return OnOff(labelKey, "yes", "no", isOn, descriptionKeys);
        }

        public static MenuItem OnOff(string labelKey, string onKey, string offKey, bool isOn, params string[] descriptionKeys)
        {
            return new MenuItem
            {
                Id = labelKey,
                Label = Strings.Get(labelKey),
                Value = Strings.Get(isOn ? onKey : offKey),
                ValueWidth = Math.Max(Strings.Get(onKey).Length, Strings.Get(offKey).Length),
                DescriptionKeys = descriptionKeys
            };
        }

        public static MenuItem Delay(string labelKey, int delay, params string[] descriptionKeys)
        {
            return new MenuItem
            {
                Id = labelKey,
                Label = Strings.Get(labelKey),
                Value = delay.ToString(),
                ValueWidth = LongestDelay,
                DescriptionKeys = descriptionKeys
            };
        }

        public static MenuItem Choice(string id, string label, bool isSelected)
        {
            string selected = Strings.Get("selected");
            return new MenuItem
            {
                Id = id,
                Label = label,
                Value = isSelected ? selected : "",
                ValueWidth = selected.Length
            };
        }
    }
}
