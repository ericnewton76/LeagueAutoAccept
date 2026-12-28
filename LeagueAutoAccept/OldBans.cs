namespace LeagueAutoAccept
{
    /// <summary>The bans from before there were bans for each role. Only read, to import them.</summary>
    internal sealed class OldBans
    {
        public Choice Ban = new();
        public Choice BackupBan = new();

        /// <summary>Uses them for every role, which is when they were used.</summary>
        public void CopyTo(SettingsData data)
        {
            foreach (Role role in RolePicks.Roles)
            {
                data.BansFor(role)[0].Set(Ban.Name, Ban.Id);
                data.BansFor(role)[1].Set(BackupBan.Name, BackupBan.Id);
            }
        }
    }
}
