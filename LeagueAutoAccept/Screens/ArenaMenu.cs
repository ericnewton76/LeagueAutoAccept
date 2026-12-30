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
                MenuItem.Toggle("enable_bravery", Settings.bravery, "desc_enable_bravery_1", "desc_enable_bravery_2"),
                MenuItem.Toggle("ban_crowd_favourite", Settings.banCrowdFavourite, "desc_ban_crowd_favourite_1", "desc_ban_crowd_favourite_2"),
                MenuItem.OpenWithValue("crowd_favourite_1st", Settings.crowdFavouraiteChamp1[0], "desc_crowd_favourite_1st", "desc_picked_over_bravery"),
                MenuItem.OpenWithValue("crowd_favourite_2nd", Settings.crowdFavouraiteChamp2[0], "desc_crowd_favourite_2nd", "desc_picked_over_bravery"),
                MenuItem.OpenWithValue("crowd_favourite_3rd", Settings.crowdFavouraiteChamp3[0], "desc_crowd_favourite_3rd", "desc_picked_over_bravery"),
                MenuItem.OpenWithValue("crowd_favourite_4th", Settings.crowdFavouraiteChamp4[0], "desc_crowd_favourite_4th", "desc_picked_over_bravery"),
                MenuItem.OpenWithValue("crowd_favourite_5th", Settings.crowdFavouraiteChamp5[0], "desc_crowd_favourite_5th", "desc_picked_over_bravery")
            }
        };

        public override void OnEnter(MenuItem item, ScreenHost host)
        {
            switch (item.Id)
            {
                case "enable_bravery":
                    Settings.toggle(ref Settings.bravery);
                    break;
                case "ban_crowd_favourite":
                    Settings.toggle(ref Settings.banCrowdFavourite);
                    break;
                case "crowd_favourite_1st":
                    Pickers.Champions(Settings.crowdFavouraiteChamp1).Open(host);
                    break;
                case "crowd_favourite_2nd":
                    Pickers.Champions(Settings.crowdFavouraiteChamp2).Open(host);
                    break;
                case "crowd_favourite_3rd":
                    Pickers.Champions(Settings.crowdFavouraiteChamp3).Open(host);
                    break;
                case "crowd_favourite_4th":
                    Pickers.Champions(Settings.crowdFavouraiteChamp4).Open(host);
                    break;
                case "crowd_favourite_5th":
                    Pickers.Champions(Settings.crowdFavouraiteChamp5).Open(host);
                    break;
                default:
                    throw UnknownItem(item.Id);
            }
        }
    }
}
