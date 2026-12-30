namespace League_Auto_Accept.Screens
{
    /// <summary>The menus that are nothing more than a list of items.</summary>
    internal static class Menus
    {
        public static MenuScreen Settings() => new(new SettingsMenu());

        public static MenuScreen Delays() => new(new DelaysMenu());

        public static MenuScreen Languages() => new(new LanguagesMenu());

        public static MenuScreen Arena() => new(new ArenaMenu());
    }
}
