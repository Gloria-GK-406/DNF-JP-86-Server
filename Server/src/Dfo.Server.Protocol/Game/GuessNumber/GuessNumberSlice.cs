using Dfo.Server.Protocol.Game.QuestClearCoupon;
using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.GuessNumber;

internal sealed record GuessNumberRequest(GameMessageMetadata Metadata, int Action, int Number) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameGuessNumber;
}

internal sealed class GuessNumberDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        body.Length == 22
            ? new GuessNumberRequest(metadata, BinaryPrimitives.ReadInt32LittleEndian(body[14..]),
                BinaryPrimitives.ReadInt32LittleEndian(body[18..]))
            : new GuessNumberRequest(metadata, -1, 0);
}

internal sealed record GuessNumberReply(int? Result) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameGuessNumber;
}

internal sealed class GuessNumberReplyEncoder : GameCmdMessageEncoder<GuessNumberReply>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(GuessNumberReply message)
    {
        if (message.Result is not { } result) return OnePayload(GameProtocol.GuessNumberType, new byte[] { 0, 2 });
        var body = new byte[13];
        body[0] = 1;
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(5), result);
        return OnePayload(GameProtocol.GuessNumberType, body);
    }
}

internal sealed record GuessNumberStateMessage(GuessNumberState State) : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x049D;

    internal override byte[] EncodeBody()
    {
        var body = new byte[165];
        BinaryPrimitives.WriteInt32LittleEndian(body, GuessNumberEvent.Definition.EventId);
        body[4] = 1;
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(5), Math.Min(99, State.High));
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(9), Math.Max(0, State.Low));
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(13), State.DailyWins);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(17), State.RoundAttempts);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(21), State.DailyClaimed ? 1 : 0);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(25), State.TotalWins);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(29), State.TotalAttempts);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(33), State.Milestones & 1);
        State.Digits.CopyTo(body, 37);
        body[47] = (byte)((State.Milestones >> 1) & 1);
        body[48] = (byte)((State.Milestones >> 2) & 1);
        return body;
    }
}

internal static class GuessNumberNotice
{
    internal static GameServerNoticeMessage OpenedDigit(int digit) =>
        new($"开出数字 {digit}", GameServerNoticeModes.ChatLine);
}

internal sealed class GuessNumberClientParticipant(IGuessNumberDomainService game) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context,
        CancellationToken ct)
    {
        if (context is ManagedEventClientContext.TownReturn { OwnState: false }
            || await game.ViewAsync(context.Session.AccountId, context.At, ct) is not { } state) return [];
        var anchor = context switch
        {
            ManagedEventClientContext.Entry => ManagedEventClientAnchor.EntryAfterInformation,
            ManagedEventClientContext.Refresh => ManagedEventClientAnchor.RefreshAfterInformation,
            ManagedEventClientContext.TownReturn => ManagedEventClientAnchor.AfterTownReturn,
            _ => throw new ArgumentOutOfRangeException(nameof(context)),
        };
        return [new(anchor, [new GuessNumberStateMessage(state)])];
    }
}

internal sealed record GameGuessNumberCommand(NetworkDispatchContext Dispatch, GuessNumberRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class GameGuessNumberCommandHandler(ISelectedSessionDomainService sessions, IGuessNumberDomainService game,
    ICommandWorkUnits units, IGameCommandOutbox outbox, TimeProvider clock) : ICommandHandler<GameGuessNumberCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameGuessNumberCommand command, CancellationToken ct)
    {
        var id = command.Dispatch.Connection.ConnectionId;
        var input = command.Input;
        var played = GuessNumberResult.Refused;
        var session = sessions.FindByConnection(id);
        if (session is not null && sessions.IsInWorld(session) && !GameRequestFreshness.IsStale(input.Metadata) && input.Action is >= 0 and <= 4)
        {
            played = await units.WriteAsync(execution, new("GuessNumber", [new(session, command.Dispatch.Connection, input.Metadata)]),
                (_, token) => game.PlayAsync(session, input.Action, input.Number, clock.GetUtcNow(), token), ct);
        }

        await outbox.RegisterExplicitAsync(id, new(played.State is { } state
            ? [new GuessNumberReply(played.Result), new GuessNumberStateMessage(state)] : [new GuessNumberReply(null)], []), ct);
        return played.State is not null;
    }
}

internal sealed class GuessNumberHandler(ICommandBus commands) : ClientMessageHandler<GuessNumberRequest>,
    IProtocolCommandMessageHandler<GameGuessNumberCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, GuessNumberRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameGuessNumberCommand(context, message), ct);
}

internal static class GuessNumberRegistration
{
    internal static void AddGuessNumberSlice(this IServiceCollection services)
    {
        services.AddQuestClearCouponAction<GuessNumberDigitCoupon>();
        services.AddGameCmdMessageDecoder<GuessNumberDecoder>(ClientMessageType.GameGuessNumber);
        services.AddGameCmdMessageEncoder<GuessNumberReply, GuessNumberReplyEncoder>();
        services.AddGameNotiMessageEncoder<GuessNumberStateMessage, GameNotiStateSynchronizationEncoder<GuessNumberStateMessage>>();
        services.AddProtocolCommandHandler<GameGuessNumberCommand, bool, GameGuessNumberCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameGuessNumber, typeof(GuessNumberRequest)));
        services.RegisterProtocolMessageHandler<GuessNumberHandler, GuessNumberRequest, GameGuessNumberCommand>(ClientMessageType.GameGuessNumber);
        services.AddManagedEventClientParticipant<GuessNumberClientParticipant>(
            new(ManagedEventClientAnchor.EntryAfterInformation, 541), new(ManagedEventClientAnchor.RefreshAfterInformation, 541),
            new(ManagedEventClientAnchor.AfterTownReturn, 541));
    }
}
