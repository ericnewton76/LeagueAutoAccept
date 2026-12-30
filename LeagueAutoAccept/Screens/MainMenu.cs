using System;
using System.Collections.Generic;
using LeagueAutoAccept.Terminal;

namespace LeagueAutoAccept.Screens
{
    /// <summary>
    /// The main menu: the bans and picks, which act on the selected role, then the other rows and then the buttons.
    /// </summary>
    internal sealed class MainMenu : MenuHandler
    {
        public const int ButtonCount = 3;

        private const int RowsPerPick = 3;

        private static readonly string[] BanKeys = { "first_ban", "second_ban" };
        private static readonly string[] PickKeys = { "first_pick", "second_pick", "third_pick" };

        // The role instead of its column, because the columns change with the lobby. Null until the user moves.
        private Role? selectedRole;

        public static int GridRows => RolePicks.BanCount + RolePicks.Count * RowsPerPick;

        private Role SelectedRole
        {
            get
            {
                Role[] roles = RolePicks.RolesToShow(Settings.Current);
                return roles[SelectedColumn(roles)];
            }
        }

        public int SelectedColumn(Role[] roles) => selectedRole == null ? 0 : Math.Max(0, Array.IndexOf(roles, selectedRole.Value));

        /// <param name="offset">How many columns to go to the right.</param>
        public void MoveToRole(int offset)
        {
            Role[] roles = RolePicks.RolesToShow(Settings.Current);
            selectedRole = roles[Math.Clamp(SelectedColumn(roles) + offset, 0, roles.Length - 1)];
        }

        public static void TogglePause() => MainLogic.isPaused = MainLogic.isPaused == false;

        public override Menu CreateMenu()
        {
            var items = new List<MenuItem>();
            for (int i = 0; i < RolePicks.BanCount; i++)
            {
                items.Add(GridItem.Create(BanKeys[i], GridPart.Ban, i));
            }
            for (int i = 0; i < RolePicks.Count; i++)
            {
                items.Add(GridItem.Create(PickKeys[i], GridPart.Champion, i));
                items.Add(GridItem.Create("runes", GridPart.Runes, i));
                items.Add(GridItem.Create("summoners", GridPart.Spells, i));
            }

            items.Add(MenuItem.Toggle("show_every_role", Settings.Current.ShowEveryRole));
            items.Add(MenuItem.OpenOnOff("instant_chat_messages", Settings.chatMessagesEnabled
                ? Strings.Get("enabled") + ", " + Settings.Current.ChatMessages.Count
                : Strings.Get("disabled"), Settings.chatMessagesEnabled));
            items.Add(MenuItem.OnOff("automation", "automation_enabled", "paused", MainLogic.isPaused == false));

            items.Add(MenuItem.Open("nav_settings"));
            items.Add(MenuItem.Open("nav_arena"));
            items.Add(MenuItem.Open("nav_info"));
            return new Menu { Items = items };
        }

        public override void OnEnter(MenuItem item, ScreenHost host)
        {
            if (item is GridItem gridItem)
            {
                OpenGridItem(gridItem, host);
                return;
            }

            switch (item.Id)
            {
                case "show_every_role":
                    Settings.toggle(ref Settings.Current.ShowEveryRole);
                    break;
                case "instant_chat_messages":
                    new ChatListScreen().Open(host);
                    break;
                case "automation":
                    TogglePause();
                    break;
                case "nav_settings":
                    host.Push(Menus.Settings());
                    break;
                case "nav_arena":
                    host.Push(Menus.Arena());
                    break;
                case "nav_info":
                    host.Push(new InfoScreen());
                    break;
                default:
                    throw UnknownItem(item.Id);
            }
        }

        public override void OnEscape(ScreenHost host) => host.Push(new ExitScreen());

        private void OpenGridItem(GridItem item, ScreenHost host)
        {
            Role role = SelectedRole;
            if (item.Part == GridPart.Ban)
            {
                Pickers.Bans(Settings.Current.BansFor(role)[item.Index]).Open(host);
                return;
            }

            ChampionPick pick = Settings.Current.PicksFor(role)[item.Index];
            switch (item.Part)
            {
                case GridPart.Champion:
                    Pickers.Champions(pick).Open(host);
                    break;
                case GridPart.Runes:
                    Pickers.Runes(pick, role).Open(host);
                    break;
                case GridPart.Spells:
                    host.Push(Menus.Spells(pick, role));
                    break;
                default:
                    throw UnknownItem(item.Id);
            }
        }
    }
}
