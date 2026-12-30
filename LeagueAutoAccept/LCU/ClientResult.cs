using System.Net;

namespace LeagueAutoAccept.LCU
{
    /// <summary>The answer to a query.</summary>
    /// <param name="IsSuccess">Whether League answered with a value that could be read. Value is only set if it did.</param>
    /// <param name="Status">Null if there was no answer at all.</param>
    internal sealed record ClientResult<T>(bool IsSuccess, HttpStatusCode? Status, T Value);
}
