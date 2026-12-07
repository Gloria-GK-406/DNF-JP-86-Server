using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.PhoenixWeapon;

internal enum PhoenixRewardGroup { Level = 1, Clear = 2, Upgrade = 3 }

internal sealed record PhoenixLevelRewardRequest(GameMessageMetadata Metadata, int Tier, PhoenixRewardGroup Group) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GamePhoenixLevelReward;
}

internal sealed class PhoenixLevelRewardDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage? Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        // The client initializes only the two trailing i32 values.
        if (body.Length != 22) return null;
        var group = (PhoenixRewardGroup)BinaryPrimitives.ReadInt32LittleEndian(body[14..]);
        var tier = BinaryPrimitives.ReadInt32LittleEndian(body[18..]);
        return group switch
        {
            PhoenixRewardGroup.Level when tier is >= 0 and < IPhoenixWeaponDefinitionSource.TierCount => new PhoenixLevelRewardRequest(metadata, tier, group),
            PhoenixRewardGroup.Clear when tier is >= 0 and < IPhoenixWeaponDefinitionSource.ClearTierCount => new PhoenixLevelRewardRequest(metadata, tier, group),
            PhoenixRewardGroup.Upgrade when tier == 0 => new PhoenixLevelRewardRequest(metadata, tier, group),
            _ => null,
        };
    }
}

internal sealed record PhoenixLevelRewardAck(PhoenixLevelRewardOutcome Outcome) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GamePhoenixLevelReward;
}

internal sealed class PhoenixLevelRewardAckEncoder : GameCmdMessageEncoder<PhoenixLevelRewardAck>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(PhoenixLevelRewardAck message)
    {
        // A21 shows one of three messages using the i32 inside a successful CMD envelope.
        var status = message.Outcome switch
        {
            PhoenixLevelRewardOutcome.Granted => 0,
            PhoenixLevelRewardOutcome.AlreadyClaimed => 1,
            PhoenixLevelRewardOutcome.Ineligible => 2,
            _ => throw new ArgumentOutOfRangeException(nameof(message)),
        };
        Span<byte> body = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(body, status);
        return OnePayload(message, GameCmdEnvelope.Accept(body));
    }
}

internal sealed record PhoenixLevelRewardCommand(NetworkDispatchContext Dispatch, PhoenixLevelRewardRequest Input)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class PhoenixLevelRewardHandler(ICommandBus commands)
    : ClientMessageHandler<PhoenixLevelRewardRequest>, IProtocolCommandMessageHandler<PhoenixLevelRewardCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, PhoenixLevelRewardRequest message,
        CancellationToken ct) =>
        _ = await commands.SendAsync(new PhoenixLevelRewardCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class PhoenixLevelRewardCommandHandler(ISelectedSessionDomainService sessions, IPhoenixWeaponDomainService activity,
    ICommandWorkUnits units, IGameCommandOutbox outbox, TimeProvider clock) : ICommandHandler<PhoenixLevelRewardCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, PhoenixLevelRewardCommand command, CancellationToken ct)
    {
        var connection = command.Dispatch.Connection;
        var metadata = command.Input.Metadata;
        if (GameRequestFreshness.IsStale(metadata) || !sessions.TryGetInWorld(connection.ConnectionId, out var session)
            || session.ListenerPort != connection.ListenerPort) return false;

        var at = clock.GetUtcNow();
        var result = await units.WriteAsync(execution, new("PhoenixLevelReward", [new(session, connection, metadata)]),
            (_, token) => command.Input.Group switch
            {
                PhoenixRewardGroup.Level => activity.ClaimLevelAsync(session, command.Input.Tier, at, token),
                PhoenixRewardGroup.Clear => activity.ClaimClearAsync(session, command.Input.Tier, at, token),
                PhoenixRewardGroup.Upgrade => activity.ClaimUpgradeRewardAsync(session, at, token),
                _ => throw new ArgumentOutOfRangeException(nameof(command)),
            }, ct).ConfigureAwait(false);
        List<IGameServerMessage> messages = [new PhoenixLevelRewardAck(result.Outcome)];
        if (result.Panel is { } panel) messages.Add(new PhoenixWeaponPanelMessage(panel));
        await outbox.RegisterSessionExplicitAsync(session, new(messages, []), ct).ConfigureAwait(false);
        return result.Outcome == PhoenixLevelRewardOutcome.Granted;
    }
}
