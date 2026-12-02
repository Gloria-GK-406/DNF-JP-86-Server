using Microsoft.Extensions.Logging;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Creatures;
using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Application.Characters;
using Dfo.Server.Application.Pvp;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Raids;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Raids;
using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Data.Parties;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Sessions;

internal sealed class SelectCharacterSessionEntryService(
    ISelectedSessionDomainService sessions,
    ISelectedCharacterCurrentViewDomainService currentViews,
    ITownAreaDomainService townAreas,
    IPvpLobbyDomainService pvp,
    IPvpRoomQueryDomainService pvpRooms,
    IOnlineCharacterRuntimeDomainService runtime,
    ICreatureRuntimeDomainService creatures) : ISelectCharacterSessionEntryDomainService
{
    public async ValueTask<TownParticipantPublicationPlan?> PlanTownPublicationAsync(
        SelectedSessionIdentity session, SelectCharacterResult result,
        CancellationToken cancellationToken)
    {
        var position = runtime.PositionOf(session)
            ?? throw new InvalidDataException("The published town position is unavailable.");
        var current = townAreas.Find(session.CharacterId);
        if (current is null || current.Session != session || !current.SharesTownPresence)
            return null;
        var occupants = townAreas.Find(current.Area)?.Members
            .Where(member => member.SharesTownPresence
                && member.CharacterId != session.CharacterId)
            .ToArray() ?? [];
        if (occupants.Length == 0)
            return null;

        var existing = new List<TownParticipantEntryState>(occupants.Length);
        var audience = new List<SelectedSessionIdentity>(occupants.Length);
        foreach (var occupant in occupants)
        {
            if (!sessions.TryGetInWorld(occupant.CharacterId, out var owner))
                continue;
            var otherResult = await currentViews.TryLoadAsync(owner, cancellationToken).ConfigureAwait(false);
            if (occupant.Session != owner || otherResult is null)
            {
                continue;
            }

            existing.Add(CreateTownParticipant(otherResult, occupant.Position));
            audience.Add(owner);
        }

        if (existing.Count == 0)
            return null;

        return new TownParticipantPublicationPlan(
            audience,
            new TownPresenceSynchronizationState(
                position.TownId,
                position.AreaId,
                CreateTownParticipant(result, position),
                existing));
    }

    public async ValueTask<PvpLobbySynchronizationState?> PlanPvpAsync(
        SelectedSessionIdentity session, SelectCharacterResult result,
        CancellationToken cancellationToken)
    {
        var lobby = result.Session.Adjacent.PvpLobby;
        if (lobby is null) return null;
        var identities = new List<PvpParticipantEntryState>();
        foreach (var value in pvp.ReadyOn(session.ListenerPort, session.CharacterId))
        {
            // Someone else's connection going away is not a reason for this entry to fail: a
            // participant who is no longer in the world is left out of the lobby this one sees.
            SelectedSessionIdentity? owner = value.Session is { } exact
                ? sessions.IsInWorld(exact) ? exact : null
                : sessions.TryGetInWorld(value.CharacterId, out var found) ? found : null;
            if (owner is null
                || await currentViews.TryLoadAsync(owner, cancellationToken).ConfigureAwait(false) is not { } current)
                continue;
            identities.Add(CreatePvpParticipant(current));
        }
        // Read again rather than taken from the adjacent state: the lobby snapshot is sent now, and a room
        // committed or gone since the adjacent state was composed would otherwise be shown wrongly.
        var rooms = pvpRooms.RoomsOn(session.ListenerPort).Select(PvpRoomLobbyView.Of).ToArray();
        return new PvpLobbySynchronizationState(
            identities, rooms, CreatePvpParticipant(result));
    }

    /// <summary>Which characters should hear that this one has joined them.</summary>
    /// <remarks>
    /// It says who, and stops. Working out which connection each of them is on used to happen
    /// here, and it is the reason this service was ever handed the session directory: a service
    /// about lobbies had to know what a socket was in order to name three people. That question
    /// now has one place to live, and it is not this one.
    /// </remarks>
    public PvpParticipantPublicationPlan PlanPvpPublication(
        SelectedSessionIdentity session, SelectCharacterResult result) =>
        new(
            [.. pvp.ReadyOn(session.ListenerPort, session.CharacterId)
                .Select(value => value.CharacterId)],
            CreatePvpParticipant(result));

    /// <remarks>
    /// The selection has already entered the world; this begins what the character is like while
    /// it is there. The entry result remains a one-shot message-building value.
    /// </remarks>
    public void Publish(SelectedSessionIdentity session, SelectCharacterResult result)
    {
        if (!sessions.IsSelected(session))
            throw new InvalidOperationException("Cannot publish a replaced selection.");
        creatures.Enter(session);
        var position = result.Character.Position;
        runtime.Begin(
            session,
            new TownAreaKey(result.World.Channel.ChannelId, position.TownId, position.AreaId),
            position,
            result.World.Channel.Spawn.SharesTownPresence,
            checked((byte)Math.Clamp(result.CharacterEntry.Public.DerivedStats.CurrentHpMpPercent, 0, 100)));
    }

    public void MarkPvpReady(SelectedSessionIdentity session, SelectCharacterResult result)
    {
        if (result.Session.Adjacent.PvpLobby is null)
            throw new InvalidOperationException("PvP readiness does not apply to this session.");
        pvp.MarkReady(new PvpLobbyParticipant(session.CharacterId, session.ListenerPort, session));
    }

    private static PvpParticipantEntryState CreatePvpParticipant(SelectCharacterResult result)
    {
        var equipment = result.CharacterInventory.Containers
            .SingleOrDefault(value =>
                value.ContainerType == Dfo.Server.Data.Inventory.InventoryContainerType.Equipment)
            ?.Items ?? [];
        return new PvpParticipantEntryState(
            result.Character,
            result.CharacterEntry.Public,
            equipment,
            result.CharacterEntry.Features.Pets);
    }

    private static TownParticipantEntryState CreateTownParticipant(
        SelectCharacterResult result,
        CharacterPositionState position)
    {
        var equipment = result.CharacterInventory.Containers
            .SingleOrDefault(value =>
                value.ContainerType == Dfo.Server.Data.Inventory.InventoryContainerType.Equipment)
            ?.Items ?? [];
        var spawn = result.World.Channel.Spawn with
        {
            TownId = position.TownId,
            AreaId = position.AreaId,
            X = position.X,
            Y = position.Y,
            Direction = position.Direction,
        };
        return new TownParticipantEntryState(
            result.Character,
            result.CharacterEntry.Public,
            equipment,
            result.CharacterEntry.Features.Pets,
            spawn);
    }
}
