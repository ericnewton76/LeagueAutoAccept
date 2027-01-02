using System;
using System.Collections.Generic;
using System.Linq;
using LeagueAutoAccept.LCU;
using LeagueAutoAccept.LCU.Types;
using LeagueAutoAccept.Settings;

namespace LeagueAutoAccept.GameModes
{
    /// <summary>A champ select with runes and spells: ranked and normal games, and for now also ARAM.</summary>
    internal sealed class RankedMainLogic : MainLogicBase
    {
        private static readonly NLog.ILogger Log = NLog.LogManager.GetCurrentClassLogger();

        private RuneState runeState = RuneState.Waiting;
        private SpellState spellState = SpellState.Waiting;

        // The champion and role that the runes and spells are for, or null while no champion is locked in
        private (int ChampionId, Role Role)? loadoutKey = null;
        // Where those runes and spells come from
        private ChampionPick loadout = new ChampionPick();
        // How often to try to set the runes
        private const int RuneAttempts = 3;
        private int runeAttempts = 0;

        public RankedMainLogic(ILeagueClient league, Action<int> sleep)
            : base(league, sleep)
        {
        }

        protected override string Progress => $"{base.Progress} runeState={runeState} spellState={spellState}";

        protected override bool isLoadoutDone => runeState == RuneState.Done && spellState == SpellState.Done;

        /// <summary>
        /// Lets this poll set the runes and spells once a champion is locked in, and again if the champion or the role
        /// is swapped after that. Modes without picking don't wait for a champion.
        /// </summary>
        protected override void handleLockedChampion(LolChampSelectSessionV1 currentChampSelect, IReadOnlyList<ChampionPick> picks, int championId, Role role)
        {
            bool hasPicking = hasActions(currentChampSelect);
            bool isWaiting = hasPicking && (champState != ChampState.Picked || championId == 0);
            if (isWaiting || loadoutKey == (championId, role))
            {
                return;
            }

            loadoutKey = (championId, role);
            loadout = chooseLoadout(picks, championId, hasPicking);
            runeAttempts = 0;
            // Not even Smite, in a role that the player didn't queue for and has nothing chosen for
            bool isLeftToPlayer = RolePicks.IsLeftToPlayer(SettingsStore.Current, role);
            runeState = isLeftToPlayer ? RuneState.Done : RuneState.NotSet;
            spellState = isLeftToPlayer ? SpellState.Done : SpellState.NotSet;
        }

        /// <summary>The pick with the runes and spells for a champion, also if the app didn't choose it.</summary>
        /// <returns>An empty one if nothing is chosen for it, which leaves the runes and spells to the player.</returns>
        private static ChampionPick chooseLoadout(IReadOnlyList<ChampionPick> picks, int championId, bool hasPicking)
        {
            var pick = championId > 0 ? picks.FirstOrDefault(candidate => ParseId(candidate.Champion.Id) == championId) : null;
            pick ??= RolePicks.WithoutChampion(picks);
            if (hasPicking == false && RolePicks.IsEmpty(pick) && picks.Count > 0)
            {
                // Modes without picking, such as ARAM, only use the spells
                return new ChampionPick { Spell1 = picks[0].Spell1, Spell2 = picks[0].Spell2 };
            }
            return pick;
        }

        /// <summary>
        /// Sets the runes and then the spells, because League can replace the spells when a rune page is selected.
        /// </summary>
        protected override void handleLoadout(Role role, string gameMode, MyTeam player)
        {
            if (runeState == RuneState.NotSet)
            {
                handleRunes();
                if (runeState != RuneState.Done || loadout.Runes.IsSelected)
                {
                    // The player's spells are from before the rune page, so leave them to the next poll
                    return;
                }
            }
            handleSpells(role, gameMode, player);
        }

        private void handleRunes()
        {
            if (runeState != RuneState.NotSet)
            {
                return;
            }

            bool isSet;
            if (RecommendedRunes.IsRecommended(loadout.Runes))
            {
                Log.Info("handleRunes: recommended={0}", loadout.Runes.Name);
                isSet = RecommendedRunes.Apply(league, loadout);
            }
            else
            {
                int runesId = ParseId(loadout.Runes.Id);
                Log.Info("handleRunes: runesId={0}", runesId);
                isSet = runesId <= 0 || league.SelectRunePage(runesId);
            }

            runeAttempts++;
            if (isSet || runeAttempts == RuneAttempts)
            {
                runeState = RuneState.Done;
            }
        }

        private void handleSpells(Role role, string gameMode, MyTeam player)
        {
            if (spellState != SpellState.NotSet)
            {
                return;
            }

            int wanted1 = ParseId(loadout.Spell1.Id);
            int wanted2 = ParseId(loadout.Spell2.Id);
            if (wanted1 == 0 && wanted2 == 0 && role != Role.Jungle)
            {
                spellState = SpellState.Done;
                return;
            }

            // Usually loaded already, unless League was too slow when it opened
            if (LeagueData.loadSpellsList(AppStatus.None) == false)
            {
                // Try again on the next poll
                return;
            }

            // Worked out with the ids of normal games, because the same spell can have another id in this mode
            wanted1 = normalIdIfAvailable(loadout.Spell1, gameMode);
            wanted2 = normalIdIfAvailable(loadout.Spell2, gameMode);
            bool needsSmite = role == Role.Jungle && LeagueData.spellIdForMode(ParseId(SummonerSpells.SmiteId), null, gameMode) != 0;
            var (current1, current2) = (player?.Spell1Id ?? 0, player?.Spell2Id ?? 0);
            var (normal1, normal2) = SummonerSpells.Resolve(wanted1, wanted2, LeagueData.normalSpellId(current1), LeagueData.normalSpellId(current2), needsSmite);
            int spell1 = idInMode(normal1, gameMode);
            int spell2 = idInMode(normal2, gameMode);
            if (spell1 == current1 && spell2 == current2)
            {
                spellState = SpellState.Done;
                return;
            }

            // Together, because League doesn't allow the same spell twice, not even between two requests
            Log.Info("handleSpells: spell1={0} spell2={1}", spell1, spell2);
            if (league.SelectSpells(spell1 > 0 ? (ulong)spell1 : null, spell2 > 0 ? (ulong)spell2 : null))
            {
                spellState = SpellState.Done;
            }
        }

        /// <returns>0 if the spell isn't chosen, or if the game mode doesn't have it.</returns>
        private static int normalIdIfAvailable(Choice spell, string gameMode)
        {
            int id = ParseId(spell.Id);
            return LeagueData.spellIdForMode(id, spell.Name, gameMode) == 0 ? 0 : LeagueData.normalSpellId(id, spell.Name);
        }

        private static int idInMode(int normalId, string gameMode)
        {
            int id = LeagueData.spellIdForMode(normalId, null, gameMode);
            return id == 0 ? normalId : id;
        }
    }
}
