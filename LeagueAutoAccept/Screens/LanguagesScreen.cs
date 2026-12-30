using LeagueAutoAccept.Settings;
using LeagueAutoAccept.Terminal;

namespace LeagueAutoAccept.Screens
{
    /// <summary>The ids of the items are language codes.</summary>
    internal sealed class LanguagesScreen : MenuScreen
    {
        public LanguagesScreen()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            Menu.RowsAboveCenter = 2;

            foreach (var (code, name) in Strings.AvailableLanguages)
            {
                Menu.Add(new MenuItem(code) { LabelKey = null, Label = name });
            }
        }

        protected override void UpdateItems()
        {
            foreach (MenuItem item in Menu.Items)
            {
                Menu.ShowSelected(item.Id, item.Id == Strings.CurrentLanguage);
            }
        }

        public override void OnEnter(MenuItem item, ScreenHost host)
        {
            SettingsStore.selectLanguage(item.Id);
            host.Back();
        }
    }
}
