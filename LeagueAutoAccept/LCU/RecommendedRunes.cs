using System;
using System.Collections.Generic;
using System.Linq;
using LeagueAutoAccept.LCU.Types;
using LeagueAutoAccept.Settings;

namespace LeagueAutoAccept.LCU
{
    /// <summary>What a rune page is created from or changed to.</summary>
    internal sealed record RunePageContent(string Name, int PrimaryStyleId, int SubStyleId, IReadOnlyList<int> SelectedPerkIds, bool Current = true);

    /// <summary>
    /// The rune pages that League recommends for a champion. League can't select these themselves, so they are put
    /// in one page that belongs to the app. The user's own pages are never changed.
    /// </summary>
    internal static class RecommendedRunes
    {
        /// <summary>The name of the page that the app creates and changes.</summary>
        public const string PageName = "Auto Accept";

        // Not a number, so that versions without recommended runes leave the runes alone
        private const string IdPrefix = "recommended:";

        private static readonly NLog.ILogger Log = NLog.LogManager.GetCurrentClassLogger();

        public static bool IsRecommended(Choice runes) => runes.Id.StartsWith(IdPrefix, StringComparison.Ordinal);

        /// <summary>The pages to choose from, or none if League doesn't answer.</summary>
        /// <param name="role">League returns the ones for the usual role of the champion if it has none for this one.</param>
        public static List<LeagueItem> Load(string championId, Role role)
        {
            string position = PositionOf(role);
            var response = LeagueClients.Current.GetRecommendedRunePages(int.Parse(championId), position);
            if (response.IsSuccess == false)
            {
                Log.Warn("Failed to load the recommended runes. championId={0} statusCode={1}", championId, response.Status);
                return new List<LeagueItem>();
            }

            // Some champions have two with the same keystone, second tree and title
            return response.Value
                .GroupBy(NameOf)
                .SelectMany(group => group.Select((page, i) => (Page: page, Name: i == 0 ? group.Key : $"{group.Key} ({i + 1})")))
                .OrderBy(item => Array.IndexOf(response.Value, item.Page))
                .Select(item => new LeagueItem { name = item.Name, id = $"{IdPrefix}{position}:{item.Page.RecommendationId}" })
                .ToList();
        }

        /// <summary>Puts the chosen page in the one of the app, and selects that.</summary>
        /// <returns>Whether it is selected.</returns>
        public static bool Apply(ChampionPick pick)
        {
            // recommended:JUNGLE:2026-03-16.000918
            string[] id = pick.Runes.Id.Split(':');
            if (id.Length != 3 || int.TryParse(pick.Champion.Id, out int championId) == false)
            {
                return false;
            }

            var response = LeagueClients.Current.GetRecommendedRunePages(championId, id[1]);
            if (response.IsSuccess == false || response.Value.Length == 0)
            {
                return false;
            }

            // League replaces them now and then. The most similar one is used then, or else the first
            LolPerksRecommendedPagesV1 page = response.Value.FirstOrDefault(candidate => candidate.RecommendationId == id[2]);
            if (page == null)
            {
                page = response.Value.FirstOrDefault(candidate => pick.Runes.Name.StartsWith(NameOf(candidate), StringComparison.Ordinal))
                    ?? response.Value[0];
                Log.Info("The recommended runes {0} are gone, using {1}.", pick.Runes.Name, NameOf(page));
            }
            return Select(new RunePageContent(PageName, page.PrimaryPerkStyleId, page.SecondaryPerkStyleId, page.Perks.Select(perk => perk.Id).ToList()));
        }

        /// <summary>Whether it is the page of the app, instead of one that the user made.</summary>
        public static bool IsOwnPage(LolPerksPagesV1 page) => page.Name == PageName && page.IsEditable && page.IsTemporary == false;

        private static bool Select(RunePageContent content)
        {
            ILeagueClient league = LeagueClients.Current;
            var pages = league.GetRunePages();
            if (pages.IsSuccess == false)
            {
                return false;
            }

            LolPerksPagesV1 page = pages.Value.FirstOrDefault(IsOwnPage);
            if (page != null)
            {
                return league.UpdateRunePage(page.Id, content) && league.SelectRunePage(page.Id);
            }

            if (league.CreateRunePage(content) == false)
            {
                Log.Warn("League didn't create a rune page. Is there a free one?");
                return false;
            }
            page = league.GetRunePages().Value?.FirstOrDefault(IsOwnPage);
            return page != null && league.SelectRunePage(page.Id);
        }

        /// <summary>The keystone and second tree, because League uses the same title for several pages.</summary>
        private static string NameOf(LolPerksRecommendedPagesV1 page)
        {
            string descriptor = page.Perks.FirstOrDefault(perk => perk.Id == page.Keystone.Id)?.RecommendationDescriptor;
            string title = string.Join(" & ", new[] { descriptor, AttributeName(page.PrimaryRecommendationAttribute) }.Where(part => string.IsNullOrEmpty(part) == false));
            return $"{page.Keystone.Name}/{TreeName(page.SecondaryPerkStyleId)}: {title}";
        }

        private static string TreeName(int styleId) => styleId switch
        {
            8000 => Strings.Get("rune_tree_precision"),
            8100 => Strings.Get("rune_tree_domination"),
            8200 => Strings.Get("rune_tree_sorcery"),
            8300 => Strings.Get("rune_tree_inspiration"),
            8400 => Strings.Get("rune_tree_resolve"),
            _ => styleId.ToString()
        };

        private static string AttributeName(string attribute) => attribute switch
        {
            "kBurstDamage" => Strings.Get("rune_attribute_burst_damage"),
            "kCooldown" => Strings.Get("rune_attribute_cooldown"),
            "kDamagePerSecond" => Strings.Get("rune_attribute_damage_per_second"),
            "kDurability" => Strings.Get("rune_attribute_durability"),
            "kGold" => Strings.Get("rune_attribute_gold"),
            "kHealing" => Strings.Get("rune_attribute_healing"),
            "kMana" => Strings.Get("rune_attribute_mana"),
            "kMoveSpeed" => Strings.Get("rune_attribute_move_speed"),
            "kUtility" => Strings.Get("rune_attribute_utility"),
            _ => attribute?.TrimStart('k')
        };

        private static string PositionOf(Role role) => role switch
        {
            Role.Top => "TOP",
            Role.Jungle => "JUNGLE",
            Role.Middle => "MIDDLE",
            Role.Bottom => "BOTTOM",
            Role.Support => "UTILITY",
            _ => "NONE"
        };
    }
}
