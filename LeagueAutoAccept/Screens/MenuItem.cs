using System;
using System.Collections.Generic;
using LeagueAutoAccept.Terminal;
using Spectre.Console;

namespace LeagueAutoAccept.Screens
{
    /// <summary>
    /// The state of one row of a menu, and nothing more. The <see cref="MenuHandler"/> keeps it up to date, and the
    /// <see cref="MenuScreen"/> defines what the item does.
    /// </summary>
    internal class MenuItem
    {
        /// <param name="id">Also the translation key of the label, unless another one is set.</param>
        public MenuItem(string id, params string[] descriptionKeys)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            LabelKey = id;
            DescriptionKeys = descriptionKeys;
        }

        /// <summary>Tells the items of a menu apart.</summary>
        public string Id { get; }

        /// <summary>Null for a label that isn't translated.</summary>
        public string LabelKey { get; set; }

        public string Label { get; set; } = "";

        public string Value { get; set; } = "";

        public Style ValueStyle { get; set; } = Theme.Value;

        /// <summary>Room to keep for the value, so that the menu doesn't change width when it changes.</summary>
        public int ValueWidth { get; set; }

        /// <summary>Translation keys of the lines shown while the item is selected.</summary>
        public IReadOnlyList<string> DescriptionKeys { get; set; }

        /// <summary>What the keys do that only this item has, shown in the keys panel while the item is selected.</summary>
        public IReadOnlyList<string> KeysExplanation { get; set; } = Array.Empty<string>();
    }
}
