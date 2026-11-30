using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Marriage;

internal sealed class MarriageTravelRuleService(
    ITownDefinitionSource towns, IEntryPlacementRuleService placement, IMarriageChurchRuleService church,
    IStackableActionDefinitionSource actions, IItemUseRuleService itemRules)
{
    public async ValueTask<bool> AllowsAreaPairAsync(TownAreaKey origin, TownAreaKey target, CancellationToken ct) =>
        !IsRestricted(origin) && !IsRestricted(target)
        && target.TownId is not (0 or 17) && target is not { TownId: 2, AreaId: >= 12 and <= 62 }
        && !await church.IsChurchAsync(origin.TownId, origin.AreaId, ct).ConfigureAwait(false)
        && !await church.IsChurchAsync(target.TownId, target.AreaId, ct).ConfigureAwait(false);

    public async ValueTask<(int MinimumLevel, IReadOnlyList<int> RequiredQuestIds)?> RequirementsForAsync(
        ChannelEntryIdentity channel, TownAreaMember target, CancellationToken ct)
    {
        var area = target.Area;
        if (channel.IsTransient || channel.ChannelId != area.ChannelId || channel.ChannelId > short.MaxValue
            || !await placement.CanEnterTownAsync(channel, area.TownId, ct).ConfigureAwait(false)
            || !await placement.SharesTownPresenceAsync(area.TownId, area.AreaId, ct).ConfigureAwait(false)
            || (await towns.GetAsync(area.TownId, ct).ConfigureAwait(false))?.AreaAt(area.AreaId) is not { } destination
            || (await towns.GetMapGeometryAsync(destination.MapPath, ct).ConfigureAwait(false))
                ?.IsWalkable(target.Position.X, target.Position.Y) != true)
            return null;

        return (destination.MinimumLevel, destination.RequiredQuestIds);
    }

    public async ValueTask<ItemUseRule?> TicketRuleAsync(int itemId, CancellationToken ct) =>
        await actions.GetAsync(itemId, ct).ConfigureAwait(false)
            is { IsReadable: true, Action: StackableActionDefinition.PartnerTeleportAction }
        && await itemRules.RuleForAsync(itemId, ct).ConfigureAwait(false)
            is { IsReadable: true, IsConsumedOnUse: true } use ? use : null;

    private static bool IsRestricted(TownAreaKey area) =>
        area.Instance != 0 || CoupleRoomTown.Is(area.TownId) || GuildHallTown.Is(area.TownId);
}
