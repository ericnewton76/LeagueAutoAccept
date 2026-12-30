namespace LeagueAutoAccept.Screens
{
    /// <summary>The menus that are nothing more than a list of items.</summary>
    internal static class Menus
    {
        public static MenuScreen Settings() => new(new SettingsMenu());

        public static MenuScreen Delays() => new(new DelaysMenu());

        public static MenuScreen Languages() => new(new LanguagesMenu());

        /// <summary>The two summoner spells of a pick.</summary>
        public static MenuScreen Spells(ChampionPick pick, Role role) => new(new SpellsMenu(pick, role));

        public static MenuScreen Arena() => new(new ArenaMenu());
    }
}
