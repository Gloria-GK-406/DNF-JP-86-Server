using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Application.Events;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Application.World;

/// <summary>
/// Decides where a character stands on entry, and what the channel permits.
/// </summary>
/// <remarks>
/// Reverse-engineered from the legacy channel spawn policy. Ordinary channels put a
/// character at their remembered inn's arrival gate. Their live town is saved separately. Saint Horn
/// and other special channels use their own arrival gates without overwriting the remembered town.
/// </remarks>
internal sealed class EntryPlacementRuleService(
    ITownDefinitionSource towns,
    ChannelEntryOptions options,
    ILogger<EntryPlacementRuleService> logger,
    TownAccessRuleTable townRules) : IEntryPlacementRuleService
{
    /// <summary>The facing and area state the legacy server assigns to every arrival.</summary>
    private const byte ArrivalDirection = 5;

    private const byte ArrivalAreaState = 3;

    public async ValueTask<bool> CanRememberInnAsync(int townId, CancellationToken cancellationToken) =>
        CanUseInn(townId)
        && await TryResolveTownGateSpawnAsync(townId, cancellationToken).ConfigureAwait(false) is not null;

    public async ValueTask<ChannelEntryPolicyState> ResolveAsync(
        ChannelEntryIdentity channel,
        int persistedTownId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(channel);

        var spawn = channel.IsTransient
            ? await ResolveTransientSpawnAsync(channel, cancellationToken).ConfigureAwait(false)
            : await ResolveTownGateSpawnAsync(persistedTownId, cancellationToken).ConfigureAwait(false);

        return new ChannelEntryPolicyState(
            channel.ChannelId,
            spawn,
            PersistsPosition: !channel.IsTransient,
            // Always the channel's own group: the selection seeds that group's pages from the channel before its
            // snapshot, and the snapshot reads them for the group resolved here.
            SkillGroup: channel.CharacterSkillGroup);
    }

    public ValueTask<bool> CanEnterTownAsync(
        ChannelEntryIdentity channel,
        int townId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(channel);
        cancellationToken.ThrowIfCancellationRequested();

        return ValueTask.FromResult(channel.IsTransient
            ? townId == SpecialTownOf(channel)
            : !IsSpecialTown(townId));
    }

    public async ValueTask<bool> DeclaresAreaAsync(
        int townId,
        int areaId,
        CancellationToken cancellationToken)
    {
        if (townId <= 0 || areaId < 0)
            return false;

        var town = await towns.GetAsync(townId, cancellationToken).ConfigureAwait(false);
        return town?.AreaAt(areaId) is not null;
    }

    public async ValueTask<bool> IsSeriaRoomAsync(byte townId, byte areaId, CancellationToken cancellationToken) =>
        (await towns.GetAsync(townId, cancellationToken).ConfigureAwait(false))?.AreaAt(areaId)?.Kind
            == TownAreaKind.Gate;

    public async ValueTask<bool> SharesTownPresenceAsync(
        int townId,
        int areaId,
        CancellationToken cancellationToken)
    {
        if (townRules.Find(townId) is { SharesTownPresence: false }) return false;
        if (CoupleRoomTown.Is(townId))
            return true;
        if (townId <= 0 || areaId < 0)
            return false;

        var town = await towns.GetAsync(townId, cancellationToken).ConfigureAwait(false);
        return SharesTownPresence(town?.AreaAt(areaId));
    }

    public bool IsHouseholdTown(int townId) => CoupleRoomRules.IsHouseholdTown(townId);

    public int? AreaInstance(int townId, AccountId account, int? householdInstance) =>
        townRules.Find(townId) is { InstancedPerAccount: true }
            ? account.Value
            : CoupleRoomRules.AreaInstance(townId, householdInstance);

    public TownCrossingRefusal? RefuseCrossing(TownCrossingFacts facts) => CoupleRoomRules.RefuseCrossing(facts);

    public CharacterPositionState? StoredPositionAfter(CharacterPositionState standing, CharacterPositionState destination) =>
        // These towns retain the original return point, including on disconnect or movement inside.
        destination.TownId == IEpicRoadDomainService.TownId
        || townRules.Find(destination.TownId) is { ReturnPoint: TownReturnPoint.Kept }
            ? null : CoupleRoomRules.StoredPositionAfter(standing, destination);

    public CharacterPositionState? StoredPositionAfterCrossing(CharacterPositionState standing, CharacterPositionState destination) =>
        destination.TownId == IEpicRoadDomainService.TownId
        || townRules.Find(destination.TownId) is { ReturnPoint: TownReturnPoint.EnteredFrom }
            ? (standing.TownId == destination.TownId ? null : standing)
            : StoredPositionAfter(standing, destination);

    public TownHousingChange HousingChangeOf(int fromTownId, int toTownId) =>
        CoupleRoomRules.HousingChangeOf(fromTownId, toTownId);

    private async ValueTask<EntrySpawnState> ResolveTownGateSpawnAsync(
        int persistedTownId,
        CancellationToken cancellationToken)
    {
        // A historical save may point to a temporary town that has no ordinary login scene.
        var townId = CanUseInn(persistedTownId) ? persistedTownId : options.DefaultTownId;
        var spawn = await TryResolveTownGateSpawnAsync(townId, cancellationToken).ConfigureAwait(false);
        if (spawn is not null)
            return spawn;

        if (townId != options.DefaultTownId)
        {
            logger.LogWarning(
                "Town {TownId} has no usable login arrival gate; falling back to initial town {DefaultTownId}",
                townId, options.DefaultTownId);
            spawn = await TryResolveTownGateSpawnAsync(options.DefaultTownId, cancellationToken)
                .ConfigureAwait(false);
            if (spawn is not null)
                return spawn;
        }

        throw new EntryPlacementUnavailableException(
            $"Initial town {options.DefaultTownId} declares no usable arrival gate (requested town {townId}).");
    }

    private async ValueTask<EntrySpawnState?> TryResolveTownGateSpawnAsync(
        int townId, CancellationToken cancellationToken)
    {
        var gate = (await towns.GetAsync(townId, cancellationToken).ConfigureAwait(false))?.Gate;
        if (gate is null || townId is <= 0 or > byte.MaxValue
            || gate.AreaId is < 0 or > byte.MaxValue
            || gate.Operand1 is < short.MinValue or > short.MaxValue
            || gate.Operand2 is < short.MinValue or > short.MaxValue)
            return null;

        return new EntrySpawnState(
            checked((byte)townId),
            checked((byte)gate.AreaId),
            checked((short)gate.Operand1),
            checked((short)gate.Operand2),
            ArrivalDirection,
            ArrivalAreaState,
            IsTransient: false,
            SharesTownPresence: SharesTownPresence(gate));
    }

    private bool CanUseInn(int townId) =>
        townId > 0 && townId != IEpicRoadDomainService.TownId && !CoupleRoomTown.Is(townId) && !IsSpecialTown(townId);

    private bool IsSpecialTown(int townId) =>
        townId == options.SaintHornTownId || townId == options.PvpTownId || townId == options.RaidTownId;

    private int SpecialTownOf(ChannelEntryIdentity channel) => channel.IsPvp ? options.PvpTownId : channel.Kind switch
    {
        ChannelEntryKind.SaintHorn => options.SaintHornTownId,
        ChannelEntryKind.Raid => options.RaidTownId,
        _ => throw new InvalidOperationException("Channel has no transient town."),
    };

    private async ValueTask<EntrySpawnState> ResolveTransientSpawnAsync(
        ChannelEntryIdentity channel, CancellationToken cancellationToken)
    {
        var townId = SpecialTownOf(channel);
        var spawn = await TryResolveTownGateSpawnAsync(townId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new EntryPlacementUnavailableException(
                $"Channel {channel.ChannelId} town {townId} declares no usable arrival gate.");
        return spawn with { IsTransient = true };
    }

    private static bool SharesTownPresence(TownAreaDefinition? area) =>
        area is not null && area.Kind is not TownAreaKind.Gate;
}
