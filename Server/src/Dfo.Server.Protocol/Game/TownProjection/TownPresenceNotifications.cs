using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.DungeonSelection;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Protocol.Game.StreetAssault;

namespace Dfo.Server.Protocol.Game.TownProjection;

/// <summary>A character has become visible in the recipients' town area.</summary>
public sealed record TownParticipantPublished(TownPresenceSynchronizationState State)
    : INotification<TownParticipantPublished>
{
    internal bool IsAreaTransfer { get; init; }
}

/// <summary>A character left the recipients' area while remaining in town.</summary>
internal sealed record TownParticipantTransferred(UserAreaNotification Destination)
    : INotification<TownParticipantTransferred>;

internal sealed class TownParticipantTransferredHandler : INotificationHandler<TownParticipantTransferred>
{
    public ValueTask<IReadOnlyList<IServerNetworkMessage>> ComposeAsync(
        NotificationRecipient recipient,
        TownParticipantTransferred notification,
        CancellationToken cancellationToken) =>
        ValueTask.FromResult<IReadOnlyList<IServerNetworkMessage>>([notification.Destination]);
}

/// <summary>A visible character changed position inside the recipients' town area.</summary>
public sealed record TownPositionChanged(
    ushort WireUserId,
    short X,
    short Y,
    byte Direction,
    ushort Trailer) : INotification<TownPositionChanged>;

/// <summary>The authoritative occupants left in one area after its membership changed.</summary>
/// <remarks>
/// Full reconciliation is used when there is no simple town-to-town transfer to publish.
/// AREA_USERS also resets transient windows on the A21 client.
/// </remarks>
public sealed record TownAreaRosterReconciled(
    byte TownId,
    byte AreaId,
    IReadOnlyList<AreaUserPresence> RemainingUsers)
    : INotification<TownAreaRosterReconciled>;

internal sealed class TownParticipantPublishedHandler(IStreetAssaultTownObservationQueryDomainService observation,
    IPublicUpgradeRoomDomainService publicUpgrade)
    : INotificationHandler<TownParticipantPublished>
{
    public ValueTask<IReadOnlyList<IServerNetworkMessage>> ComposeAsync(
        NotificationRecipient recipient,
        TownParticipantPublished notification,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);
        var messages = TownPresenceMessages.ForExistingCharacter(notification.State, recipient.CharacterId,
            includeRoster: !notification.IsAreaTransfer && !TownPresenceMessages.IsInPublicUpgrade(publicUpgrade, recipient));
        return ValueTask.FromResult(TownPresenceMessages.PreserveObservedFighters(observation, recipient, messages));
    }
}

public sealed class TownPositionChangedHandler : INotificationHandler<TownPositionChanged>
{
    public ValueTask<IReadOnlyList<IServerNetworkMessage>> ComposeAsync(
        NotificationRecipient recipient,
        TownPositionChanged notification,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);
        return ValueTask.FromResult<IReadOnlyList<IServerNetworkMessage>>(
            [new UserPositionNotification(
                notification.WireUserId,
                notification.X,
                notification.Y,
                notification.Direction,
                notification.Trailer)]);
    }
}

internal sealed class TownAreaRosterReconciledHandler(IStreetAssaultTownObservationQueryDomainService observation)
    : INotificationHandler<TownAreaRosterReconciled>
{
    public ValueTask<IReadOnlyList<IServerNetworkMessage>> ComposeAsync(
        NotificationRecipient recipient,
        TownAreaRosterReconciled notification,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);
        IReadOnlyList<IServerNetworkMessage> messages =
            [new AreaUsersNotification(notification.TownId, notification.AreaId, notification.RemainingUsers)];
        return ValueTask.FromResult(TownPresenceMessages.PreserveObservedFighters(observation, recipient, messages));
    }
}

internal static class TownPresenceMessages
{
    // Keep the town scene behind an active reinforcement window. A21 can redraw it on AREA_USERS.
    internal static bool IsInPublicUpgrade(IPublicUpgradeRoomDomainService rooms, NotificationRecipient recipient) =>
        recipient.ExpectedSession is { } session && rooms.Find(session) is { } room && rooms.IsHere(room.Host);

