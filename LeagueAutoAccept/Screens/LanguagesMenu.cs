using System.Linq;
using LeagueAutoAccept.Terminal;

namespace LeagueAutoAccept.Screens
{
    /// <summary>The ids of the items are language codes.</summary>
    internal sealed class LanguagesMenu : MenuHandler
    {
        public override Menu CreateMenu() => new()
        {
            RowsAboveCenter = 2,
            Items = Strings.AvailableLanguages
                .Select(language => MenuItem.Choice(language.Code, language.Name, language.Code == Settings.currentLanguage))
                .ToArray()
        };

        public override void OnEnter(MenuItem item, ScreenHost host)
        {
            Settings.selectLanguage(item.Id);
            host.Back();
        }
    }
}
