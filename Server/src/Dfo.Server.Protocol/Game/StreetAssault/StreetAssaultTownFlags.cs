using System.Buffers.Binary;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.Party;
using Microsoft.Extensions.Configuration;

namespace Dfo.Server.Protocol.Game.StreetAssault;

internal sealed record StreetAssaultTownFlag(uint BattleId, (ushort X, ushort Y)? Position) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameStreetAssaultTownFlag;
}

internal sealed class StreetAssaultTownFlagEncoder : GameNotiMessageEncoder<StreetAssaultTownFlag>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(StreetAssaultTownFlag message)
    {
        var body = new byte[message.Position.HasValue ? 13 : 7];
        BinaryPrimitives.WriteUInt16LittleEndian(body, 1);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(2), message.BattleId);
        if (message.Position is { } position)
        {
            body[6] = 1;
            BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(7), position.X);
            BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(9), position.Y);
            // The fighter-facing list is empty: this projection only creates a town object.
        }
        return OnePayload(message, body);
    }
}

// This is client delivery state on the gameplay executor. It never grants town or battle membership.
internal sealed class StreetAssaultTownFlags(IConfiguration configuration, ITownAreaDomainService towns,
    ISelectedSessionDomainService sessions, IGameCommandOutbox outbox)
{
    private readonly bool enabled = bool.TryParse(configuration["StreetAssault:TownFlagProbeEnabled"], out var value) && value;
    private readonly Dictionary<uint, Flag> active = [];

    internal async ValueTask ShowAsync(StreetAssaultBattle battle, CancellationToken ct)
    {
        if (!enabled) return;
        var flag = new Flag(battle);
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
        var remove = new StreetAssaultTownFlag(battleId, null);
        foreach (var observer in Observers(flag.Battle))
        {
            if (flag.Visits.TryGetValue(observer.Session, out var visit) && visit == observer.VisitId)
                await StreetAssaultWire.SendAsync(sessions, outbox, observer.Session, ct, remove).ConfigureAwait(false);
        }
    }

    private async ValueTask PublishToNewObserversAsync(Flag flag, CancellationToken ct)
    {
        var observers = Observers(flag.Battle).ToArray();
        var present = observers.Select(observer => observer.Session).ToHashSet();
        foreach (var session in flag.Visits.Keys.Where(session => !present.Contains(session)).ToArray())
            flag.Visits.Remove(session);

        foreach (var observer in observers)
        {
            if (flag.Visits.TryGetValue(observer.Session, out var visit) && visit == observer.VisitId) continue;
            await StreetAssaultWire.SendAsync(sessions, outbox, observer.Session, ct, flag.Create).ConfigureAwait(false);
            flag.Visits[observer.Session] = observer.VisitId;
        }
    }

    private IEnumerable<TownAreaMember> Observers(StreetAssaultBattle battle) =>
        (towns.Find(battle.Area)?.Members ?? []).Where(member => member.SharesTownPresence
            && member.Session != battle.Inviter.Session && member.Session != battle.Invitee.Session
            && sessions.IsInWorld(member.Session));

    private sealed class Flag(StreetAssaultBattle battle)
    {
        public StreetAssaultBattle Battle { get; } = battle;
        public StreetAssaultTownFlag Create { get; } = new(battle.Id,
            ((ushort)Math.Max(0, (int)battle.Inviter.Position.X), (ushort)Math.Max(0, (int)battle.Inviter.Position.Y)));
        public Dictionary<SelectedSessionIdentity, long> Visits { get; } = [];
    }
}
