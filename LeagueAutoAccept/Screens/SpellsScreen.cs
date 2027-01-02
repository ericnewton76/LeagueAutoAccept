using LeagueAutoAccept.Terminal;

namespace LeagueAutoAccept.Screens
{
    /// <summary>The two summoner spells of a pick.</summary>
    internal sealed class SpellsScreen : MenuScreen
    {
        private readonly ChampionPick pick;
        private readonly bool isJungle;

        public SpellsScreen(ChampionPick pick, Role role)
        {
            this.pick = pick;
            isJungle = role == Role.Jungle;
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            Menu.RowsAboveCenter = 2;

            string[] descriptionKeys = isJungle ? ["desc_spells_swap", "desc_jungle_smite"] : ["desc_spells_swap"];
            Menu.Add(new MenuItem("select_summoner_spell_1", descriptionKeys));
            Menu.Add(new MenuItem("select_summoner_spell_2", descriptionKeys));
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
