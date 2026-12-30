using LeagueAutoAccept.Terminal;

namespace LeagueAutoAccept.Screens
{
    internal sealed class SettingsScreen : MenuScreen
    {
        public SettingsScreen()
            : base(new MenuHandler(
                new MenuItem("save_settings_config", "desc_save_settings_1", "desc_save_settings_2"),
                new MenuItem("preload_data", "desc_preload_data_1", "desc_preload_data_2"),
                new MenuItem("instalock_pick", "desc_instalock_pick_1", "desc_bypass_lock_delay"),
                new MenuItem("instalock_ban", "desc_instalock_ban_1", "desc_bypass_lock_delay"),
                new MenuItem("disable_update_check", "desc_disable_update_check"),
                new MenuItem("auto_trade_pick_order", "desc_auto_trade_pick_order"),
                new MenuItem("instant_hover_pick", "desc_instant_hover_1", "desc_instant_hover_2"),
                new MenuItem("auto_restart_queue", "desc_auto_restart_queue_1", "desc_auto_restart_queue_2"),
                new MenuItem("cancel_queue_after_dodge", "desc_cancel_queue_dodge"),
                new MenuItem("delay_settings", "desc_delay_settings"),
                new MenuItem("language", "desc_language"))
            {
                RowsAboveCenter = 4
            })
        {
        }

        protected override void UpdateItems()
        {
            Menu.ShowYesNo("save_settings_config", Settings.saveSettings);
            Menu.ShowYesNo("preload_data", Settings.Current.PreloadData);
            Menu.ShowYesNo("instalock_pick", Settings.Current.InstaLock);
            Menu.ShowYesNo("instalock_ban", Settings.Current.InstaBan);
            Menu.ShowYesNo("disable_update_check", Settings.Current.DisableUpdateCheck);
            Menu.ShowYesNo("auto_trade_pick_order", Settings.Current.AutoPickOrderTrade);
            Menu.ShowYesNo("instant_hover_pick", Settings.Current.InstantHover);
            Menu.ShowYesNo("auto_restart_queue", Settings.Current.AutoRestartQueue);
            Menu.ShowYesNo("cancel_queue_after_dodge", Settings.Current.CancelQueueAfterDodge);
            Menu.ShowChoice("language", Strings.NameForCode(Strings.CurrentLanguage));
        }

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
                    host.Push(new DelaysScreen());
                    break;
                case "language":
                    host.Push(new LanguagesScreen());
                    break;
                default:
                    throw UnknownItem(item.Id);
            }
        }
    }
}
