using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.PairPuzzle;

internal interface IPairPuzzleRequest : IClientNetworkMessage
{
    GameMessageMetadata Metadata { get; }
}

internal sealed record PairPuzzleChoiceRequest(GameMessageMetadata Metadata, PairPuzzleSelection Selection) : IPairPuzzleRequest
{
    public ClientMessageType MessageType => ClientMessageType.GamePairPuzzleChoice;
}

internal sealed record PairPuzzleRedeemRequest(GameMessageMetadata Metadata, ushort Points) : IPairPuzzleRequest
{
    public ClientMessageType MessageType => ClientMessageType.GamePairPuzzleRedeem;
}

internal sealed class PairPuzzleChoiceDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage? Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) => body.Length == 18
        ? new PairPuzzleChoiceRequest(metadata, new(body[14], body[15], body[16], body[17]))
        : throw new InvalidDataException("PUZZLE_GAME_CHOICE requires 18 bytes.");
}

internal sealed class PairPuzzleRedeemDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage? Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) => body.Length == 16
        ? new PairPuzzleRedeemRequest(metadata, BinaryPrimitives.ReadUInt16LittleEndian(body[14..]))
        : throw new InvalidDataException("PUZZLE_CHANCE_REWARD requires 16 bytes.");
}

internal sealed record PairPuzzleReply(bool Redeem, PairPuzzleResult Result) : IGameCmdMessage
{
    public ServerMessageType MessageType => Redeem ? ServerMessageType.GamePairPuzzleRedeemReply : ServerMessageType.GamePairPuzzleChoiceReply;
}

internal sealed class PairPuzzleReplyEncoder : GameCmdMessageEncoder<PairPuzzleReply>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(PairPuzzleReply message)
    {
        if (!message.Result.Accepted) return OnePayload(message, new byte[] { 0, 19 });
        var body = new byte[5];
        body[0] = 1;
        if (!message.Redeem && !message.Result.Matched) body[1] = 1;
        return OnePayload(message, body);
    }
}

internal sealed record PairPuzzleStateMessage(PairPuzzleState State, bool Refresh = true) : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x0420;

    internal override byte[] EncodeBody()
    {
        var body = new byte[14];
        body[0] = Refresh ? (byte)1 : (byte)0;
        body[1] = State.Board;
        State.MatchedCards.CopyTo(body, 2);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(10), State.Chances);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(12), State.Points);
        return body;
    }
}

internal sealed class PairPuzzleLoginParticipant(IPairPuzzleDomainService puzzle, TimeProvider clock) : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.PairPuzzleLogin;

    public ValueTask EnterAsync(ISessionEntryContext context, CancellationToken ct) =>
        puzzle.RecordLoginAsync(context.Account, context.Character.Progression.Level, clock.GetUtcNow(), ct);
}

internal sealed class PairPuzzleClientParticipant(IPairPuzzleDomainService puzzle) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context,
        CancellationToken ct)
    {
        if (await puzzle.StateAsync(context.Session, context.At, ct).ConfigureAwait(false) is not { } state) return [];
        var anchor = context.Moment switch
        {
            ManagedEventClientMoment.Entry => ManagedEventClientAnchor.EntryAfterInformation,
            ManagedEventClientMoment.Refresh => ManagedEventClientAnchor.RefreshAfterInformation,
            ManagedEventClientMoment.TownReturn => ManagedEventClientAnchor.AfterTownReturn,
            _ => throw new ArgumentOutOfRangeException(nameof(context)),
        };
        return [new(anchor, [new PairPuzzleStateMessage(state)])];
    }
}

internal sealed record GamePairPuzzleCommand(NetworkDispatchContext Dispatch, IPairPuzzleRequest Request) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Request;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Request.Metadata);
}

