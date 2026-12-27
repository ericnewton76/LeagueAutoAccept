using System;
using System.Collections.Generic;
using LeagueAutoAccept.Terminal;
using Spectre.Console;

namespace LeagueAutoAccept.Screens
{
    /// <summary>One row of a menu. Texts are read on every draw, so they follow the settings and the language.</summary>
    internal sealed class MenuItem
    {
        private const string Unselected = "Unselected";
        private const int LongestDelay = 9;
        private const int LongestChampionName = 15;

        private MenuItem(Func<string> label)
        {
            Label = label;
        }

        public Func<string> Label { get; }

        public Func<string> Value { get; private init; } = () => "";

        public Func<Style> ValueStyle { get; private init; } = () => Theme.Value;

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
                ValueStyle = () => value == null || value() == Unselected ? Theme.Muted : Theme.Value,
                ValueWidth = () => value == null ? 0 : LongestChampionName,
                DescriptionKeys = descriptionKeys,
                OnEnter = open
            };
        }

        /// <summary>An item that opens the details of something that can be on or off.</summary>
        public static MenuItem OpenOnOff(string labelKey, Action<ScreenHost> open, Func<string> value, Func<bool> isOn)
        {
            return new MenuItem(() => Strings.Get(labelKey))
            {
                Value = value,
                ValueStyle = () => Theme.OnOff(isOn()),
                ValueWidth = () => LongestChampionName,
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
                ValueStyle = () => Theme.OnOff(isOn()),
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
                ValueStyle = () => Theme.On,
                ValueWidth = () => Strings.Get("selected").Length,
                OnEnter = choose
            };
        }
    }
}
