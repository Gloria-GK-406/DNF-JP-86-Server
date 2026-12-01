using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.World;

/// <summary>A domain whose state is bound to the town area a selected session stands in.</summary>
/// <remarks>
/// Told by the town transit in the same call that moved the session, so what the move ends ends at that moment rather
/// than whenever somebody next asks: a session that comes back to the same area later is on a new visit and does not
/// get back what the move ended.
/// </remarks>
public interface ITownAreaChangeObserver
{
    /// <summary>
    /// <paramref name="session"/> crossed into another town area or left town; called after the move, on the same job.
    /// </summary>
    void Changed(SelectedSessionIdentity session);
}
