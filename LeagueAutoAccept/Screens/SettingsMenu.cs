using LeagueAutoAccept.Terminal;

namespace LeagueAutoAccept.Screens
{
    internal sealed class SettingsMenu : MenuHandler
    {
        public override Menu CreateMenu() => new()
        {
            RowsAboveCenter = 4,
            Items = new[]
            {
                MenuItem.Toggle("save_settings_config", Settings.saveSettings, "desc_save_settings_1", "desc_save_settings_2"),
                MenuItem.Toggle("preload_data", Settings.Current.PreloadData, "desc_preload_data_1", "desc_preload_data_2"),
                MenuItem.Toggle("instalock_pick", Settings.Current.InstaLock, "desc_instalock_pick_1", "desc_bypass_lock_delay"),
                MenuItem.Toggle("instalock_ban", Settings.Current.InstaBan, "desc_instalock_ban_1", "desc_bypass_lock_delay"),
                MenuItem.Toggle("disable_update_check", Settings.Current.DisableUpdateCheck, "desc_disable_update_check"),
                MenuItem.Toggle("auto_trade_pick_order", Settings.Current.AutoPickOrderTrade, "desc_auto_trade_pick_order"),
                MenuItem.Toggle("instant_hover_pick", Settings.Current.InstantHover, "desc_instant_hover_1", "desc_instant_hover_2"),
                MenuItem.Toggle("auto_restart_queue", Settings.Current.AutoRestartQueue, "desc_auto_restart_queue_1", "desc_auto_restart_queue_2"),
                MenuItem.Toggle("cancel_queue_after_dodge", Settings.Current.CancelQueueAfterDodge, "desc_cancel_queue_dodge"),
                MenuItem.Open("delay_settings", "desc_delay_settings"),
                MenuItem.OpenWithValue("language", Strings.NameForCode(Strings.CurrentLanguage), "desc_language")
            }
        };

        public override void OnEnter(MenuItem item, ScreenHost host)
        {
            switch (item.Id)
            {
                case "save_settings_config":
                    Settings.toggleSaveSettings();
                    break;
                case "preload_data":
                    Settings.toggleAndKeep(ref Settings.Current.PreloadData);
                    break;
                case "instalock_pick":
                    Settings.toggle(ref Settings.Current.InstaLock);
                    break;
                case "instalock_ban":
                    Settings.toggle(ref Settings.Current.InstaBan);
                    break;
                case "disable_update_check":
                    Settings.toggleAndKeep(ref Settings.Current.DisableUpdateCheck);
                    break;
                case "auto_trade_pick_order":
                    Settings.toggle(ref Settings.Current.AutoPickOrderTrade);
                    break;
                case "instant_hover_pick":
                    Settings.toggle(ref Settings.Current.InstantHover);
                    break;
                case "auto_restart_queue":
                    Settings.toggle(ref Settings.Current.AutoRestartQueue);
                    break;
                case "cancel_queue_after_dodge":
                    Settings.toggle(ref Settings.Current.CancelQueueAfterDodge);
                    break;
                case "delay_settings":
                    host.Push(Menus.Delays());
                    break;
                case "language":
                    host.Push(Menus.Languages());
                    break;
                default:
                    throw UnknownItem(item.Id);
            }
        }
    }
}
