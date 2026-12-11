using Dfo.Server.Protocol.Game.QuestClearCoupon;
using Dfo.Server.Protocol.Game.UseStackable;
using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Protocol.Game.SendChat;

namespace Dfo.Server.Protocol.Game.Bingo;

internal sealed record BingoNativeRequest(GameMessageMetadata Metadata, ClientMessageType MessageType,
    BingoNativeAction Action, uint Operand) : IClientNetworkMessage;

internal sealed class BingoNativeDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage? Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        var type = (ClientMessageType)((metadata.Selector << 16) | metadata.Type);
        return (type, body.Length) switch
        {
            (ClientMessageType.GameBingoMark, 1) => new BingoNativeRequest(metadata, type, BingoNativeAction.Open, body[0]),
            (ClientMessageType.GameBingoQuiz, 4) => new BingoNativeRequest(metadata, type, BingoNativeAction.Quiz,
                BinaryPrimitives.ReadUInt32LittleEndian(body)),
            (ClientMessageType.GameBingoReward, 0) => new BingoNativeRequest(metadata, type, BingoNativeAction.Claim, 0),
            (ClientMessageType.GameBingoReset, 0) => new BingoNativeRequest(metadata, type, BingoNativeAction.Reset, 0),
            _ => null,
        };
    }
}

internal sealed record BingoNativeReply(ClientMessageType RequestType, BingoNativeAction Action, BingoNativeResult Result)
    : IGameCmdMessage
{
    public ServerMessageType MessageType => RequestType switch
    {
        ClientMessageType.GameBingoMark => ServerMessageType.GameBingoMark,
        ClientMessageType.GameBingoQuiz => ServerMessageType.GameBingoQuiz,
        ClientMessageType.GameBingoReward => ServerMessageType.GameBingoReward,
        ClientMessageType.GameBingoReset => ServerMessageType.GameBingoReset,
        _ => throw new ArgumentOutOfRangeException(nameof(RequestType)),
    };
}

internal sealed class BingoNativeReplyEncoder : GameCmdMessageEncoder<BingoNativeReply>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(BingoNativeReply message) =>
        OnePayload(message, Encode(message.Action, message.Result));

    private static byte[] Encode(BingoNativeAction action, BingoNativeResult result)
    {
        if (result.View is not { } view || result.Status != BingoNativeStatus.Ok)
            return [0, result.Status == BingoNativeStatus.WrongAnswer ? (byte)0x0E : (byte)0x13];
        switch (action)
        {
            case BingoNativeAction.Open:
                var opened = new byte[11];
                opened[0] = 1;
                BingoNativeFrames.WriteCounts(opened.AsSpan(1), view.BoxCounts);
                return opened;
            case BingoNativeAction.Quiz:
                var quiz = new byte[1 + sizeof(uint) + BingoNativeContent.CellCount];
                quiz[0] = 1;
                BingoNativeFrames.WriteMarks(quiz.AsSpan(1), view.Progress.Marks);
                return quiz;
            case BingoNativeAction.Reset:
                return [1, view.AvailableResets, 0];
            default:
                return [1];
        }
    }
}

internal sealed record BingoNativeSnapshotMessage(BingoNativeView State) : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x01C5;

    internal override byte[] EncodeBody()
    {
        var body = new byte[103];
        body[0] = State.Progress.BoardKey;
        BingoNativeFrames.WriteMarks(body.AsSpan(1), State.Progress.Marks);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(86), State.ResetClearRequirement);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(88), (ushort)State.Progress.Clears);
        body[90] = State.AvailableResets;
        // Offset 91 is still unassigned.
        body[92] = State.Progress.ClaimedThrough >= BingoNativeContent.RewardStages ? (byte)1 : (byte)0;
        BingoNativeFrames.WriteCounts(body.AsSpan(93), State.BoxCounts);
        return body;
    }
}

