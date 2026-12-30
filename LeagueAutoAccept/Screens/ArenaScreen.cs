using LeagueAutoAccept.Settings;
using LeagueAutoAccept.Terminal;

namespace LeagueAutoAccept.Screens
{
    internal sealed class ArenaScreen : MenuScreen
    {
        private readonly Settings.Settings settings;

        public ArenaScreen(Settings.Settings settings)
        {
            this.settings = settings;
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            Menu.RowsAboveCenter = 4;

            Menu.Add(new MenuItem("enable_bravery", "desc_enable_bravery_1", "desc_enable_bravery_2"));
            Menu.Add(new MenuItem("ban_crowd_favourite", "desc_ban_crowd_favourite_1", "desc_ban_crowd_favourite_2"));
            Menu.Add(new MenuItem("crowd_favourite_1st", "desc_crowd_favourite_1st", "desc_picked_over_bravery"));
            Menu.Add(new MenuItem("crowd_favourite_2nd", "desc_crowd_favourite_2nd", "desc_picked_over_bravery"));
            Menu.Add(new MenuItem("crowd_favourite_3rd", "desc_crowd_favourite_3rd", "desc_picked_over_bravery"));
            Menu.Add(new MenuItem("crowd_favourite_4th", "desc_crowd_favourite_4th", "desc_picked_over_bravery"));
            Menu.Add(new MenuItem("crowd_favourite_5th", "desc_crowd_favourite_5th", "desc_picked_over_bravery"));
        }

        protected override void UpdateItems()
        {
            Menu.ShowYesNo("enable_bravery", settings.Bravery.Value);
            Menu.ShowYesNo("ban_crowd_favourite", settings.BanCrowdFavourite.Value);
            Menu.ShowChoice("crowd_favourite_1st", settings.CrowdFavourites[0].Name);
            Menu.ShowChoice("crowd_favourite_2nd", settings.CrowdFavourites[1].Name);
            Menu.ShowChoice("crowd_favourite_3rd", settings.CrowdFavourites[2].Name);
            Menu.ShowChoice("crowd_favourite_4th", settings.CrowdFavourites[3].Name);
            Menu.ShowChoice("crowd_favourite_5th", settings.CrowdFavourites[4].Name);
        }

        public override void OnEnter(MenuItem item, ScreenHost host)
        {
            switch (item.Id)
            {
                case "enable_bravery":
                    SettingsStore.toggle(settings.Bravery);
                    break;
                case "ban_crowd_favourite":
                    SettingsStore.toggle(settings.BanCrowdFavourite);
                    break;
                case "crowd_favourite_1st":
                    Pickers.Champions(settings.CrowdFavourites[0]).Open(host);
                    break;
                case "crowd_favourite_2nd":
                    Pickers.Champions(settings.CrowdFavourites[1]).Open(host);
                    break;
                case "crowd_favourite_3rd":
                    Pickers.Champions(settings.CrowdFavourites[2]).Open(host);
                    break;
                case "crowd_favourite_4th":
                    Pickers.Champions(settings.CrowdFavourites[3]).Open(host);
                    break;
                case "crowd_favourite_5th":
                    Pickers.Champions(settings.CrowdFavourites[4]).Open(host);
                    break;
                default:
                    throw UnknownItem(item.Id);
            }
        }
    }
}