internal sealed class PairPuzzleRequestHandler(ICommandBus commands)
    : ClientMessageHandler<IPairPuzzleRequest>, IProtocolCommandMessageHandler<GamePairPuzzleCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, IPairPuzzleRequest message,
        CancellationToken ct) => _ = await commands.SendAsync(new GamePairPuzzleCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class GamePairPuzzleCommandHandler(ISelectedSessionDomainService sessions, ITownAreaDomainService towns,
    IPairPuzzleDomainService puzzle, ICommandWorkUnits units, IGameCommandOutbox outbox, TimeProvider clock)
    : ICommandHandler<GamePairPuzzleCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, GamePairPuzzleCommand command, CancellationToken ct)
    {
        if (GameRequestFreshness.IsStale(command.Request.Metadata)) return false;
        var connection = command.Dispatch.Connection;
        if (!sessions.TryGetInWorld(connection.ConnectionId, out var session) || session.ListenerPort != connection.ListenerPort)
            return false;

        var result = await units.WriteAsync(context, new("PairPuzzle", [new(session, connection, command.Request.Metadata)]),
            (_, token) => towns.Find(session.CharacterId)?.Session == session
                ? ApplyAsync(command.Request, session, clock.GetUtcNow(), token)
                : ValueTask.FromResult(new PairPuzzleResult(null)), ct).ConfigureAwait(false);
        var redeem = command.Request is PairPuzzleRedeemRequest;
        var reply = new PairPuzzleReply(redeem, result);
        IReadOnlyList<IGameServerMessage> frames = result.State is { } state
            ? [reply, new PairPuzzleStateMessage(state, Refresh: redeem || !result.Accepted)] : [reply];
        await outbox.RegisterSessionExplicitAsync(session, new(frames, []), ct).ConfigureAwait(false);
        return result.Accepted;
    }

    private ValueTask<PairPuzzleResult> ApplyAsync(IPairPuzzleRequest request, SelectedSessionIdentity session,
        DateTimeOffset now, CancellationToken ct) => request switch
    {
        PairPuzzleChoiceRequest choice => puzzle.ChooseAsync(session, choice.Selection, now, ct),
        PairPuzzleRedeemRequest redeem => puzzle.RedeemAsync(session, redeem.Points, now, ct),
        _ => throw new InvalidOperationException("Unknown pair puzzle request."),
    };
}

internal static class PairPuzzleRegistration
{
    internal static void AddPairPuzzleSlice(this IServiceCollection services)
    {
        services.AddSessionEntryParticipant<PairPuzzleLoginParticipant>();
        services.AddGameCmdMessageDecoder<PairPuzzleChoiceDecoder>(ClientMessageType.GamePairPuzzleChoice);
        services.AddGameCmdMessageDecoder<PairPuzzleRedeemDecoder>(ClientMessageType.GamePairPuzzleRedeem);
        services.AddGameCmdMessageEncoder<PairPuzzleReply, PairPuzzleReplyEncoder>();
        services.AddGameNotiMessageEncoder<PairPuzzleStateMessage, GameNotiStateSynchronizationEncoder<PairPuzzleStateMessage>>();
        services.AddProtocolCommandHandler<GamePairPuzzleCommand, bool, GamePairPuzzleCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GamePairPuzzleChoice, typeof(PairPuzzleChoiceRequest)),
            new ProtocolCommandMessageBinding(ClientMessageType.GamePairPuzzleRedeem, typeof(PairPuzzleRedeemRequest)));
        services.RegisterProtocolMessageHandler<PairPuzzleRequestHandler, IPairPuzzleRequest, GamePairPuzzleCommand>(
            ClientMessageType.GamePairPuzzleChoice, typeof(PairPuzzleChoiceRequest));
        services.RegisterProtocolMessageHandler<PairPuzzleRequestHandler, IPairPuzzleRequest, GamePairPuzzleCommand>(
            ClientMessageType.GamePairPuzzleRedeem, typeof(PairPuzzleRedeemRequest));
        services.AddManagedEventClientParticipant<PairPuzzleClientParticipant>(new(ManagedEventClientAnchor.EntryAfterInformation, 516),
            new(ManagedEventClientAnchor.RefreshAfterInformation, 516), new(ManagedEventClientAnchor.AfterTownReturn, 516));
    }
}