internal sealed record BingoNativeMarkMessage(byte Drawn, byte[] Marks, bool ShowCompletion = false) : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x01C6;

    internal override byte[] EncodeBody()
    {
        var body = new byte[1 + sizeof(uint) + BingoNativeContent.CellCount + sizeof(uint)];
        body[0] = Drawn;
        BingoNativeFrames.WriteMarks(body.AsSpan(1), Marks);
        // A21's post-mark animation needs this flag to enter the final reward state.
        if (ShowCompletion) BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(body.Length - sizeof(uint)), 1);
        return body;
    }
}

internal static class BingoNativeFrames
{
    internal const string ClaimHint = "数字解密已达成八线。请领取棋盘奖励，也可在附近聊天输入 !bingo claim。";

    internal static IGameServerMessage[] Opened(BingoNativeResult result) =>
        result is { View: { } state, Status: BingoNativeStatus.Ok, Drawn: > 0 }
            ? result.CompletionStart is not null ? Completion(result)
                : [new BingoNativeSnapshotMessage(state), new BingoNativeMarkMessage(result.Drawn, state.Progress.Marks)]
            : [];

    internal static IGameServerMessage[] Completion(BingoNativeResult result)
    {
        if (result is not { View: { } state, Status: BingoNativeStatus.Ok, CompletionStart: { } start })
            return [];
        // A full-board snapshot marks the A21 window finished before its animation can offer the claim.
        // Send the actual pre-completion board with current box counts, then introduce the new marks.
        return [.. PresentCompletion(state with { Progress = start.Progress, Lines = start.Lines }, state, result.Drawn),
            new GameServerNoticeMessage(ClaimHint, GameServerNoticeModes.ChatLine)];
    }

    internal static IGameServerMessage[] Synchronize(BingoNativeView state)
    {
        if (!state.RewardPending) return [new BingoNativeSnapshotMessage(state)];
        // A21 has no request when opening the HUD panel and treats a plain eight-line snapshot as claimed.
        // For an already earned reward, reconstruct only the visual transition; never alter durable marks.
        var start = state with { Progress = state.Progress with { Marks = new byte[BingoNativeContent.CellCount] }, Lines = 0 };
        return PresentCompletion(start, state, drawn: 0);
    }

    private static IGameServerMessage[] PresentCompletion(BingoNativeView start, BingoNativeView completed, byte drawn)
    {
        // A21 installs a mark's bits before opening a closed window. Open below eight lines,
        // then restore the idle state so the final mark starts a fresh completion animation.
        var before = new BingoNativeSnapshotMessage(start);
        return [before, new BingoNativeMarkMessage(0, start.Progress.Marks), before,
            new BingoNativeMarkMessage(drawn, completed.Progress.Marks, ShowCompletion: true)];
    }

    internal static void WriteMarks(Span<byte> target, byte[] marks)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(target, BingoNativeContent.CellCount);
        // The A21 bitset reader starts at the final character and assigns it cell bit zero.
        for (var i = 0; i < BingoNativeContent.CellCount; i++)
            target[sizeof(uint) + BingoNativeContent.CellCount - 1 - i] = marks[i] == 0 ? (byte)'0' : (byte)'1';
    }

    internal static void WriteCounts(Span<byte> target, ushort[] counts)
    {
        for (var i = 0; i < counts.Length; i++)
            BinaryPrimitives.WriteUInt16LittleEndian(target[(i * sizeof(ushort))..], counts[i]);
    }
}

internal sealed class BingoNativeClientParticipant(IBingoNativeDomainService game) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context,
        CancellationToken ct)
    {
        if (context is ManagedEventClientContext.CarriedItemsChanged items && !items.ItemIds.Any(BingoNativeContent.IsBox))
            return [];
        if (context is ManagedEventClientContext.TownReturn { OwnState: false }
            || await game.ViewAsync(context.Session, context.At, ct).ConfigureAwait(false) is not { } state)
            return [];
        var anchor = context.Moment switch
        {
            ManagedEventClientMoment.Entry => ManagedEventClientAnchor.EntryAfterInformation,
            ManagedEventClientMoment.Refresh => ManagedEventClientAnchor.RefreshAfterInformation,
            ManagedEventClientMoment.TownReturn => ManagedEventClientAnchor.AfterTownReturn,
            ManagedEventClientMoment.CarriedItemsChanged => ManagedEventClientAnchor.AfterCarriedItemsChanged,
            _ => throw new ArgumentOutOfRangeException(nameof(context)),
        };
        return [new(anchor, BingoNativeFrames.Synchronize(state))];
    }
}

