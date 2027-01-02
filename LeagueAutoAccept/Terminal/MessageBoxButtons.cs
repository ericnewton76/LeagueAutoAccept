namespace LeagueAutoAccept.Terminal
{
    /// <summary>The answers that a message offers. Named after the ones in Windows Forms, which would need the Desktop Runtime.</summary>
    internal enum MessageBoxButtons
    {
        /// <summary>The message can't be answered.</summary>
        None,
        OK,
        YesNo
    }

    /// <summary>How a message was answered.</summary>
    internal enum DialogResult
    {
        OK,
        Yes,
        No
    }
}
