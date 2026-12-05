using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.World;

public static class GothicPartyEntrance
{
    public const int TownId = 2;
    public const int AreaId = 65;
    public const int NpcAreaId = 4;
    public const int HallGuideNpcId = 20078;
    public const int EventId = 2256;
    public const int NpcId = 20079;
    public const int ShopId = 1242;
}

public sealed record GothicPartyQuotaSnapshot(int DungeonId, byte Remaining);

public interface IGothicPartyDungeonDomainService
{
    ValueTask<GothicPartyQuotaSnapshot> ReadQuotaAtAsync(CharacterId character, DateTimeOffset at, CancellationToken ct);
    ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct);
}