internal sealed record BingoNativeCommand(NetworkDispatchContext Dispatch, BingoNativeRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class BingoNativeHandler(ICommandBus commands) : ClientMessageHandler<BingoNativeRequest>,
    IProtocolCommandMessageHandler<BingoNativeCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, BingoNativeRequest message,
        CancellationToken ct) => _ = await commands.SendAsync(new BingoNativeCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class BingoNativeCommandHandler(ISelectedSessionDomainService sessions, IBingoNativeDomainService game,
    ICommandWorkUnits units, IGameCommandOutbox outbox) : ICommandHandler<BingoNativeCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, BingoNativeCommand command, CancellationToken ct)
    {
        var input = command.Input;
        var connection = command.Dispatch.Connection;
        if (GameRequestFreshness.IsStale(input.Metadata) || !sessions.TryGetInWorld(connection.ConnectionId, out var session))
            return false;

        var result = await units.WriteAsync(execution, new("BingoNative", [new(session, connection, input.Metadata)],
                Footprint: CommandFootprintMode.NonRequest),
            (unit, token) => game.PlayAsync(session, input.Action, input.Operand, unit.Footprint, token), ct).ConfigureAwait(false);
        List<IGameServerMessage> frames = [new BingoNativeReply(input.MessageType, input.Action, result)];
        if (result.Inventory is { } inventory)
            frames.AddRange(GameInventoryDelivery.Notifications(inventory));
        if (input.Action == BingoNativeAction.Open)
            frames.AddRange(BingoNativeFrames.Opened(result));
        else if (result.CompletionStart is not null)
            frames.AddRange(BingoNativeFrames.Completion(result));
        else if (result.View is { } view)
            frames.Add(new BingoNativeSnapshotMessage(view));
        if (sessions.IsInWorld(session))
            await outbox.RegisterSessionExplicitAsync(session, new(frames, []), ct).ConfigureAwait(false);
        return result.Status == BingoNativeStatus.Ok;
    }
}

internal static class BingoNativeRegistration
{
    internal static void AddBingoNativeSlice(this IServiceCollection services)
    {
        services.AddQuestClearCouponAction<BingoBoxCoupon>();
        services.AddStackableUseOutcomeFrames<BingoBoxFrames>();
        services.AddChatCommand<BingoChat>();
        ClientMessageType[] types =
        [
            ClientMessageType.GameBingoMark, ClientMessageType.GameBingoQuiz,
            ClientMessageType.GameBingoReward, ClientMessageType.GameBingoReset,
        ];
        services.AddProtocolCommandHandler<BingoNativeCommand, bool, BingoNativeCommandHandler>(
            [..types.Select(type => new ProtocolCommandMessageBinding(type, typeof(BingoNativeRequest)))]);
        foreach (var type in types)
        {
            services.AddGameCmdMessageDecoder<BingoNativeDecoder>(type);
            services.RegisterProtocolMessageHandler<BingoNativeHandler, BingoNativeRequest, BingoNativeCommand>(type);
        }
        services.AddGameCmdMessageEncoder<BingoNativeReply, BingoNativeReplyEncoder>();
        services.AddGameNotiMessageEncoder<BingoNativeSnapshotMessage, GameNotiStateSynchronizationEncoder<BingoNativeSnapshotMessage>>();
        services.AddGameNotiMessageEncoder<BingoNativeMarkMessage, GameNotiStateSynchronizationEncoder<BingoNativeMarkMessage>>();
        services.AddManagedEventClientParticipant<BingoNativeClientParticipant>(
            new(ManagedEventClientAnchor.EntryAfterInformation, 96), new(ManagedEventClientAnchor.RefreshAfterInformation, 96),
            new(ManagedEventClientAnchor.AfterTownReturn, 96), new(ManagedEventClientAnchor.AfterCarriedItemsChanged, 96));
    }
}
