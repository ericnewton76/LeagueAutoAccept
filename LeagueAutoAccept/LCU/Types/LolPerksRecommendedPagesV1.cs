using System.Collections.Generic;

namespace LeagueAutoAccept.LCU.Types
{
    /// <summary>A rune page that League recommends for a champion in a role. It has no id that can be selected.</summary>
    /// <param name="PrimaryRecommendationAttribute">The last part of its title, such as "kDamagePerSecond".</param>
    public sealed record LolPerksRecommendedPagesV1(
        string RecommendationId,
        int PrimaryPerkStyleId,
        int SecondaryPerkStyleId,
        RecommendedPerk Keystone,
        IReadOnlyList<RecommendedPerk> Perks,
        string PrimaryRecommendationAttribute);

    /// <param name="RecommendationDescriptor">The first part of the title, which only keystones have.</param>
    public sealed record RecommendedPerk(int Id, string Name, string RecommendationDescriptor);
}
