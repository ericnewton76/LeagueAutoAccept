using LeagueAutoAccept.Settings;

namespace LeagueAutoAccept.Screens
{
    internal sealed class DelaysScreen : MenuScreen
    {
        private readonly Settings.Settings settings;

        public DelaysScreen(Settings.Settings settings)
        {
            this.settings = settings;
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            Menu.RowsAboveCenter = 3;
            Menu.KeysExplanationPanel = ["keys_decrease_increase", "keys_go_back"];

            Menu.Add(new MenuItem("accept_delay", "desc_accept_delay", "desc_accept_delay_warning"));
            Menu.Add(new MenuItem("pick_hover_delay", "desc_pick_hover_delay", "desc_instant_hover"));
            Menu.Add(new MenuItem("pick_lock_delay_start", "desc_pick_lock_delay_start", "desc_instant_lock"));
            Menu.Add(new MenuItem("pick_lock_delay_end", "desc_pick_lock_delay_end", "desc_lock_end_warning"));
            Menu.Add(new MenuItem("ban_hover_delay", "desc_ban_hover_delay", "desc_default_2"));
            Menu.Add(new MenuItem("ban_lock_delay_start", "desc_ban_lock_delay_start", "desc_instant_lock"));
            Menu.Add(new MenuItem("ban_lock_delay_end", "desc_ban_lock_delay_end", "desc_default_1"));
            Menu.Add(new MenuItem("max_queue_time", "desc_max_queue_time", "desc_default_300"));
            Menu.Add(new MenuItem("chat_messages_delay", "desc_chat_messages_delay", "desc_default_1"));
        }

        protected override void UpdateItems()
        {
            foreach (MenuItem item in Menu.Items)
            {
                Menu.ShowDelay(item.Id, SettingFor(item.Id));
            }
        }

        public override void OnDigit(MenuItem item, int digit)
        {
            SettingFor(item.Id).TypeDigit(digit);
            SettingsStore.saveIfEnabled();
        }

        public override void OnCharacter(MenuItem item, char character)
        {
            SettingFor(item.Id).ChooseByKey(character);
            SettingsStore.saveIfEnabled();
        }

        public override void OnBackspace(MenuItem item)
        {
            SettingFor(item.Id).RemoveDigit();
            SettingsStore.saveIfEnabled();
        }

        public override void OnDecrease(MenuItem item)
        {
            SettingFor(item.Id).Decrease();
            SettingsStore.saveIfEnabled();
        }

        public override void OnIncrease(MenuItem item)
        {
            SettingFor(item.Id).Increase();
            SettingsStore.saveIfEnabled();
        }

        private IntSetting SettingFor(string id)
        {
            switch (id)
            {
                case "accept_delay":
                    return settings.AcceptDelaySeconds;
                case "pick_hover_delay":
                    return settings.PickHoverDelaySeconds;
                case "pick_lock_delay_start":
                    return settings.PickLockDelayStartSeconds;
                case "pick_lock_delay_end":
                    return settings.PickLockDelayEndSeconds;
                case "ban_hover_delay":
                    return settings.BanHoverDelaySeconds;
                case "ban_lock_delay_start":
                    return settings.BanLockDelayStartSeconds;
                case "ban_lock_delay_end":
                    return settings.BanLockDelayEndSeconds;
                case "max_queue_time":
                    return settings.MaxQueueTimeSeconds;
                case "chat_messages_delay":
                    return settings.ChatMessagesDelaySeconds;
                default:
                    throw UnknownItem(id);
            }
        }
    }
}
