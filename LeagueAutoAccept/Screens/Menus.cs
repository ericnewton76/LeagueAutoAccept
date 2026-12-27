using System.Linq;
using LeagueAutoAccept.Terminal;
using Config = LeagueAutoAccept.Settings;

namespace LeagueAutoAccept.Screens
{
    /// <summary>The menus that are nothing more than a list of items.</summary>
    internal static class Menus
    {
        public static MenuScreen Settings() => new(new[]
        {
            MenuItem.Toggle("save_settings_config", () => Config.saveSettings, Config.toggleSaveSettings,
                "desc_save_settings_1", "desc_save_settings_2"),
            MenuItem.Toggle("preload_data", () => Config.Current.PreloadData, () => Config.toggleAndKeep(ref Config.Current.PreloadData),
                "desc_preload_data_1", "desc_preload_data_2"),
            MenuItem.Toggle("instalock_pick", () => Config.Current.InstaLock, () => Config.toggle(ref Config.Current.InstaLock),
                "desc_instalock_pick_1", "desc_bypass_lock_delay"),
            MenuItem.Toggle("instalock_ban", () => Config.Current.InstaBan, () => Config.toggle(ref Config.Current.InstaBan),
                "desc_instalock_ban_1", "desc_bypass_lock_delay"),
            MenuItem.Toggle("disable_update_check", () => Config.Current.DisableUpdateCheck, () => Config.toggleAndKeep(ref Config.Current.DisableUpdateCheck),
                "desc_disable_update_check"),
            MenuItem.Toggle("auto_trade_pick_order", () => Config.Current.AutoPickOrderTrade, () => Config.toggle(ref Config.Current.AutoPickOrderTrade),
                "desc_auto_trade_pick_order"),
            MenuItem.Toggle("instant_hover_pick", () => Config.Current.InstantHover, () => Config.toggle(ref Config.Current.InstantHover),
                "desc_instant_hover_1", "desc_instant_hover_2"),
            MenuItem.Toggle("auto_restart_queue", () => Config.Current.AutoRestartQueue, () => Config.toggle(ref Config.Current.AutoRestartQueue),
                "desc_auto_restart_queue_1", "desc_auto_restart_queue_2"),
            MenuItem.Toggle("cancel_queue_after_dodge", () => Config.Current.CancelQueueAfterDodge, () => Config.toggle(ref Config.Current.CancelQueueAfterDodge),
                "desc_cancel_queue_dodge"),
            MenuItem.Toggle("show_every_role", () => Config.Current.ShowEveryRole, () => Config.toggle(ref Config.Current.ShowEveryRole),
                "desc_show_every_role_1", "desc_show_every_role_2"),
            MenuItem.Open("delay_settings", host => host.Push(Delays()), null, "desc_delay_settings"),
            MenuItem.Open("language", host => host.Push(Languages()), () => Strings.NameForCode(Strings.CurrentLanguage), "desc_language")
        }, rowsAboveCenter: 4);

        public static MenuScreen Delays() => new(new[]
        {
            MenuItem.Delay("pick_hover_delay", () => Config.Current.PickHoverDelay, digit => Config.editDelay(ref Config.Current.PickHoverDelay, digit),
                "desc_pick_hover_delay", "desc_default_10000"),
            MenuItem.Delay("pick_lock_delay_start", () => Config.Current.PickLockDelayStart, digit => Config.editDelay(ref Config.Current.PickLockDelayStart, digit),
                "desc_pick_lock_delay_start", "desc_default_999999999"),
            MenuItem.Delay("pick_lock_delay_end", () => Config.Current.PickLockDelayEnd, digit => Config.editDelay(ref Config.Current.PickLockDelayEnd, digit),
                "desc_pick_lock_delay_end", "desc_lock_end_warning"),
            MenuItem.Delay("ban_hover_delay", () => Config.Current.BanHoverDelay, digit => Config.editDelay(ref Config.Current.BanHoverDelay, digit),
                "desc_ban_hover_delay", "desc_default_1500"),
            MenuItem.Delay("ban_lock_delay_start", () => Config.Current.BanLockDelayStart, digit => Config.editDelay(ref Config.Current.BanLockDelayStart, digit),
                "desc_ban_lock_delay_start", "desc_default_999999999"),
            MenuItem.Delay("ban_lock_delay_end", () => Config.Current.BanLockDelayEnd, digit => Config.editDelay(ref Config.Current.BanLockDelayEnd, digit),
                "desc_ban_lock_delay_end", "desc_default_1000"),
            MenuItem.Delay("max_queue_time", () => Config.Current.MaxQueueTime, digit => Config.editDelay(ref Config.Current.MaxQueueTime, digit),
                "desc_max_queue_time", "desc_default_300000"),
            MenuItem.Delay("chat_messages_delay", () => Config.Current.ChatMessagesDelay, digit => Config.editDelay(ref Config.Current.ChatMessagesDelay, digit),
                "desc_chat_messages_delay", "desc_default_100")
        }, rowsAboveCenter: 3);

