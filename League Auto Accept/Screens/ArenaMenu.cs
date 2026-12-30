using League_Auto_Accept.Terminal;

namespace League_Auto_Accept.Screens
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
                    LegacyScreen.OpenChampions(host, 5);
                    break;
                case "crowd_favourite_2nd":
                    LegacyScreen.OpenChampions(host, 6);
                    break;
                case "crowd_favourite_3rd":
                    LegacyScreen.OpenChampions(host, 7);
                    break;
                case "crowd_favourite_4th":
                    LegacyScreen.OpenChampions(host, 8);
                    break;
                case "crowd_favourite_5th":
                    LegacyScreen.OpenChampions(host, 9);
                    break;
                default:
                    throw UnknownItem(item.Id);
            }
        }
    }
}
