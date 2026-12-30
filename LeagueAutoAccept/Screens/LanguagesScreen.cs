using System.Linq;
using LeagueAutoAccept.Terminal;

namespace LeagueAutoAccept.Screens
{
    /// <summary>The ids of the items are language codes.</summary>
    internal sealed class LanguagesScreen : MenuScreen
    {
        public LanguagesScreen()
            : base(new MenuHandler(CreateItems()) { RowsAboveCenter = 2 })
        {
        }

        private static MenuItem[] CreateItems()
        {
            return Strings.AvailableLanguages
                .Select(language => new MenuItem(language.Code) { LabelKey = null, Label = language.Name })
                .ToArray();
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
            Settings.selectLanguage(item.Id);
            host.Back();
        }
    }
}
