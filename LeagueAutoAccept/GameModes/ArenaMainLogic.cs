using System;
using System.Collections.Generic;
using System.Linq;
using LeagueAutoAccept.LCU;
using LeagueAutoAccept.LCU.Types;
using LeagueAutoAccept.Settings;

namespace LeagueAutoAccept.GameModes
{
    /// <summary>
    /// A champ select of Arena, with crowd favourites and bravery. It has no runes, and its spells are fixed.
    /// </summary>
    internal sealed class ArenaMainLogic : MainLogicBase
    {
        public const int QueueId = 1700;
        // Lobbies of 16 players
        public const int LargeLobbyQueueId = 1710;

        private int[] crowdFavourites = Array.Empty<int>();

        public ArenaMainLogic(ILeagueClient league, Action<int> sleep)
            : base(league, sleep)
        {
        }

        /// <summary>Never, because there is more to choose from than the picks of the role.</summary>
        protected override bool isPickLeftToPlayer() => false;

        protected override void handleChampSelectActions(LolChampSelectSessionV1 currentChampSelect, IReadOnlyList<ChampionPick> picks, IReadOnlyList<Choice> bans)
        {
            // Might be less than 5 champs if the player doesn't own that many champs
            var response = league.GetArenaCrowdFavourites();
            if (response.IsSuccess && response.Value.Length > 0)
            {
                crowdFavourites = response.Value;
            }
            base.handleChampSelectActions(currentChampSelect, picks, bans);
        }

        protected override void handlePickAction(int actId, int championId, bool ActIsInProgress, LolChampSelectSessionV1 currentChampSelect, IReadOnlyList<ChampionPick> picks)
        {
            // With bravery on, it is locked in again for as long as League still waits for the pick
            if (ActIsInProgress && SettingsStore.Current.Bravery.Value && champState == ChampState.Picked)
            {
                champState = ChampState.NotLocked;
            }
            base.handlePickAction(actId, championId, ActIsInProgress, currentChampSelect, picks);
        }

        private IEnumerable<int> usableFavourites => SettingsStore.Current.CrowdFavourites.Select(choice => ParseId(choice.Id)).Where(crowdFavourites.Contains);

        protected override int lastResort => SettingsStore.Current.Bravery.Value ? NextAction.Bravery : 0;

        protected override int nextPick(LolChampSelectSessionV1 currentChampSelect, IReadOnlyList<ChampionPick> picks)
        {
            int favourite = usableFavourites.FirstOrDefault();
            return favourite != 0 ? favourite : base.nextPick(currentChampSelect, picks);
        }

        /// <summary>Hovers the first favourite of the user that is a crowd favourite, or else a pick of the role.</summary>
        protected override int hoverPick(int actId, int championId, LolChampSelectSessionV1 currentChampSelect, IReadOnlyList<ChampionPick> picks)
        {
            foreach (int favourite in usableFavourites)
            {
                hoverChampion(actId, favourite, "pick");
                if (champState == ChampState.NotLocked)
                {
                    return favourite;
                }
            }
            return championId == NextAction.Bravery ? championId : base.hoverPick(actId, championId, currentChampSelect, picks);
        }

        protected override int hoverLastResort(int actId, int championId)
        {
            if (SettingsStore.Current.Bravery.Value)
            {
                hoverChampion(actId, NextAction.Bravery, "pick");
            }
            return champState == ChampState.NotLocked ? NextAction.Bravery : championId;
        }

        /// <summary>Crowd favourites, if the setting is on. Its name suggests the opposite.</summary>
        protected override bool skipsBan(Choice ban)
        {
            return SettingsStore.Current.BanCrowdFavourite.Value && crowdFavourites.Contains(ParseId(ban.Id));
        }
    }
}
