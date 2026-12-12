using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.SendChat;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.DiceBoard;

internal sealed record DiceBoardNativeRequest(GameMessageMetadata Metadata, ClientMessageType MessageType) : IClientNetworkMessage;

internal sealed class DiceBoardNativeDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage? Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        var type = (ClientMessageType)((metadata.Selector << 16) | metadata.Type);
        var valid = type switch
        {
            ClientMessageType.GameDiceBoardInfo or ClientMessageType.GameDiceBoardExit => body.IsEmpty,
            // A21 sends a byte from the dice UI. The server decides which roll allowance to consume.
            ClientMessageType.GameDiceBoardRoll => body.Length == 1,
            _ => false,
        };
        return valid ? new DiceBoardNativeRequest(metadata, type) : null;
    }
}

internal sealed record DiceBoardNativeReply(ServerMessageType MessageType, DiceBoardResult Result) : IGameCmdMessage;

internal sealed class DiceBoardNativeEncoder : GameCmdMessageEncoder<DiceBoardNativeReply>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(DiceBoardNativeReply message) =>
        OnePayload(message, Encode(message.Result));

    private static byte[] Encode(DiceBoardResult result)
    {
        if (result is { Status: DiceBoardStatus.Ready, View: { } view })
        {
            var body = new byte[17];
            body[0] = 1;
            BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(1), (ushort)Math.Min(view.Laps, ushort.MaxValue));
            BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(3), (ushort)view.Allowance);
            BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(5), (ushort)view.Rolls);
            BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(7), (ushort)view.Position);
            // The final u32 drives the native milestone display.
            BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(13), (uint)view.Laps);
            return body;
        }

        if (result is { Status: DiceBoardStatus.Rolled, View: { } after, Roll: { } roll })
        {
            var body = new byte[9];
            body[0] = 1;
            body[1] = (byte)roll.First;
            body[2] = (byte)roll.Second;
            BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(3), (ushort)after.Rolls);
            BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(5), (uint)after.Laps);
            return body;
        }

        // A21's shared failure decoder accepts the two-byte failure envelope.
        return [0, 9];
    }
}

internal sealed record DiceBoardNativeCommand(NetworkDispatchContext Dispatch, DiceBoardNativeRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class DiceBoardNativeHandler(ICommandBus commands)
    : ClientMessageHandler<DiceBoardNativeRequest>, IProtocolCommandMessageHandler<DiceBoardNativeCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, DiceBoardNativeRequest message,
        CancellationToken ct) =>
        _ = await commands.SendAsync(new DiceBoardNativeCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class DiceBoardNativeCommandHandler(ISelectedSessionDomainService sessions, IDiceBoardDomainService game,
    ICommandWorkUnits units, IGameCommandOutbox outbox) : ICommandHandler<DiceBoardNativeCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, DiceBoardNativeCommand command, CancellationToken ct)
    {
        var input = command.Input;
        var connection = command.Dispatch.Connection;
        if (GameRequestFreshness.IsStale(input.Metadata)
            || !sessions.TryGetInWorld(connection.ConnectionId, out var session)) return false;

        var action = input.MessageType switch
        {
            ClientMessageType.GameDiceBoardInfo => DiceBoardAction.Show,
            ClientMessageType.GameDiceBoardRoll => DiceBoardAction.NativeRoll,
            ClientMessageType.GameDiceBoardExit => DiceBoardAction.Leave,
            _ => throw new ArgumentOutOfRangeException(nameof(command)),
        };
        var work = new CommandWorkUnitDeclaration("DiceBoard", [new(session, connection, input.Metadata)]);
        var result = await units.WriteAsync(execution, work,
            (_, token) => game.PlayAsync(session, action, null, token), ct).ConfigureAwait(false);
        if (action == DiceBoardAction.Leave) return result.Status == DiceBoardStatus.Left;

        var type = action == DiceBoardAction.Show ? ServerMessageType.GameDiceBoardInfo : ServerMessageType.GameDiceBoardRoll;
        var reply = new DiceBoardNativeReply(type, result);
        IReadOnlyList<IGameServerMessage> frames = result.Roll is { } roll
            ? [reply, new GameServerNoticeMessage($"[Dice] {FormatRoll(roll)}", GameServerNoticeModes.ChatLine)]
            : [reply];
        await outbox.RegisterSessionExplicitAsync(session, new(frames, []), ct).ConfigureAwait(false);
        return result.Status is DiceBoardStatus.Ready or DiceBoardStatus.Rolled;
    }

    private static string FormatRoll(DiceBoardRoll roll)
    {
        var effect = roll.Tile switch
        {
            DiceBoardTile.Gold => " Gold tile.",
            DiceBoardTile.ExtraRoll => " Extra roll +1.",
            DiceBoardTile.KakunRequest => " Moved to the flower shop.",
            _ => "",
        };
        var lap = roll.CompletedLap ? " Lap completed." : "";
        var mail = roll.MailedGold > 0 ? FormattableString.Invariant($" Mailed {roll.MailedGold} gold.") : "";
        return FormattableString.Invariant($"Rolled {roll.First}+{roll.Second}.{effect}{lap}{mail}");
    }
}

internal static class DiceBoardNativeRegistration
{
    internal static void AddDiceBoardSlice(this IServiceCollection services)
    {
        ClientMessageType[] types = [ClientMessageType.GameDiceBoardInfo, ClientMessageType.GameDiceBoardRoll,
            ClientMessageType.GameDiceBoardExit];
        services.AddProtocolCommandHandler<DiceBoardNativeCommand, bool, DiceBoardNativeCommandHandler>(
            [..types.Select(type => new ProtocolCommandMessageBinding(type, typeof(DiceBoardNativeRequest)))]);
        foreach (var type in types)
        {
            services.AddGameCmdMessageDecoder<DiceBoardNativeDecoder>(type);
            services.RegisterProtocolMessageHandler<DiceBoardNativeHandler, DiceBoardNativeRequest, DiceBoardNativeCommand>(type);
        }

        services.AddGameCmdMessageEncoder<DiceBoardNativeReply, DiceBoardNativeEncoder>();
    }
}
