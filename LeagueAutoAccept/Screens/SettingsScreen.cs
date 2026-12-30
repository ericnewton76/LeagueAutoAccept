using LeagueAutoAccept.Terminal;

namespace LeagueAutoAccept.Screens
{
    internal sealed class SettingsScreen : MenuScreen
    {
        private readonly SettingsData _Settings;

        public SettingsScreen(SettingsData settings)
        {
            this._Settings = settings;
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            Menu.RowsAboveCenter = 4;

            Menu.Add(new MenuItem("save_settings_config", "desc_save_settings_1", "desc_save_settings_2"));
            Menu.Add(new MenuItem("preload_data", "desc_preload_data_1", "desc_preload_data_2"));
            Menu.Add(new MenuItem("instalock_pick", "desc_instalock_pick_1", "desc_bypass_lock_delay"));
            Menu.Add(new MenuItem("instalock_ban", "desc_instalock_ban_1", "desc_bypass_lock_delay"));
            Menu.Add(new MenuItem("disable_update_check", "desc_disable_update_check"));
            Menu.Add(new MenuItem("auto_trade_pick_order", "desc_auto_trade_pick_order"));
            Menu.Add(new MenuItem("instant_hover_pick", "desc_instant_hover_1", "desc_instant_hover_2"));
            Menu.Add(new MenuItem("auto_restart_queue", "desc_auto_restart_queue_1", "desc_auto_restart_queue_2"));
            Menu.Add(new MenuItem("cancel_queue_after_dodge", "desc_cancel_queue_dodge"));
            Menu.Add(new MenuItem("delay_settings", "desc_delay_settings"));
            Menu.Add(new MenuItem("language", "desc_language"));
        }

        protected override void UpdateItems()
        {
            Menu.ShowYesNo("save_settings_config", Settings.saveSettings);
            Menu.ShowYesNo("preload_data", _Settings.PreloadData.Value);
            Menu.ShowYesNo("instalock_pick", _Settings.InstaLock.Value);
            Menu.ShowYesNo("instalock_ban", _Settings.InstaBan.Value);
            Menu.ShowYesNo("disable_update_check", _Settings.DisableUpdateCheck.Value);
            Menu.ShowYesNo("auto_trade_pick_order", _Settings.AutoPickOrderTrade.Value);
            Menu.ShowYesNo("instant_hover_pick", _Settings.InstantHover.Value);
            Menu.ShowYesNo("auto_restart_queue", _Settings.AutoRestartQueue.Value);
            Menu.ShowYesNo("cancel_queue_after_dodge", _Settings.CancelQueueAfterDodge.Value);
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
                    Settings.toggle(_Settings.PreloadData);
                    break;
                case "instalock_pick":
                    Settings.toggle(_Settings.InstaLock);
                    break;
                case "instalock_ban":
                    Settings.toggle(_Settings.InstaBan);
                    break;
                case "disable_update_check":
                    Settings.toggle(_Settings.DisableUpdateCheck);
                    break;
                case "auto_trade_pick_order":
                    Settings.toggle(_Settings.AutoPickOrderTrade);
                    break;
                case "instant_hover_pick":
                    Settings.toggle(_Settings.InstantHover);
                    break;
                case "auto_restart_queue":
                    Settings.toggle(_Settings.AutoRestartQueue);
                    break;
                case "cancel_queue_after_dodge":
                    Settings.toggle(_Settings.CancelQueueAfterDodge);
                    break;
                case "delay_settings":
                    host.Push(new DelaysScreen(_Settings));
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
