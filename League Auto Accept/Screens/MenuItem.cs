using System;
using System.Collections.Generic;
using League_Auto_Accept.Terminal;

namespace League_Auto_Accept.Screens
{
    /// <summary>One row of a menu. Texts are read on every draw, so they follow the settings and the language.</summary>
    internal sealed class MenuItem
    {
        private const int LongestDelay = 9;
        private const int LongestChampionName = 15;

        private MenuItem(Func<string> label)
        {
            Label = label;
        }

        public Func<string> Label { get; }

        public Func<string> Value { get; private init; } = () => "";

        /// <summary>Room to keep for the value, so that the menu doesn't change width when it changes.</summary>
        public Func<int> ValueWidth { get; private init; } = () => 0;

        /// <summary>Translation keys of the lines shown while the item is selected.</summary>
        public IReadOnlyList<string> DescriptionKeys { get; private init; } = Array.Empty<string>();

        public Action<ScreenHost> OnEnter { get; private init; } = _ => { };

        /// <summary>Receives a typed digit, or -1 for Backspace.</summary>
        public Action<int> OnDigit { get; private init; } = _ => { };

        /// <summary>An item that opens something and may show what is chosen there.</summary>
        public static MenuItem Open(string labelKey, Action<ScreenHost> open, Func<string> value = null, params string[] descriptionKeys)
        {
            return new MenuItem(() => Strings.Get(labelKey))
            {
                Value = value ?? (() => ""),
                ValueWidth = () => value == null ? 0 : LongestChampionName,
                DescriptionKeys = descriptionKeys,
                OnEnter = open
            };
        }

        public static MenuItem Toggle(string labelKey, Func<bool> isOn, Action toggle, params string[] descriptionKeys)
        {
            return OnOff(labelKey, "yes", "no", isOn, toggle, descriptionKeys);
        }

        public static MenuItem OnOff(string labelKey, string onKey, string offKey, Func<bool> isOn, Action toggle, params string[] descriptionKeys)
        {
            return new MenuItem(() => Strings.Get(labelKey))
            {
                Value = () => Strings.Get(isOn() ? onKey : offKey),
                ValueWidth = () => Math.Max(Strings.Get(onKey).Length, Strings.Get(offKey).Length),
                DescriptionKeys = descriptionKeys,
                OnEnter = _ => toggle()
            };
        }

        public static MenuItem Delay(string labelKey, Func<int> value, Action<int> onDigit, params string[] descriptionKeys)
        {
            return new MenuItem(() => Strings.Get(labelKey))
            {
                Value = () => value().ToString(),
                ValueWidth = () => LongestDelay,
                DescriptionKeys = descriptionKeys,
                OnDigit = onDigit
            };
        }

        public static MenuItem Choice(string label, Func<bool> isSelected, Action<ScreenHost> choose)
        {
            return new MenuItem(() => label)
            {
                Value = () => isSelected() ? Strings.Get("selected") : "",
                ValueWidth = () => Strings.Get("selected").Length,
                OnEnter = choose
            };
        }
    }
}
