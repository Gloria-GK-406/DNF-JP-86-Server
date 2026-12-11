using Dfo.Server.Protocol.Game.QuestClearCoupon;
using Dfo.Server.Protocol.Game.UseStackable;
using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Protocol.Game.SendChat;

namespace Dfo.Server.Protocol.Game.LuckyBalloon;

public sealed record LuckyBalloonRequest(GameMessageMetadata Metadata, LuckyBalloonAction Action) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameLuckyBalloonAction;
}

internal sealed class LuckyBalloonDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        var action = new LuckyBalloonAction(LuckyBalloonActionKind.Invalid);
        if (body.Length == 22)
        {
            // A21 writes this packed region from its stack. Only the two initialized dwords are inputs.
            var kind = BinaryPrimitives.ReadInt32LittleEndian(body[14..]);
            var color = BinaryPrimitives.ReadInt32LittleEndian(body[18..]);
            action = kind switch
            {
                0 => new(LuckyBalloonActionKind.Throw, color),
                1 when color == 0 => new(LuckyBalloonActionKind.Reset),
                _ => action,
            };
        }
        return new LuckyBalloonRequest(metadata, action);
    }
}

internal sealed record LuckyBalloonAck(bool Success, bool BoardCompleted) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameLuckyBalloonAction;
}

internal sealed class LuckyBalloonAckEncoder : GameCmdMessageEncoder<LuckyBalloonAck>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(LuckyBalloonAck message) =>
        OnePayload(message, message.Success
            ? GameCmdEnvelope.Accept([0, 0, 0, 0, (byte)(message.BoardCompleted ? 1 : 0)])
            : GameCmdEnvelope.Refuse(0));
}

internal sealed record LuckyBalloonDartState(int Color, int Remaining) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameLuckyBalloonDartState;
}

internal sealed class LuckyBalloonDartStateEncoder : GameNotiMessageEncoder<LuckyBalloonDartState>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(LuckyBalloonDartState message)
    {
        var body = new byte[8];
        BinaryPrimitives.WriteInt32LittleEndian(body, message.Color);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(4), message.Remaining);
        return OnePayload(message, body);
    }
}

internal sealed record LuckyBalloonBoardMessage(LuckyBalloonState State) : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x049D;
    internal override byte[] EncodeBody()
    {
        // INTEGRATE_EVENT_DATA uses 160 bytes for its long form and event 2356 reads the first 96.
        var body = new byte[5 + 160];
        BinaryPrimitives.WriteInt32LittleEndian(body, LuckyBalloonEvent.Definition.EventId);
        body[4] = 1;
        for (var i = 0; i < State.Darts.Length; i++)
            BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(5 + 4 * i), State.Darts[i]);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(21), State.Resets);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(25), State.WeeklyClears);
        for (var i = 0; i < State.Cells.Length; i++)
        {
            var cell = State.Cells[i];
            body[37 + i] = (byte)(cell.Color + (cell.Popped ? 10 : 0) + (cell.Special ? 100 : 0));
        }
        return body;
    }
}

internal sealed class LuckyBalloonClientParticipant(ILuckyBalloonDomainService balloons) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(
        ManagedEventClientContext context, CancellationToken ct)
    {
        if (context is ManagedEventClientContext.TownReturn { OwnState: false }) return [];
        var state = await balloons.StateAsync(context.Session, context.At, ct).ConfigureAwait(false);
        if (state is null) return [];
        var anchor = context.Moment switch
        {
            ManagedEventClientMoment.Entry => ManagedEventClientAnchor.EntryAfterInformation,
            ManagedEventClientMoment.Refresh => ManagedEventClientAnchor.RefreshAfterInformation,
            ManagedEventClientMoment.TownReturn => ManagedEventClientAnchor.AfterTownReturn,
            _ => throw new ArgumentOutOfRangeException(nameof(context)),
        };
        return [new(anchor, [new LuckyBalloonBoardMessage(state)])];
    }
}

public sealed record GameLuckyBalloonCommand(NetworkDispatchContext Dispatch, LuckyBalloonRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

public sealed class LuckyBalloonHandler(ICommandBus commands)
    : ClientMessageHandler<LuckyBalloonRequest>, IProtocolCommandMessageHandler<GameLuckyBalloonCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, LuckyBalloonRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameLuckyBalloonCommand(context, message), ct).ConfigureAwait(false);
}

internal static class LuckyBalloonSliceRegistration
{
    internal static IServiceCollection AddLuckyBalloonSlice(this IServiceCollection services)
    {
        services.AddChatCommand<LuckyBalloonChat>();
        services.AddStackableUseOutcomeFrames<LuckyBalloonBoxFrames>();
        services.AddQuestClearCouponAction<LuckyBalloonBoxCoupon>();
        services.AddGameCmdMessageDecoder<LuckyBalloonDecoder>(ClientMessageType.GameLuckyBalloonAction);
        services.AddGameCmdMessageEncoder<LuckyBalloonAck, LuckyBalloonAckEncoder>();
        services.AddGameNotiMessageEncoder<LuckyBalloonDartState, LuckyBalloonDartStateEncoder>();
        services.AddGameNotiMessageEncoder<LuckyBalloonBoardMessage, GameNotiStateSynchronizationEncoder<LuckyBalloonBoardMessage>>();
        services.AddManagedEventClientParticipant<LuckyBalloonClientParticipant>(
            new(ManagedEventClientAnchor.EntryAfterInformation, 60),
            new(ManagedEventClientAnchor.RefreshAfterInformation, 60),
            new(ManagedEventClientAnchor.AfterTownReturn, 60));
        services.AddProtocolCommandHandler<GameLuckyBalloonCommand, bool, GameLuckyBalloonCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameLuckyBalloonAction, typeof(LuckyBalloonRequest)));
        services.RegisterProtocolMessageHandler<LuckyBalloonHandler, LuckyBalloonRequest, GameLuckyBalloonCommand>(
            ClientMessageType.GameLuckyBalloonAction);
        return services;
    }
}
