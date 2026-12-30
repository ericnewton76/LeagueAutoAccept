namespace LeagueAutoAccept.Screens
{
    internal sealed class DelaysScreen : MenuScreen
    {
        private readonly SettingsData settings;

        public DelaysScreen(SettingsData settings)
        {
            this.settings = settings;
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            Menu.RowsAboveCenter = 3;
            Menu.KeysExplanationPanel = ["keys_decrease_increase", "keys_go_back"];

            Menu.Add(new MenuItem("accept_delay", "desc_accept_delay", "desc_accept_delay_warning"));
            Menu.Add(new MenuItem("pick_hover_delay", "desc_pick_hover_delay", "desc_default_10"));
            Menu.Add(new MenuItem("pick_lock_delay_start", "desc_pick_lock_delay_start", "desc_default_999999"));
            Menu.Add(new MenuItem("pick_lock_delay_end", "desc_pick_lock_delay_end", "desc_lock_end_warning"));
            Menu.Add(new MenuItem("ban_hover_delay", "desc_ban_hover_delay", "desc_default_2"));
            Menu.Add(new MenuItem("ban_lock_delay_start", "desc_ban_lock_delay_start", "desc_default_999999"));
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

        public override void OnDigit(MenuItem item, int digit) => Settings.editDelay(ref SettingFor(item.Id), digit, MaxFor(item.Id));

        public override void OnStep(MenuItem item, int step) => Settings.stepDelay(ref SettingFor(item.Id), step, MaxFor(item.Id));

        private static int MaxFor(string id) => id == "accept_delay" ? SettingsData.MaxAcceptDelaySeconds : SettingsData.MaxDelaySeconds;

        private ref int SettingFor(string id)
        {
            switch (id)
            {
                case "accept_delay":
                    return ref settings.AcceptDelaySeconds;
                case "pick_hover_delay":
                    return ref settings.PickHoverDelaySeconds;
                case "pick_lock_delay_start":
                    return ref settings.PickLockDelayStartSeconds;
                case "pick_lock_delay_end":
                    return ref settings.PickLockDelayEndSeconds;
                case "ban_hover_delay":
                    return ref settings.BanHoverDelaySeconds;
                case "ban_lock_delay_start":
                    return ref settings.BanLockDelayStartSeconds;
                case "ban_lock_delay_end":
                    return ref settings.BanLockDelayEndSeconds;
                case "max_queue_time":
                    return ref settings.MaxQueueTimeSeconds;
                case "chat_messages_delay":
                    return ref settings.ChatMessagesDelaySeconds;
                default:
                    throw UnknownItem(id);
            }
        }
    }
}