    internal static IReadOnlyList<IServerNetworkMessage> PreserveObservedFighters(
        IStreetAssaultTownObservationQueryDomainService observation, NotificationRecipient recipient,
        IReadOnlyList<IServerNetworkMessage> messages)
    {
        if (recipient.ExpectedSession is not { } session) return messages;
        var composed = new List<IServerNetworkMessage>(messages.Count);
        foreach (var message in messages)
        {
            if (message is not AreaUsersNotification roster
                || observation.ReadFor(session, roster.TownId, roster.AreaId) is not { Count: > 0 } fighters)
            {
                composed.Add(message);
                continue;
            }

            composed.Add(roster with { Users = [.. roster.Users, .. fighters.Select(fighter =>
                new AreaUserPresence(SelectedSessionIdentity.ToWireUserId(fighter.CharacterId),
                    fighter.Position.X, fighter.Position.Y, fighter.Position.Direction, fighter.Position.AreaState))] });
            composed.AddRange(fighters.Select(fighter =>
                new StreetAssaultTownHealth(SelectedSessionIdentity.ToWireUserId(fighter.CharacterId), fighter.HealthPercent)));
        }
        return composed;
    }

    public static IReadOnlyList<IGameServerMessage> ForNewcomer(
        TownPresenceSynchronizationState state)
    {
        var messages = new List<IGameServerMessage>((state.ExistingCharacters.Count * 4) + 1);
        foreach (var character in state.ExistingCharacters)
            AddCharacter(messages, character);
        messages.Add(AreaRoster(state));
        foreach (var character in state.ExistingCharacters)
            AddActiveAppearanceRefresh(messages, character);
        return messages;
    }

    public static IReadOnlyList<IServerNetworkMessage> ForExistingCharacter(
        TownPresenceSynchronizationState state,
        CharacterId recipientCharacterId,
        bool includeRoster = true)
    {
        var messages = new List<IGameServerMessage>(5);
        AddCharacter(messages, state.Newcomer);
        if (includeRoster) messages.Add(AreaRoster(state, recipientCharacterId));
        AddActiveAppearanceRefresh(messages, state.Newcomer);
        return messages;
    }

    internal static void AddCharacter(
        ICollection<IGameServerMessage> messages,
        TownParticipantEntryState participant)
    {
        var wireUserId = SelectedSessionIdentity.ToWireUserId(
            participant.Character.Identity.CharacterId);
        messages.Add(CurrentState(participant));
        messages.Add(new TownReadyStateMessage(participant.Character.Identity.CharacterId,
            participant.Public.ActiveGuildMedalAura ?? Dfo.Server.Data.Guilds.GuildMedalAura.None));
        messages.Add(new UserVisibilityMessage(
            wireUserId,
            participant.Public.Display?.VisibilityBits ?? checked((byte)participant.Public.VisibilityBits)));
        messages.Add(new UserAreaNotification(
            wireUserId,
            participant.Spawn,
            participant.Spawn.AreaId));
    }

    private static void AddActiveAppearanceRefresh(
        ICollection<IGameServerMessage> messages,
        TownParticipantEntryState participant)
    {
        // Mood and disguise rendering require an existing scene actor. The first
        // USERINFO seeds the actor, and this refresh follows AREA_USERS.
        if (participant.Public.Condition.MoodValue != 0 || participant.Public.TownDisguise is not null)
            messages.Add(CurrentState(participant));
    }

    private static CurrentUserStateMessage CurrentState(TownParticipantEntryState participant) =>
        new(participant.Character, participant.Public, participant.Equipment, participant.Pets);

    private static AreaUsersNotification AreaRoster(TownPresenceSynchronizationState state)
    {
        var roster = new List<AreaUserPresence>(state.ExistingCharacters.Count + 1)
        {
            Presence(state.Newcomer),
        };
        roster.AddRange(state.ExistingCharacters.Select(Presence));
        return new AreaUsersNotification(state.TownId, state.AreaId, roster);
    }

    private static AreaUsersNotification AreaRoster(
        TownPresenceSynchronizationState state,
        CharacterId firstCharacterId)
    {
        var all = state.ExistingCharacters.Prepend(state.Newcomer).ToArray();
        var first = all.SingleOrDefault(value =>
            value.Character.Identity.CharacterId == firstCharacterId)
            ?? throw new InvalidDataException(
                $"Town notification recipient {firstCharacterId.Value} is not in its roster.");
        var roster = new List<AreaUserPresence>(all.Length) { Presence(first) };
        roster.AddRange(all
            .Where(value => value.Character.Identity.CharacterId != firstCharacterId)
            .Select(Presence));
        return new AreaUsersNotification(state.TownId, state.AreaId, roster);
    }

    internal static AreaUserPresence Presence(TownParticipantEntryState participant) =>
        new(
            SelectedSessionIdentity.ToWireUserId(participant.Character.Identity.CharacterId),
            participant.Spawn.X,
            participant.Spawn.Y,
            participant.Spawn.Direction,
            participant.Spawn.AreaState);
}
