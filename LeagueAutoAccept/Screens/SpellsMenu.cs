using LeagueAutoAccept.Terminal;

namespace LeagueAutoAccept.Screens
{
    /// <summary>The two summoner spells of a pick.</summary>
    internal sealed class SpellsMenu : MenuHandler
    {
        private readonly ChampionPick pick;
        private readonly bool isJungle;

        public SpellsMenu(ChampionPick pick, Role role)
        {
            this.pick = pick;
            isJungle = role == Role.Jungle;
        }

        public override Menu CreateMenu()
        {
            string[] descriptionKeys = isJungle ? new[] { "desc_spells_swap", "desc_jungle_smite" } : new[] { "desc_spells_swap" };
            return new Menu
            {
                RowsAboveCenter = 2,
                Items = new[]
                {
                    MenuItem.OpenWithValue("select_summoner_spell_1", pick.Spell1.Name, descriptionKeys),
                    MenuItem.OpenWithValue("select_summoner_spell_2", pick.Spell2.Name, descriptionKeys)
                }
            };
        }

        public override void OnEnter(MenuItem item, ScreenHost host)
        {
            switch (item.Id)
            {
                case "select_summoner_spell_1":
                    Pickers.Spells(pick.Spell1, pick.Spell2, isJungle).Open(host);
                    break;
                case "select_summoner_spell_2":
                    Pickers.Spells(pick.Spell2, pick.Spell1, isJungle).Open(host);
                    break;
                default:
                    throw UnknownItem(item.Id);
            }
        }
    }
}
