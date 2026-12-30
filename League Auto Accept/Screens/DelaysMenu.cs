namespace League_Auto_Accept.Screens
{
    internal sealed class DelaysMenu : MenuHandler
    {
        public override Menu CreateMenu() => new()
        {
            RowsAboveCenter = 3,
            Items = new[]
            {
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

        public override void OnDigit(MenuItem item, int digit) => Settings.editDelay(ref SettingFor(item.Id), digit);

        private static MenuItem Delay(string id, params string[] descriptionKeys)
        {
            return MenuItem.Delay(id, SettingFor(id), descriptionKeys);
        }

        private static ref int SettingFor(string id)
        {
            switch (id)
            {
                case "pick_hover_delay":
                    return ref Settings.pickStartHoverDelay;
                case "pick_lock_delay_start":
                    return ref Settings.pickStartlockDelay;
                case "pick_lock_delay_end":
                    return ref Settings.pickEndlockDelay;
                case "ban_hover_delay":
                    return ref Settings.banStartHoverDelay;
                case "ban_lock_delay_start":
                    return ref Settings.banStartlockDelay;
                case "ban_lock_delay_end":
                    return ref Settings.banEndlockDelay;
                case "max_queue_time":
                    return ref Settings.queueMaxTime;
                case "chat_messages_delay":
                    return ref Settings.chatMessagesDelay;
                default:
                    throw UnknownItem(id);
            }
        }
    }
}
