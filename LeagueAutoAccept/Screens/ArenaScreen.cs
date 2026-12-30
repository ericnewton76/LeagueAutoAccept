using LeagueAutoAccept.Terminal;

namespace LeagueAutoAccept.Screens
{
    internal sealed class ArenaScreen : MenuScreen
    {
        public ArenaScreen()
            : base(new MenuHandler(
                new MenuItem("enable_bravery", "desc_enable_bravery_1", "desc_enable_bravery_2"),
                new MenuItem("ban_crowd_favourite", "desc_ban_crowd_favourite_1", "desc_ban_crowd_favourite_2"),
                new MenuItem("crowd_favourite_1st", "desc_crowd_favourite_1st", "desc_picked_over_bravery"),
                new MenuItem("crowd_favourite_2nd", "desc_crowd_favourite_2nd", "desc_picked_over_bravery"),
                new MenuItem("crowd_favourite_3rd", "desc_crowd_favourite_3rd", "desc_picked_over_bravery"),
                new MenuItem("crowd_favourite_4th", "desc_crowd_favourite_4th", "desc_picked_over_bravery"),
                new MenuItem("crowd_favourite_5th", "desc_crowd_favourite_5th", "desc_picked_over_bravery"))
            {
                RowsAboveCenter = 4
            })
        {
        }

        protected override void UpdateItems()
        {
            Menu.ShowYesNo("enable_bravery", Settings.Current.Bravery);
            Menu.ShowYesNo("ban_crowd_favourite", Settings.Current.BanCrowdFavourite);
            Menu.ShowChoice("crowd_favourite_1st", Settings.Current.CrowdFavourites[0].Name);
            Menu.ShowChoice("crowd_favourite_2nd", Settings.Current.CrowdFavourites[1].Name);
            Menu.ShowChoice("crowd_favourite_3rd", Settings.Current.CrowdFavourites[2].Name);
            Menu.ShowChoice("crowd_favourite_4th", Settings.Current.CrowdFavourites[3].Name);
            Menu.ShowChoice("crowd_favourite_5th", Settings.Current.CrowdFavourites[4].Name);
        }

        public override void OnEnter(MenuItem item, ScreenHost host)
        {
            switch (item.Id)
            {
                case "enable_bravery":
                    Settings.toggle(ref Settings.Current.Bravery);
                    break;
                case "ban_crowd_favourite":
                    Settings.toggle(ref Settings.Current.BanCrowdFavourite);
                    break;
                case "crowd_favourite_1st":
                    Pickers.Champions(Settings.Current.CrowdFavourites[0]).Open(host);
                    break;
                case "crowd_favourite_2nd":
                    Pickers.Champions(Settings.Current.CrowdFavourites[1]).Open(host);
                    break;
                case "crowd_favourite_3rd":
                    Pickers.Champions(Settings.Current.CrowdFavourites[2]).Open(host);
                    break;
                case "crowd_favourite_4th":
                    Pickers.Champions(Settings.Current.CrowdFavourites[3]).Open(host);
                    break;
                case "crowd_favourite_5th":
                    Pickers.Champions(Settings.Current.CrowdFavourites[4]).Open(host);
                    break;
                default:
                    throw UnknownItem(item.Id);
            }
        }
    }
}