        public static MenuScreen Languages() => new(Strings.AvailableLanguages
            .Select(language => MenuItem.Choice(language.Name, () => Strings.CurrentLanguage == language.Code, host =>
            {
                Config.selectLanguage(language.Code);
                host.Back();
            }))
            .ToArray(), rowsAboveCenter: 2);

        /// <summary>The two summoner spells of a pick.</summary>
        public static MenuScreen Spells(ChampionPick pick, Role role)
        {
            bool isJungle = role == Role.Jungle;
            string[] description = isJungle ? new[] { "desc_spells_swap", "desc_jungle_smite" } : new[] { "desc_spells_swap" };
            return new(new[]
            {
                MenuItem.Open("select_summoner_spell_1", host => Pickers.Spells(pick.Spell1, pick.Spell2, isJungle).Open(host), () => pick.Spell1.Name, description),
                MenuItem.Open("select_summoner_spell_2", host => Pickers.Spells(pick.Spell2, pick.Spell1, isJungle).Open(host), () => pick.Spell2.Name, description)
            }, rowsAboveCenter: 2);
        }

        public static MenuScreen Arena() => new(new[]
        {
            MenuItem.Toggle("enable_bravery", () => Config.Current.Bravery, () => Config.toggle(ref Config.Current.Bravery),
                "desc_enable_bravery_1", "desc_enable_bravery_2"),
            MenuItem.Toggle("ban_crowd_favourite", () => Config.Current.BanCrowdFavourite, () => Config.toggle(ref Config.Current.BanCrowdFavourite),
                "desc_ban_crowd_favourite_1", "desc_ban_crowd_favourite_2"),
            MenuItem.Open("crowd_favourite_1st", host => Pickers.Champions(Config.Current.CrowdFavourites[0]).Open(host), () => Config.Current.CrowdFavourites[0].Name,
                "desc_crowd_favourite_1st", "desc_picked_over_bravery"),
            MenuItem.Open("crowd_favourite_2nd", host => Pickers.Champions(Config.Current.CrowdFavourites[1]).Open(host), () => Config.Current.CrowdFavourites[1].Name,
                "desc_crowd_favourite_2nd", "desc_picked_over_bravery"),
            MenuItem.Open("crowd_favourite_3rd", host => Pickers.Champions(Config.Current.CrowdFavourites[2]).Open(host), () => Config.Current.CrowdFavourites[2].Name,
                "desc_crowd_favourite_3rd", "desc_picked_over_bravery"),
            MenuItem.Open("crowd_favourite_4th", host => Pickers.Champions(Config.Current.CrowdFavourites[3]).Open(host), () => Config.Current.CrowdFavourites[3].Name,
                "desc_crowd_favourite_4th", "desc_picked_over_bravery"),
            MenuItem.Open("crowd_favourite_5th", host => Pickers.Champions(Config.Current.CrowdFavourites[4]).Open(host), () => Config.Current.CrowdFavourites[4].Name,
                "desc_crowd_favourite_5th", "desc_picked_over_bravery")
        }, rowsAboveCenter: 4);
    }
}
