namespace LeagueAutoAccept
{
    /// <summary>The bans from before there were bans for each role. Only read, to import them.</summary>
    internal sealed class OldBans
    {
        public Choice Ban = new();
        public Choice BackupBan = new();

        /// <summary>Uses them for any role, which is when they were used.</summary>
        public void CopyTo(SettingsData data)
        {
            data.AnyRoleBans[0].Set(Ban.Name, Ban.Id);
            data.AnyRoleBans[1].Set(BackupBan.Name, BackupBan.Id);
        }
    }
}
