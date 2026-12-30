using LeagueAutoAccept.Terminal;

namespace LeagueAutoAccept.Screens
{
    internal sealed class ArenaMenu : MenuHandler
    {
        public override Menu CreateMenu() => new()
        {
            RowsAboveCenter = 4,
            Items = new[]
            {
                MenuItem.Toggle("enable_bravery", Settings.Current.Bravery, "desc_enable_bravery_1", "desc_enable_bravery_2"),
                MenuItem.Toggle("ban_crowd_favourite", Settings.Current.BanCrowdFavourite, "desc_ban_crowd_favourite_1", "desc_ban_crowd_favourite_2"),
                MenuItem.OpenWithValue("crowd_favourite_1st", Settings.Current.CrowdFavourites[0].Name, "desc_crowd_favourite_1st", "desc_picked_over_bravery"),
                MenuItem.OpenWithValue("crowd_favourite_2nd", Settings.Current.CrowdFavourites[1].Name, "desc_crowd_favourite_2nd", "desc_picked_over_bravery"),
                MenuItem.OpenWithValue("crowd_favourite_3rd", Settings.Current.CrowdFavourites[2].Name, "desc_crowd_favourite_3rd", "desc_picked_over_bravery"),
                MenuItem.OpenWithValue("crowd_favourite_4th", Settings.Current.CrowdFavourites[3].Name, "desc_crowd_favourite_4th", "desc_picked_over_bravery"),
                MenuItem.OpenWithValue("crowd_favourite_5th", Settings.Current.CrowdFavourites[4].Name, "desc_crowd_favourite_5th", "desc_picked_over_bravery")
            }
        };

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
