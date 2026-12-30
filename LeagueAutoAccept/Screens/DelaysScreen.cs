namespace LeagueAutoAccept.Screens
{
    internal sealed class DelaysScreen : MenuScreen
    {
        public DelaysScreen()
            : base(new MenuHandler(
                new MenuItem("accept_delay", "desc_accept_delay", "desc_accept_delay_warning"),
                new MenuItem("pick_hover_delay", "desc_pick_hover_delay", "desc_default_10"),
                new MenuItem("pick_lock_delay_start", "desc_pick_lock_delay_start", "desc_default_999999"),
                new MenuItem("pick_lock_delay_end", "desc_pick_lock_delay_end", "desc_lock_end_warning"),
                new MenuItem("ban_hover_delay", "desc_ban_hover_delay", "desc_default_2"),
                new MenuItem("ban_lock_delay_start", "desc_ban_lock_delay_start", "desc_default_999999"),
                new MenuItem("ban_lock_delay_end", "desc_ban_lock_delay_end", "desc_default_1"),
                new MenuItem("max_queue_time", "desc_max_queue_time", "desc_default_300"),
                new MenuItem("chat_messages_delay", "desc_chat_messages_delay", "desc_default_1"))
            {
                RowsAboveCenter = 3,
                KeysExplanationPanel = ["keys_decrease_increase", "keys_go_back"]
            })
        {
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

        private static ref int SettingFor(string id)
        {
            switch (id)
            {
                case "accept_delay":
                    return ref Settings.Current.AcceptDelaySeconds;
                case "pick_hover_delay":
                    return ref Settings.Current.PickHoverDelaySeconds;
                case "pick_lock_delay_start":
                    return ref Settings.Current.PickLockDelayStartSeconds;
                case "pick_lock_delay_end":
                    return ref Settings.Current.PickLockDelayEndSeconds;
                case "ban_hover_delay":
                    return ref Settings.Current.BanHoverDelaySeconds;
                case "ban_lock_delay_start":
                    return ref Settings.Current.BanLockDelayStartSeconds;
                case "ban_lock_delay_end":
                    return ref Settings.Current.BanLockDelayEndSeconds;
                case "max_queue_time":
                    return ref Settings.Current.MaxQueueTimeSeconds;
                case "chat_messages_delay":
                    return ref Settings.Current.ChatMessagesDelaySeconds;
                default:
                    throw UnknownItem(id);
            }
        }
    }
}
