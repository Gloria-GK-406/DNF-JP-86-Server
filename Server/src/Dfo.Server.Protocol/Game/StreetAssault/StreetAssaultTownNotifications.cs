using System.Collections.Immutable;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.DungeonSelection;
using Dfo.Server.Protocol.Game.Party;
using Dfo.Server.Protocol.Game.TownProjection;

namespace Dfo.Server.Protocol.Game.StreetAssault;

internal sealed record StreetAssaultObserverScene(long VisitId, IReadOnlyList<AreaUserPresence> OtherFighters);

internal sealed record StreetAssaultObserverFighter(TownParticipantEntryState Participant, StreetAssaultTownHealth Health);

internal sealed record StreetAssaultFlagChanged(TownAreaKey Area, StreetAssaultTownFlag Flag,
    IReadOnlyDictionary<SelectedSessionIdentity, StreetAssaultObserverScene> Observers,
    IReadOnlyList<StreetAssaultObserverFighter> Fighters) : INotification<StreetAssaultFlagChanged>;

internal sealed class StreetAssaultFlagChangedHandler(ITownAreaDomainService towns,
    ISelectedSessionDomainService sessions, ISelectedCharacterCurrentViewDomainService views)
    : INotificationHandler<StreetAssaultFlagChanged>
{
    private const byte FightingUserState = 5;

    public async ValueTask<IReadOnlyList<IServerNetworkMessage>> ComposeAsync(NotificationRecipient recipient,
        StreetAssaultFlagChanged notification, CancellationToken ct)
    {
        if (recipient.ExpectedSession is not { } session || !notification.Observers.TryGetValue(session, out var scene)
            || towns.Find(recipient.CharacterId) is not { SharesTownPresence: true } observer
            || observer.Session != session || observer.Area != notification.Area || observer.VisitId != scene.VisitId)
            return [];

        var flag = notification.Flag;
        if (notification.Fighters.Count == 0) return [flag];

        var roster = await ReadRosterAsync(observer, scene.OtherFighters, ct).ConfigureAwait(false);
        var fighterIds = notification.Fighters.Select(fighter => fighter.Health.UserId).ToImmutableArray();
        if (flag.Position is null)
            return roster is null ? [flag] : [new UserStateNotification(fighterIds, TownReturnProjection.StandingInTown), roster, flag];
        if (roster is null) return [];

        var frames = new List<IGameServerMessage>();
        foreach (var fighter in notification.Fighters)
            TownPresenceMessages.AddCharacter(frames, fighter.Participant);
        frames.Add(roster with { Users = [.. roster.Users, .. flag.Fighters] });
        frames.Add(new UserStateNotification(fighterIds, FightingUserState));
        frames.AddRange(notification.Fighters.Select(fighter => fighter.Health));
        frames.Add(flag);
        return frames;
    }

    private async ValueTask<AreaUsersNotification?> ReadRosterAsync(TownAreaMember observer,
        IReadOnlyList<AreaUserPresence> otherFighters, CancellationToken ct)
    {
        if (towns.Find(observer.Area) is not { } area
            || await views.TryLoadAsync(observer.Session, ct).ConfigureAwait(false) is not { } own) return null;
        var peers = await TownArrivalProjection.TownVisibleParticipantsAsync(sessions, views, area, observer.Session, ct)
            .ConfigureAwait(false);
        return new AreaUsersNotification(area.Key.TownId, area.Key.AreaId,
            [TownPresenceMessages.Presence(TownReturnProjection.Participant(own, observer.Position)),
                .. peers.Select(peer => TownPresenceMessages.Presence(peer.Participant)), .. otherFighters]);
    }
}

internal sealed record StreetAssaultObserverHealthChanged(StreetAssaultTownHealth Health)
    : INotification<StreetAssaultObserverHealthChanged>;

internal sealed class StreetAssaultObserverHealthChangedHandler : INotificationHandler<StreetAssaultObserverHealthChanged>
{
    public ValueTask<IReadOnlyList<IServerNetworkMessage>> ComposeAsync(NotificationRecipient recipient,
        StreetAssaultObserverHealthChanged notification, CancellationToken ct) =>
        ValueTask.FromResult<IReadOnlyList<IServerNetworkMessage>>([notification.Health]);
}
