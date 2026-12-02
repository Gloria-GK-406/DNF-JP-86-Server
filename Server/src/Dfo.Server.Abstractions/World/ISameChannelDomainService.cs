using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.World;

/// <summary>
/// Whether two sessions play on the same game channel. The one answer to that question outside duelling.
/// </summary>
/// <remarks>
/// A session's channel is the one resolved when it entered the world, kept while it is away from town and
/// forgotten when it ends. Comparing listener ports instead is not the same question: two listeners configured
/// with one channel ID are one channel to the client. A listener that resolves to no channel never gets a
/// connection, so channel 0 does not occur here. Duelling partitions its lobby by listener port on purpose
/// (<c>Document/PvpDuel.md</c>) and does not ask this.
/// </remarks>
public interface ISameChannelDomainService
{
    /// <summary>
    /// True when both sessions are in the world -- each still owning the position record it entered with --
    /// and entered on the same channel; false otherwise.
    /// </summary>
    bool AreOnSameChannel(SelectedSessionIdentity first, SelectedSessionIdentity second);
}
