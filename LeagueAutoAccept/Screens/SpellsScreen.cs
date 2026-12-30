using LeagueAutoAccept.Terminal;

namespace LeagueAutoAccept.Screens
{
    /// <summary>The two summoner spells of a pick.</summary>
    internal sealed class SpellsScreen : MenuScreen
    {
        private readonly ChampionPick pick;
        private readonly bool isJungle;

        public SpellsScreen(ChampionPick pick, Role role)
            : base(CreateMenu(role == Role.Jungle))
        {
            this.pick = pick;
            isJungle = role == Role.Jungle;
        }

        private static MenuHandler CreateMenu(bool isJungle)
        {
            string[] descriptionKeys = isJungle ? ["desc_spells_swap", "desc_jungle_smite"] : ["desc_spells_swap"];
            return new MenuHandler(
                new MenuItem("select_summoner_spell_1", descriptionKeys),
                new MenuItem("select_summoner_spell_2", descriptionKeys))
            {
                RowsAboveCenter = 2
            };
        }

        protected override void UpdateItems()
        {
            Menu.ShowChoice("select_summoner_spell_1", pick.Spell1.Name);
            Menu.ShowChoice("select_summoner_spell_2", pick.Spell2.Name);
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
