using LeagueAutoAccept.Settings;
using LeagueAutoAccept.Terminal;

namespace LeagueAutoAccept.Screens
{
    internal sealed class SettingsScreen : MenuScreen
    {
        private readonly Settings.Settings _Settings;

        public SettingsScreen(Settings.Settings settings)
        {
            this._Settings = settings;
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            Menu.RowsAboveCenter = 4;

            Menu.Add(new MenuItem("save_settings_config", "desc_save_settings_1", "desc_save_settings_2"));
            Menu.Add(new MenuItem("preload_data", "desc_preload_data_1", "desc_preload_data_2"));
            Menu.Add(new MenuItem("disable_update_check", "desc_disable_update_check"));
            Menu.Add(new MenuItem("auto_trade_pick_order", "desc_auto_trade_pick_order"));
            Menu.Add(new MenuItem("auto_restart_queue", "desc_auto_restart_queue_1", "desc_auto_restart_queue_2"));
            Menu.Add(new MenuItem("cancel_queue_after_dodge", "desc_cancel_queue_dodge"));
            Menu.Add(new MenuItem("delay_settings", "desc_delay_settings"));
            Menu.Add(new MenuItem("language", "desc_language"));
        }

        protected override void UpdateItems()
        {
            Menu.ShowYesNo("save_settings_config", SettingsStore.saveSettings);
            Menu.ShowYesNo("preload_data", _Settings.PreloadData.Value);
            Menu.ShowYesNo("disable_update_check", _Settings.DisableUpdateCheck.Value);
            Menu.ShowYesNo("auto_trade_pick_order", _Settings.AutoPickOrderTrade.Value);
            Menu.ShowYesNo("auto_restart_queue", _Settings.AutoRestartQueue.Value);
            Menu.ShowYesNo("cancel_queue_after_dodge", _Settings.CancelQueueAfterDodge.Value);
            Menu.ShowChoice("language", Strings.NameForCode(Strings.CurrentLanguage));
        }

        public override void OnEnter(MenuItem item, ScreenHost host)
        {
            switch (item.Id)
            {
                case "save_settings_config":
                    SettingsStore.toggleSaveSettings();
                    break;
                case "preload_data":
                    SettingsStore.toggle(_Settings.PreloadData);
                    break;
                case "disable_update_check":
                    SettingsStore.toggle(_Settings.DisableUpdateCheck);
                    break;
                case "auto_trade_pick_order":
                    SettingsStore.toggle(_Settings.AutoPickOrderTrade);
                    break;
                case "auto_restart_queue":
                    SettingsStore.toggle(_Settings.AutoRestartQueue);
                    break;
                case "cancel_queue_after_dodge":
                    SettingsStore.toggle(_Settings.CancelQueueAfterDodge);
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
