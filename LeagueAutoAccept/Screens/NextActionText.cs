using System;
using LeagueAutoAccept.GameModes;

namespace LeagueAutoAccept.Screens
{
    /// <summary>Tells the user what the app does next in League.</summary>
    internal static class NextActionText
    {
        /// <param name="width">If the text is longer than this, the champion is cut, so that the time stays readable.</param>
        public static string For(NextAction action, int width)
        {
            string champion = ChampionOf(action);
            string text = Format(action, champion);
            int excess = text.Length - width;
            return excess > 0 && excess < champion.Length - 1
                ? Format(action, champion.Substring(0, champion.Length - excess - 1) + "~")
                : text;
        }

        private static string Format(NextAction action, string champion)
        {
            string text = string.Format(Strings.Get(KeyFor(action.Kind)), champion);
            // Rounded up, so that it only reaches 0 when it happens
            long seconds = ((action.MillisecondsLeft ?? 0) + 999) / 1000;
            return seconds > 0 ? string.Format(Strings.Get("next_in_seconds"), text, seconds) : text;
        }

        private static string ChampionOf(NextAction action)
        {
            if (action.ChampionId > 0)
            {
                return action.ChampionName ?? Strings.Get("next_unknown_champion");
            }
            return Strings.Get(action.ChampionId == NextAction.Bravery ? "next_bravery" : "next_no_one");
        }

        private static string KeyFor(NextActionKind kind) => kind switch
        {
            NextActionKind.Accept => "next_accept",
            NextActionKind.HoverPick => "next_hover_pick",
            NextActionKind.LockPick => "next_lock_pick",
            NextActionKind.PickOnTurn => "next_pick_on_turn",
            NextActionKind.HoverBan => "next_hover_ban",
            NextActionKind.LockBan => "next_lock_ban",
            NextActionKind.BanOnTurn => "next_ban_on_turn",
            NextActionKind.PlayerPicks => "next_player_picks",
            NextActionKind.PlayerBans => "next_player_bans",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
        };
    }
}
