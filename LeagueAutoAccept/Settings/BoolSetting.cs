namespace LeagueAutoAccept.Settings
{
    /// <summary>A setting that is on or off.</summary>
    internal sealed class BoolSetting
    {
        public bool Value { get; set; }

        /// <summary>
        /// For a setting that only matters on the next launch, so it is useless without a saved file: turning it on
        /// also turns on saving.
        /// </summary>
        public bool NeedsSaving { get; init; }

        public void Toggle() => Value = Value == false;
    }
}
