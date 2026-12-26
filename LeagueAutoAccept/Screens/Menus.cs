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
            MenuItem.Toggle("preload_data", () => Config.preloadData, () => Config.toggleAndKeep(ref Config.preloadData),
                "desc_preload_data_1", "desc_preload_data_2"),
            MenuItem.Toggle("instalock_pick", () => Config.instaLock, () => Config.toggle(ref Config.instaLock),
                "desc_instalock_pick_1", "desc_bypass_lock_delay"),
            MenuItem.Toggle("instalock_ban", () => Config.instaBan, () => Config.toggle(ref Config.instaBan),
                "desc_instalock_ban_1", "desc_bypass_lock_delay"),
            MenuItem.Toggle("disable_update_check", () => Config.disableUpdateCheck, () => Config.toggleAndKeep(ref Config.disableUpdateCheck),
                "desc_disable_update_check"),
            MenuItem.Toggle("auto_trade_pick_order", () => Config.autoPickOrderTrade, () => Config.toggle(ref Config.autoPickOrderTrade),
                "desc_auto_trade_pick_order"),
            MenuItem.Toggle("instant_hover_pick", () => Config.instantHover, () => Config.toggle(ref Config.instantHover),
                "desc_instant_hover_1", "desc_instant_hover_2"),
            MenuItem.Toggle("auto_restart_queue", () => Config.autoRestartQueue, () => Config.toggle(ref Config.autoRestartQueue),
                "desc_auto_restart_queue_1", "desc_auto_restart_queue_2"),
            MenuItem.Toggle("cancel_queue_after_dodge", () => Config.cancelQueueAfterDodge, () => Config.toggle(ref Config.cancelQueueAfterDodge),
                "desc_cancel_queue_dodge"),
            MenuItem.Open("delay_settings", host => host.Push(Delays()), null, "desc_delay_settings"),
            MenuItem.Open("language", host => host.Push(Languages()), () => Strings.NameForCode(Config.currentLanguage), "desc_language")
        }, rowsAboveCenter: 4);

        public static MenuScreen Delays() => new(new[]
        {
            MenuItem.Delay("pick_hover_delay", () => Config.pickStartHoverDelay, digit => Config.editDelay(ref Config.pickStartHoverDelay, digit),
                "desc_pick_hover_delay", "desc_default_10000"),
            MenuItem.Delay("pick_lock_delay_start", () => Config.pickStartlockDelay, digit => Config.editDelay(ref Config.pickStartlockDelay, digit),
                "desc_pick_lock_delay_start", "desc_default_999999999"),
            MenuItem.Delay("pick_lock_delay_end", () => Config.pickEndlockDelay, digit => Config.editDelay(ref Config.pickEndlockDelay, digit),
                "desc_pick_lock_delay_end", "desc_lock_end_warning"),
            MenuItem.Delay("ban_hover_delay", () => Config.banStartHoverDelay, digit => Config.editDelay(ref Config.banStartHoverDelay, digit),
                "desc_ban_hover_delay", "desc_default_1500"),
            MenuItem.Delay("ban_lock_delay_start", () => Config.banStartlockDelay, digit => Config.editDelay(ref Config.banStartlockDelay, digit),
                "desc_ban_lock_delay_start", "desc_default_999999999"),
            MenuItem.Delay("ban_lock_delay_end", () => Config.banEndlockDelay, digit => Config.editDelay(ref Config.banEndlockDelay, digit),
                "desc_ban_lock_delay_end", "desc_default_1000"),
            MenuItem.Delay("max_queue_time", () => Config.queueMaxTime, digit => Config.editDelay(ref Config.queueMaxTime, digit),
                "desc_max_queue_time", "desc_default_300000"),
            MenuItem.Delay("chat_messages_delay", () => Config.chatMessagesDelay, digit => Config.editDelay(ref Config.chatMessagesDelay, digit),
                "desc_chat_messages_delay", "desc_default_100")
        }, rowsAboveCenter: 3);

        public static MenuScreen Languages() => new(Strings.AvailableLanguages
            .Select(language => MenuItem.Choice(language.Name, () => Config.currentLanguage == language.Code, host =>
            {
                Config.selectLanguage(language.Code);
                host.Back();
            }))
            .ToArray(), rowsAboveCenter: 2);

        public static MenuScreen Arena() => new(new[]
        {
            MenuItem.Toggle("enable_bravery", () => Config.bravery, () => Config.toggle(ref Config.bravery),
                "desc_enable_bravery_1", "desc_enable_bravery_2"),
            MenuItem.Toggle("ban_crowd_favourite", () => Config.banCrowdFavourite, () => Config.toggle(ref Config.banCrowdFavourite),
                "desc_ban_crowd_favourite_1", "desc_ban_crowd_favourite_2"),
            MenuItem.Open("crowd_favourite_1st", host => Pickers.Champions(Config.crowdFavouraiteChamp1).Open(host), () => Config.crowdFavouraiteChamp1[0],
                "desc_crowd_favourite_1st", "desc_picked_over_bravery"),
            MenuItem.Open("crowd_favourite_2nd", host => Pickers.Champions(Config.crowdFavouraiteChamp2).Open(host), () => Config.crowdFavouraiteChamp2[0],
                "desc_crowd_favourite_2nd", "desc_picked_over_bravery"),
            MenuItem.Open("crowd_favourite_3rd", host => Pickers.Champions(Config.crowdFavouraiteChamp3).Open(host), () => Config.crowdFavouraiteChamp3[0],
                "desc_crowd_favourite_3rd", "desc_picked_over_bravery"),
            MenuItem.Open("crowd_favourite_4th", host => Pickers.Champions(Config.crowdFavouraiteChamp4).Open(host), () => Config.crowdFavouraiteChamp4[0],
                "desc_crowd_favourite_4th", "desc_picked_over_bravery"),
            MenuItem.Open("crowd_favourite_5th", host => Pickers.Champions(Config.crowdFavouraiteChamp5).Open(host), () => Config.crowdFavouraiteChamp5[0],
                "desc_crowd_favourite_5th", "desc_picked_over_bravery")
        }, rowsAboveCenter: 4);
    }
}
