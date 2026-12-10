using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class BingoTownNpcRuleService(ITownDefinitionSource towns, ActivityTownNpcOptions options,
    ITownAreaDomainService location, IEventManagementDomainService events)
{
    private const int NpcId = 3022;

    internal async ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity player, int npcId, DateTimeOffset at, CancellationToken ct) =>
        npcId != NpcId
        || (options.BingoEnabled
            && location.Find(player.CharacterId) is { } member && member.Session == player
            && IsSeriaRoom(member.Area.TownId, member.Area.AreaId)
            && await events.IsOpenAsync<BingoEvent>(at, ct).ConfigureAwait(false));

    internal async ValueTask<TownNpcPlacement?> ReadPlacementAsync(byte town, byte area, CancellationToken ct)
    {
        if (!IsSeriaRoom(town, area)
            || (await towns.GetAsync(town, ct).ConfigureAwait(false))?.AreaAt(area) is not { Kind: TownAreaKind.Gate } target)
            return null;
        var path = target.MapPath.Replace('\\', '/');
        var nameStart = path.LastIndexOf('/') + 1;
        foreach (var variant in new[] { path, path.Insert(nameStart, "(r)"), path.Insert(nameStart, "(f)") })
            if ((await towns.GetNpcIdsAsync(variant, ct).ConfigureAwait(false)).Contains(NpcId))
                return null;
        return new(town, area, new(330, 245) { NpcId = NpcId }, FacesLeft: true);
    }

    private static bool IsSeriaRoom(byte town, byte area) => town == 2 && area == 0;
}
