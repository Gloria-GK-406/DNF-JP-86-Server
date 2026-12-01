using System.Buffers.Binary;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.TownProjection;
using Microsoft.Extensions.Configuration;

namespace Dfo.Server.Protocol.Game.StreetAssault;

internal sealed record StreetAssaultTownFlag(uint BattleId, (ushort X, ushort Y)? Position,
    IReadOnlyList<AreaUserPresence> Fighters) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameStreetAssaultTownFlag;
}

internal sealed class StreetAssaultTownFlagEncoder : GameNotiMessageEncoder<StreetAssaultTownFlag>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(StreetAssaultTownFlag message)
    {
        var body = new byte[message.Position.HasValue ? 13 + 3 * message.Fighters.Count : 7];
        BinaryPrimitives.WriteUInt16LittleEndian(body, 1);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(2), message.BattleId);
        if (message.Position is { } position)
        {
            body[6] = 1;
            BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(7), position.X);
            BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(9), position.Y);
            BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(11), (ushort)message.Fighters.Count);
            var offset = 13;
            foreach (var fighter in message.Fighters)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(offset), fighter.WireUserId);
                body[offset + 2] = fighter.Direction;
                offset += 3;
            }
        }
        return OnePayload(message, body);
    }
}

internal sealed record StreetAssaultTownHealth(ushort UserId, byte Percent) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameStreetAssaultTownHealth;
}

internal sealed class StreetAssaultTownHealthEncoder : GameNotiMessageEncoder<StreetAssaultTownHealth>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(StreetAssaultTownHealth message)
    {
        var body = new byte[6];
        BinaryPrimitives.WriteUInt16LittleEndian(body, message.UserId);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(2), message.Percent);
        return OnePayload(message, body);
    }
}

