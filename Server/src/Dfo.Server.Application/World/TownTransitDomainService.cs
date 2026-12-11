using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

/// <summary>Moves characters being played between town areas, out of town and back into it.</summary>
/// <remarks>
/// The one place a session crosses into another area or leaves town, so it is where the
/// <see cref="ITownAreaChangeObserver"/>s hear of it, in the call that moved the session.
/// </remarks>
internal sealed class TownTransitDomainService(
    ISelectedSessionDomainService sessions,
    ITownAreaDomainService townAreas,
    IOnlineCharacterRuntimeDomainService onlineCharacters,
    ITownMovementDomainService towns,
    IEntryPlacementRuleService placement,
    IMarriageHousingQueryDomainService housing,
    IMarriageHousingSessionDomainService housingSessions,
    IGuildHallAccessDomainService halls,
    GuildTravelRuleService travelRules,
    ICharacterLocationDomainService positions,
    IExpertStoreDomainService expertStores,
    IChannelEntryDomainService channels,
    RoundTableQuestPolicy roundTable,
    IContentGate gate,
    ICharacterDomainService characters,
    AdventurerTrainingRuleService training,
    TimeProvider clock,
    IEpicRoadAccessDomainService epicRoad,
    IEnumerable<ITownAreaChangeObserver> areaObservers) : ITownTransitDomainService
{
    private readonly ITownAreaChangeObserver[] areaObservers = [.. areaObservers];

    public async ValueTask<TownCrossingRefusal?> RefuseCrossingAsync(
        SelectedSessionIdentity session,
        CharacterPositionState standing,
        byte townId,
        byte areaId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(standing);
        if (townId == IEpicRoadDomainService.TownId && standing.TownId != townId
            && (areaId != 0 || !await placement.IsSeriaRoomAsync(standing.TownId, standing.AreaId, cancellationToken).ConfigureAwait(false)
                || !await epicRoad.CanEnterTownAsync(session, cancellationToken).ConfigureAwait(false)))
            return TownCrossingRefusal.EpicRoadEntry;

        if (townId == AdventurerTrainingEvent.ActivityTown && standing.TownId != townId
            && (areaId != 0 || !training.IsEntrySourceTown(standing.TownId)
                || !await placement.IsSeriaRoomAsync(standing.TownId, standing.AreaId, cancellationToken).ConfigureAwait(false)
                || !await gate.IsAvailableAsync(GatedContent.Town(AdventurerTrainingEvent.ActivityTown), clock.GetUtcNow(), cancellationToken).ConfigureAwait(false)
                || await characters.Get(session.CharacterId).ProgressAsync(cancellationToken).ConfigureAwait(false) is not { } character
                || !training.MeetsMinimumLevel(character.Level)))
            return TownCrossingRefusal.AdventurerTrainingEntry;
        if (standing.TownId == AdventurerTrainingEvent.ActivityTown && townId != standing.TownId
            && (await positions.ReadAsync(session.AccountId, session.CharacterId, cancellationToken).ConfigureAwait(false)
                is not { } homePosition || homePosition.TownId != townId || homePosition.AreaId != areaId))
            return TownCrossingRefusal.AdventurerTrainingEntry;
        if (KronosDungeonRuleService.RequiresTownAdmission(standing.TownId, townId)
            && !await gate.IsAvailableAsync(GatedContent.Town(townId), clock.GetUtcNow(), cancellationToken).ConfigureAwait(false))
            return TownCrossingRefusal.KronosClosed;
        if (roundTable.Enabled && townId == RoundTableDungeonRuleService.ResearchTown
            && standing.TownId != townId && (!await roundTable.IsOpenAsync(cancellationToken).ConfigureAwait(false)
                || !await roundTable.HasClearedAsync(session, RoundTableQuestIds.Introduction, cancellationToken).ConfigureAwait(false)))
            return TownCrossingRefusal.RoundTableEntry;
        if (ThreeKingdomsDungeonRuleService.RequiresCampAdmission(standing.TownId, standing.AreaId, townId, areaId))
        {
            var fromSeriaRoom = onlineCharacters.StandingOf(session) is { Area: var source }
                && await placement.IsSeriaRoomAsync(source.TownId, source.AreaId, cancellationToken).ConfigureAwait(false);
            var eventOpen = fromSeriaRoom
                && await gate.IsAvailableAsync(ThreeKingdomsDungeonRuleService.Activity, clock.GetUtcNow(), cancellationToken).ConfigureAwait(false);
            var progress = eventOpen
                ? await characters.Get(session.CharacterId).ProgressAsync(cancellationToken).ConfigureAwait(false)
                : null;
            if (ThreeKingdomsDungeonRuleService.RefuseCampEntry(fromSeriaRoom, eventOpen, progress?.Level) is { } refusal)
                return refusal;
        }

        if (townId == FarmEvent.TownId)
        {
            if (areaId != 0 || (standing.TownId != FarmEvent.TownId
                && (!await placement.IsSeriaRoomAsync(standing.TownId, standing.AreaId, cancellationToken).ConfigureAwait(false)
                    || !await gate.IsAvailableAsync(GatedContent.Town(FarmEvent.TownId), clock.GetUtcNow(), cancellationToken).ConfigureAwait(false))))
                return TownCrossingRefusal.FarmEntry;
        }
        else if (standing.TownId == FarmEvent.TownId)
        {
            var home = await positions.ReadAsync(session.AccountId, session.CharacterId, cancellationToken).ConfigureAwait(false);
            if (home is null || home.TownId != townId || home.AreaId != areaId)
                return TownCrossingRefusal.FarmExit;
        }

        if (GuildHallTown.Is(townId))
        {
            if (GuildHallTown.Is(standing.TownId))
            {
                var visit = await halls.VisitAsync(session, standing.AreaId, cancellationToken).ConfigureAwait(false);
                return await travelRules.RefuseHallCrossingAsync(standing.AreaId, areaId, visit is not null, cancellationToken)
                    .ConfigureAwait(false);
            }

            var instance = await halls.InstanceForAsync(session.CharacterId, cancellationToken).ConfigureAwait(false);
            return await travelRules.RefuseHallEntryAsync(standing, areaId, instance, cancellationToken).ConfigureAwait(false);
        }
        if (GuildHallTown.Is(standing.TownId))
        {
            var home = await positions.ReadAsync(session.AccountId, session.CharacterId, cancellationToken)
                .ConfigureAwait(false);
            return GuildTravelRuleService.RefuseHallExit(home, townId, areaId);
        }

        // Household facts are read only for a crossing into or out of a household town.
        var entering = placement.IsHouseholdTown(townId);
        var leaving = !entering && placement.IsHouseholdTown(standing.TownId);
        return placement.RefuseCrossing(new TownCrossingFacts(
            standing,
            townId,
            areaId,
            entering && housing.IsEntrySource(standing.TownId, standing.AreaId),
            entering ? await housing.InstanceAsync(session, cancellationToken).ConfigureAwait(false) : null,
            leaving ? housingSessions.ReturnFor(session) : null));
    }

    public CharacterPositionState? StoredPositionAfter(CharacterPositionState standing, CharacterPositionState destination) =>
        destination.TownId is FarmEvent.TownId or IEpicRoadDomainService.TownId
            ? (standing.TownId == destination.TownId ? null : standing)
            : placement.StoredPositionAfter(standing, destination);

    public async ValueTask<TownAreaMembershipChange?> CrossAsync(
        SelectedSessionIdentity session,
        int channelId,
        byte townId,
        byte areaId,
        short x,
        short y,
        bool sharesTownPresence,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        return await AreaInstanceAsync(session, townId, cancellationToken).ConfigureAwait(false) is { } instance
            ? Cross(session, new TownAreaKey(channelId, townId, areaId, instance), x, y, sharesTownPresence)
            : null;
    }

    public TownAreaMembershipChange? Cross(
        SelectedSessionIdentity session,
        TownAreaKey destination,
        short x,
        short y,
        bool sharesTownPresence,
        byte? direction = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (GuildHallTown.Is(destination.TownId) && destination.Instance == 0)
            return null;
        var previous = onlineCharacters.StandingOf(session);
        var housingChange = previous is null
            ? TownHousingChange.None
            : placement.HousingChangeOf(previous.Area.TownId, destination.TownId);
        // The way back is remembered before the character moves: if remembering fails, it is still
        // standing where it was rather than inside a couple room it has no exit from.
        if (housingChange == TownHousingChange.Enters)
            housingSessions.RememberReturn(session, previous!.Position);
        var change = onlineCharacters.CrossInto(session, destination, x, y, sharesTownPresence, direction);
        if (change is { Kind: TownAreaMembershipChangeKind.Transferred }) AreaChanged(session);
        if (change is not null && housingChange == TownHousingChange.Leaves
            && change.CurrentArea?.Key != previous!.Area)
            housingSessions.CloseExact(session);
        return CloseDepartedStore(session, change);
    }

    public async ValueTask<IReadOnlyList<TownReturnAdmission>> ReturnToTownAsync(
        IReadOnlyList<TownReturnRequest> requests, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(requests);
        // Every read that can wait finishes before the first runtime write, so a refused read never
        // leaves half of a party standing in town.
        var candidates = new List<(TownReturnRequest Request, bool SharesTownPresence, int Instance)>(requests.Count);
        foreach (var request in requests)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (!sessions.IsInWorld(request.Session))
                continue;
            var sharesTownPresence = await towns.SharesTownPresenceAsync(
                request.Position.TownId, request.Position.AreaId, cancellationToken).ConfigureAwait(false);
            if (await AreaInstanceAsync(request.Session, request.Position.TownId, cancellationToken)
                    .ConfigureAwait(false) is not { } instance)
                continue;
            candidates.Add((request, sharesTownPresence, instance));
        }

        var admissions = new List<TownReturnAdmission>(candidates.Count);
        foreach (var (request, sharesTownPresence, instance) in candidates)
        {
            if (!sessions.IsInWorld(request.Session))
                continue;
            var previous = townAreas.Find(request.Session.CharacterId);
            var change = onlineCharacters.ReturnToTown(
                request.Session,
                new TownAreaKey(request.ChannelId, request.Position.TownId, request.Position.AreaId, instance),
                request.Position,
                sharesTownPresence);
            if (change is not null)
                admissions.Add(new TownReturnAdmission(request, CloseDepartedStore(request.Session, change)!, previous));
        }
        return admissions;
    }

    public async ValueTask<TownReturnAdmission?> LeaveCoupleRoomAsync(
        SelectedSessionIdentity session, CancellationToken cancellationToken)
    {
        if (!sessions.IsInWorld(session) || onlineCharacters.StandingOf(session) is not { } previous
            || !placement.IsHouseholdTown(previous.Area.TownId))
            return null;

        var home = housingSessions.ReturnFor(session)
            ?? await RecoverCoupleRoomReturnAsync(session, cancellationToken).ConfigureAwait(false);

        var visible = await towns.SharesTownPresenceAsync(home.TownId, home.AreaId, cancellationToken).ConfigureAwait(false);
        if (!sessions.IsInWorld(session) || onlineCharacters.StandingOf(session)?.Area != previous.Area)
            return null;
        var change = await CrossAsync(session, previous.Area.ChannelId, home.TownId, home.AreaId, home.X, home.Y,
            visible, cancellationToken).ConfigureAwait(false);
        return change is null ? null : new(new(session, previous.Area.ChannelId, home), change, previous);
    }

    private async ValueTask<CharacterPositionState> RecoverCoupleRoomReturnAsync(
        SelectedSessionIdentity session, CancellationToken cancellationToken)
    {
        var saved = await positions.ReadAsync(session.AccountId, session.CharacterId, cancellationToken).ConfigureAwait(false);
        if (saved is not null && !placement.IsHouseholdTown(saved.TownId)
            && await placement.DeclaresAreaAsync(saved.TownId, saved.AreaId, cancellationToken).ConfigureAwait(false))
            return saved;
        var channel = await channels.ResolveAsync(session.ListenerPort, cancellationToken).ConfigureAwait(false);
        var spawn = (await placement.ResolveAsync(channel, 0, cancellationToken).ConfigureAwait(false)).Spawn;
        return new(spawn.TownId, spawn.AreaId, spawn.X, spawn.Y, spawn.Direction);
    }

    public IReadOnlyList<TownDepartureResult> LeaveTown(
        IReadOnlyList<SelectedSessionIdentity> leaving, TownAreaDepartureReason reason)
    {
        ArgumentNullException.ThrowIfNull(leaving);
        var departures = new List<TownDepartureResult>(leaving.Count);
        foreach (var session in leaving.Distinct())
        {
            ArgumentNullException.ThrowIfNull(session);
            if (onlineCharacters.StandingOf(session) is not { } current)
                continue;
            var change = onlineCharacters.LeaveTown(session, reason);
            if (change is not null)
            {
                AreaChanged(session);
                departures.Add(new TownDepartureResult(session, CloseDepartedStore(session, change)!, current.Area, current.SharesTownPresence));
            }
        }
        return departures;
    }

    private void AreaChanged(SelectedSessionIdentity session)
    {
        foreach (var observer in areaObservers) observer.Changed(session);
    }

    private TownAreaMembershipChange? CloseDepartedStore(SelectedSessionIdentity session, TownAreaMembershipChange? change)
    {
        if (change?.PreviousArea is not { } from || change.CurrentArea?.Key == from.Key)
            return change;
        return change with { ClosedExpertStore = expertStores.CloseOwned(session) };
    }

    private async ValueTask<int?> AreaInstanceAsync(
        SelectedSessionIdentity session, int townId, CancellationToken cancellationToken)
    {
        if (townId == FarmEvent.TownId) return session.AccountId.Value;
        if (GuildHallTown.Is(townId))
            return await halls.InstanceForAsync(session.CharacterId, cancellationToken).ConfigureAwait(false);

        return placement.AreaInstance(townId, placement.IsHouseholdTown(townId)
            ? await housing.InstanceAsync(session, cancellationToken).ConfigureAwait(false)
            : null);
    }
}
