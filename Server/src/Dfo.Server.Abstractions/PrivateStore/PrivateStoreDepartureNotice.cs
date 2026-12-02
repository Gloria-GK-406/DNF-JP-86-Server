using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.PrivateStore;

/// <summary>A stall taken down because its seller's session left, and the exact sessions that were looking at it.</summary>
/// <remarks>
/// Told the way a seller closing the stall tells them: the visitors have their stall window closed, the stall's town
/// area sees it come down. The goods stay in custody for the return task.
/// </remarks>
public sealed record PrivateStoreDepartureNotice(PrivateStoreView Store, IReadOnlyList<SelectedSessionIdentity> Visitors)
    : ISessionDepartureNotice;
