using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.World;

public sealed record GothicPartyQuotaSnapshot(int DungeonId, byte Remaining);

public interface IGothicPartyDungeonDomainService
{
    ValueTask<GothicPartyQuotaSnapshot> ReadQuotaAtAsync(CharacterId character, DateTimeOffset at, CancellationToken ct);
    ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct);
    bool IsSelectionArea(SelectedSessionIdentity session);
    ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId, int shopId,
        DateTimeOffset at, CancellationToken ct);
}