// This is client delivery state on the gameplay executor. It never grants town or battle membership.
internal sealed class StreetAssaultTownFlags(IConfiguration configuration, ITownAreaDomainService towns,
    ISelectedSessionDomainService sessions, ISelectedCharacterCurrentViewDomainService views, ICommandProjections projections)
{
    private const int FlagSideDistance = 130;
    private const int FlagSideDepth = 10;
    private readonly bool enabled = bool.TryParse(configuration["StreetAssault:TownFlagProbeEnabled"], out var value) && value;
    private readonly bool healthEnabled = bool.TryParse(configuration["StreetAssault:TownObserverHealthProbeEnabled"], out var health) && health;
    private readonly Dictionary<uint, Flag> active = [];

    internal async ValueTask ShowAsync(StreetAssaultBattle battle, CancellationToken ct)
    {
        if (!enabled) return;
        var origin = battle.Inviter.Position;
        var center = healthEnabled
            ? ((ushort)Math.Clamp((int)origin.X, FlagSideDistance, short.MaxValue - FlagSideDistance),
                (ushort)Math.Clamp((int)origin.Y, 0, short.MaxValue - FlagSideDepth))
            : ((ushort)Math.Max(0, (int)origin.X), (ushort)Math.Max(0, (int)origin.Y));
        var flag = new Flag(battle, center, healthEnabled ? await LoadFightersAsync(battle, center, ct).ConfigureAwait(false) : []);
        active.Add(battle.Id, flag);
        await PublishToNewObserversAsync(flag, ct).ConfigureAwait(false);
    }

    internal async ValueTask RefreshAsync(CancellationToken ct)
    {
        foreach (var flag in active.Values)
            await PublishToNewObserversAsync(flag, ct).ConfigureAwait(false);
    }

    internal async ValueTask RemoveAsync(uint battleId, CancellationToken ct)
    {
        if (!active.Remove(battleId, out var flag)) return;
        var remove = new StreetAssaultTownFlag(battleId, null, []);
        var observers = Observers(flag.Battle).Where(flag.HasObserved).ToArray();
        if (observers.Length > 0)
            _ = await ProjectFlagAsync(flag, remove, observers, ct).ConfigureAwait(false);
    }

    internal async ValueTask<bool> ReportHealthAsync(uint battleId, SelectedSessionIdentity sender, byte percent,
        CancellationToken ct)
    {
        if (!active.TryGetValue(battleId, out var flag)
            || flag.Fighters.SingleOrDefault(fighter => fighter.Session == sender) is not { } owner
            || owner.Percent == percent) return false;

        owner.Percent = percent;
        var audience = Observers(flag.Battle).Where(flag.HasObserved).Select(observer => observer.Session).ToArray();
        if (audience.Length > 0)
            _ = await projections.ProjectAsync(new NotificationAudience.TheseSessions(audience),
                new StreetAssaultObserverHealthChanged(owner.Health), ct).ConfigureAwait(false);
        return true;
    }

    internal IReadOnlyList<IServerNetworkMessage> PreserveObservedFighters(NotificationRecipient recipient,
        IReadOnlyList<IServerNetworkMessage> messages)
    {
        if (!healthEnabled || active.Count == 0 || towns.Find(recipient.CharacterId) is not { SharesTownPresence: true } observer
            || observer.Session.ConnectionId != recipient.ConnectionId
            || (recipient.ExpectedSession is { } expected && observer.Session != expected)) return messages;

        var fighters = ObservedFighters(observer).ToArray();
        if (fighters.Length == 0) return messages;

        var composed = new List<IServerNetworkMessage>(messages.Count + fighters.Length);
        foreach (var message in messages)
        {
            if (message is AreaUsersNotification roster && roster.TownId == observer.Area.TownId && roster.AreaId == observer.Area.AreaId)
            {
                composed.Add(WithFighters(roster, fighters));
                composed.AddRange(fighters.Select(fighter => fighter.Health));
            }
            else
                composed.Add(message);
        }
        return composed;
    }

    private async ValueTask PublishToNewObserversAsync(Flag flag, CancellationToken ct)
    {
        var observers = Observers(flag.Battle).ToArray();
        var present = observers.Select(observer => observer.Session).ToHashSet();
        foreach (var session in flag.Visits.Keys.Where(session => !present.Contains(session)).ToArray())
            flag.Visits.Remove(session);

        var newcomers = observers.Where(observer => !flag.HasObserved(observer)).ToArray();
        if (newcomers.Length == 0) return;
        var delivery = await ProjectFlagAsync(flag, flag.Create, newcomers, ct).ConfigureAwait(false);
        var accepted = delivery.Attempts.Where(attempt => attempt.RegistrationAccepted)
            .Select(attempt => attempt.CharacterId).ToHashSet();
        foreach (var observer in newcomers.Where(observer => accepted.Contains(observer.CharacterId)))
            flag.Visits[observer.Session] = observer.VisitId;
    }

    private ValueTask<NotificationDelivery> ProjectFlagAsync(Flag flag, StreetAssaultTownFlag message,
        IReadOnlyList<TownAreaMember> observers, CancellationToken ct)
    {
        var scenes = observers.ToDictionary(observer => observer.Session, observer =>
            new StreetAssaultObserverScene(observer.VisitId,
                flag.Fighters.Length == 0 ? [] : [.. ObservedFighters(observer).Select(fighter => fighter.Presence)]));
        return projections.ProjectAsync(new NotificationAudience.TheseSessions([.. observers.Select(observer => observer.Session)]),
            new StreetAssaultFlagChanged(flag.Battle.Area, message, scenes,
                [.. flag.Fighters.Select(fighter => new StreetAssaultObserverFighter(fighter.Participant, fighter.Health))]), ct);
    }

    private async ValueTask<Fighter[]> LoadFightersAsync(StreetAssaultBattle battle, (ushort X, ushort Y) center,
        CancellationToken ct)
    {
        var inviter = await views.TryLoadAsync(battle.Inviter.Session, ct).ConfigureAwait(false);
        var invitee = await views.TryLoadAsync(battle.Invitee.Session, ct).ConfigureAwait(false);
        if (inviter is null || invitee is null) return [];
        return
        [
            new(battle.Inviter.Session, TownReturnProjection.Participant(inviter, AtFlagSide(battle.Inviter.Position, center, -FlagSideDistance, 6))),
            new(battle.Invitee.Session, TownReturnProjection.Participant(invitee, AtFlagSide(battle.Invitee.Position, center, FlagSideDistance, 4))),
        ];
    }

    private static CharacterPositionState AtFlagSide(CharacterPositionState original, (ushort X, ushort Y) center,
        int xOffset, byte direction) =>
        original with { X = (short)(center.X + xOffset), Y = (short)(center.Y + FlagSideDepth), Direction = direction };

    private IEnumerable<Fighter> ObservedFighters(TownAreaMember observer) =>
        active.Values.Where(flag => flag.Battle.Area == observer.Area && flag.HasObserved(observer))
            .SelectMany(flag => flag.Fighters);

    private static AreaUsersNotification WithFighters(AreaUsersNotification roster, IReadOnlyList<Fighter> fighters) =>
        roster with { Users = [.. roster.Users, .. fighters.Select(fighter => fighter.Presence)] };

    private IEnumerable<TownAreaMember> Observers(StreetAssaultBattle battle) =>
        (towns.Find(battle.Area)?.Members ?? []).Where(member => member.SharesTownPresence
            && member.Session != battle.Inviter.Session && member.Session != battle.Invitee.Session
            && sessions.IsInWorld(member.Session));

    private sealed class Flag(StreetAssaultBattle battle, (ushort X, ushort Y) center, Fighter[] fighters)
    {
        public StreetAssaultBattle Battle { get; } = battle;
        public StreetAssaultTownFlag Create { get; } = new(battle.Id, center, [.. fighters.Select(fighter => fighter.Presence)]);
        public Dictionary<SelectedSessionIdentity, long> Visits { get; } = [];
        public Fighter[] Fighters { get; } = fighters;
        public bool HasObserved(TownAreaMember observer) =>
            Visits.TryGetValue(observer.Session, out var visit) && visit == observer.VisitId;
    }

    private sealed class Fighter(SelectedSessionIdentity session, TownParticipantEntryState participant)
    {
        public SelectedSessionIdentity Session { get; } = session;
        public TownParticipantEntryState Participant { get; } = participant;
        public AreaUserPresence Presence { get; } = TownPresenceMessages.Presence(participant);
        public byte Percent { get; set; } = 100;
        public StreetAssaultTownHealth Health => new(Session.WireUserId, Percent);
    }
}
