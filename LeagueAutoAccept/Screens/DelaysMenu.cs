namespace LeagueAutoAccept.Screens
{
    internal sealed class DelaysMenu : MenuHandler
    {
        public override Menu CreateMenu() => new()
        {
            RowsAboveCenter = 3,
            Items = new[]
            {
                Delay("accept_delay", "desc_accept_delay", "desc_accept_delay_warning"),
                Delay("pick_hover_delay", "desc_pick_hover_delay", "desc_default_10000"),
                Delay("pick_lock_delay_start", "desc_pick_lock_delay_start", "desc_default_999999999"),
                Delay("pick_lock_delay_end", "desc_pick_lock_delay_end", "desc_lock_end_warning"),
                Delay("ban_hover_delay", "desc_ban_hover_delay", "desc_default_1500"),
                Delay("ban_lock_delay_start", "desc_ban_lock_delay_start", "desc_default_999999999"),
                Delay("ban_lock_delay_end", "desc_ban_lock_delay_end", "desc_default_1000"),
                Delay("max_queue_time", "desc_max_queue_time", "desc_default_300000"),
                Delay("chat_messages_delay", "desc_chat_messages_delay", "desc_default_100")
            }
        };

        public override void OnDigit(MenuItem item, int digit) => Settings.editDelay(ref SettingFor(item.Id), digit, MaxFor(item.Id));

        public override void OnStep(MenuItem item, int step) => Settings.stepDelay(ref SettingFor(item.Id), step, MaxFor(item.Id));

        private static MenuItem Delay(string id, params string[] descriptionKeys)
        {
            return MenuItem.Delay(id, SettingFor(id), [.. descriptionKeys, "desc_delay_keys"]);
        }

        private static int MaxFor(string id) => id == "accept_delay" ? SettingsData.MaxAcceptDelay : SettingsData.MaxDelay;

        private static ref int SettingFor(string id)
        {
            switch (id)
            {
                case "accept_delay":
                    return ref Settings.Current.AcceptDelay;
                case "pick_hover_delay":
                    return ref Settings.Current.PickHoverDelay;
                case "pick_lock_delay_start":
                    return ref Settings.Current.PickLockDelayStart;
                case "pick_lock_delay_end":
                    return ref Settings.Current.PickLockDelayEnd;
                case "ban_hover_delay":
                    return ref Settings.Current.BanHoverDelay;
                case "ban_lock_delay_start":
                    return ref Settings.Current.BanLockDelayStart;
                case "ban_lock_delay_end":
                    return ref Settings.Current.BanLockDelayEnd;
                case "max_queue_time":
                    return ref Settings.Current.MaxQueueTime;
                case "chat_messages_delay":
                    return ref Settings.Current.ChatMessagesDelay;
                default:
                    throw UnknownItem(id);
            }
        }
    }
}
