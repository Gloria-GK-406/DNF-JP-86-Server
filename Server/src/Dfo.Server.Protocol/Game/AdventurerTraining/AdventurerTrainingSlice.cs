using System.Buffers.Binary;
using System.Text;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.AdventurerTraining;

internal sealed record TrainingRequest(GameMessageMetadata Metadata, AdventurerTrainingInput? Input, AdventurerVacationReport? Vacation = null) : IClientNetworkMessage
{
    public ClientMessageType MessageType => (ClientMessageType)(0x10000 | Metadata.Type);
}

internal sealed class TrainingDecoder : IGameMessageDecoder
{
    private static readonly UTF8Encoding Text = new(false, true);

    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        new TrainingRequest(metadata, metadata.Type switch
        {
            0x0352 => Name(body),
            0x0353 when body is [0, >= 1 and <= 10] => new(AdventurerTrainingAction.Work, Lane: body[1]),
            0x0353 when body is [1, 0] => new(AdventurerTrainingAction.Hobby),
            0x0354 when body.IsEmpty => new(AdventurerTrainingAction.Restart),
            0x0356 when body.IsEmpty => new(AdventurerTrainingAction.Visit),
            _ => null,
        }, metadata.Type == 0x0355 && body.Length == 13 && BinaryPrimitives.ReadInt32LittleEndian(body[8..]) == 0
            ? new(BinaryPrimitives.ReadInt32LittleEndian(body), BinaryPrimitives.ReadInt32LittleEndian(body[4..]), body[12]) : null);

    private static AdventurerTrainingInput? Name(ReadOnlySpan<byte> body)
    {
        if (body.Length is < 5 or > 28 || BinaryPrimitives.ReadInt32LittleEndian(body) != body.Length - 4)
            return null;
        try { return new(AdventurerTrainingAction.Name, Text.GetString(body[4..])); }
        catch (DecoderFallbackException) { return null; }
    }
}

internal sealed record TrainingResponse(ushort Type, bool Success) : IGameCmdMessage
{
    public ServerMessageType MessageType => (ServerMessageType)(0x10000 | Type);
}

internal sealed class TrainingResponseEncoder : GameCmdMessageEncoder<TrainingResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(TrainingResponse message) =>
        OnePayload(message.Type, message.Success ? new byte[] { 1, 0, 0, 0, 0 } : new byte[] { 0, 0x11 });
}

internal sealed record TrainingStateMessage(AdventurerTrainingState State, bool LevelUp = false)
    : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => LevelUp ? (ushort)0x0316 : (ushort)0x0315;

    internal override byte[] EncodeBody()
    {
        var state = State.Progress;
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer, Encoding.UTF8, leaveOpen: true);
        if (!LevelUp)
        {
            writer.Write((byte)(State.Age == 20 ? Math.Max(0, state.Completions - 1) : state.Completions));
            WriteText(state.Name ?? "");
        }
        writer.Write(State.Age);
        writer.Write(state.Experience);
        writer.Write((byte)state.Mood);
        if (!LevelUp)
        {
            writer.Write(state.Points);
            writer.Write(state.OnlineSeconds);
            writer.Write(State.CarriedCoins);
        }
        foreach (var affinity in state.Affinity)
            writer.Write(affinity);
        if (!LevelUp)
        {
            writer.Write((byte)state.Endings.Count);
            foreach (var ending in state.Endings.OrderBy(row => row.Key))
            {
                writer.Write(ending.Key);
                WriteText(ending.Value);
            }
        }
        return buffer.ToArray();

        void WriteText(string text)
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
    }
}

internal sealed record TrainingCommand(NetworkDispatchContext Dispatch, TrainingRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class TrainingCommandHandler(ISelectedSessionDomainService sessions, IAdventurerTrainingDomainService training,
    ICommandWorkUnits units, IGameCommandOutbox outbox, TimeProvider clock) : ICommandHandler<TrainingCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, TrainingCommand command, CancellationToken ct)
    {
        var request = command.Input;
        var connection = command.Dispatch.Connection;
        if (GameRequestFreshness.IsStale(request.Metadata)
            || sessions.FindByConnection(connection.ConnectionId) is not { } session || !sessions.IsInWorld(session))
            return false;

        var result = request.Input is { } input
            ? await units.WriteAsync(execution, new("AdventurerTraining.Native", [new(session, connection, request.Metadata)]),
                (_, token) => training.PlayNativeAsync(session, input, token), ct).ConfigureAwait(false)
            : request.Vacation is { } score
                ? await units.WriteAsync(execution, new("AdventurerTraining.Vacation", [new(session, connection, request.Metadata)]),
                    (_, token) => training.ScoreVacationAsync(session, score, token), ct).ConfigureAwait(false)
                : new(null, false, false);
        var now = clock.GetUtcNow();
        List<IGameServerMessage> frames = [];
        foreach (var debit in result.Debits ?? [])
        {
            var slot = A21InventoryLayout.ToGameSlot(debit.Cost.Slot);
            frames.Add(debit.Remaining is { } remaining
                ? GameInventoryDelivery.Notification(new(slot.Space, [new(null, slot.Index, remaining)], now))
                : GameInventoryDelivery.ClearedSlotNotification(slot.Space, slot.Index, now));
        }
        frames.AddRange(ItemGrantWireProjection.InventoryFrames(result.Delivery, now));
        if (request.Metadata.Type == 0x0352 && result.Success && result.State is { } named)
            frames.Add(new TrainingStateMessage(named));
        if (request.Metadata.Type != 0x0355)
            frames.Add(new TrainingResponse(request.Metadata.Type, result.Success));
        if (result.State is { } state)
        {
            if (result.Aged) frames.Add(new TrainingStateMessage(state, LevelUp: true));
            if (request.Metadata.Type != 0x0352 || !result.Success) frames.Add(new TrainingStateMessage(state));
        }
        if (frames.Count > 0)
            await outbox.RegisterSessionExplicitAsync(session, new(frames, []), ct).ConfigureAwait(false);
        return result.Success;
    }
}

internal sealed class TrainingHandler(ICommandBus commands) : ClientMessageHandler<TrainingRequest>,
    IProtocolCommandMessageHandler<TrainingCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, TrainingRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new TrainingCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class TrainingLoginParticipant(IAdventurerTrainingDomainService training) : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.AdventurerTrainingLogin;

    public ValueTask EnterAsync(ISessionEntryContext context, CancellationToken ct) =>
        training.RecordLoginAsync(context.Session, ct);
}

internal sealed class TrainingTownParticipant(IAdventurerTrainingDomainService training,
    Dfo.Server.Abstractions.Characters.IOnlineCharacterRuntimeDomainService characters) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context,
        CancellationToken ct)
    {
        var anchor = context switch
        {
            ManagedEventClientContext.TownAreaEntering { TownId: IAdventurerTrainingDomainService.ActivityTown, AreaId: 0 }
                => ManagedEventClientAnchor.BeforeTownAreaArrival,
            ManagedEventClientContext.TownAreaArrival { TownId: IAdventurerTrainingDomainService.ActivityTown }
                => ManagedEventClientAnchor.AfterTownAreaArrival,
            ManagedEventClientContext.TownReturn { OwnState: true }
                when characters.StandingOf(context.Session) is { Area.TownId: IAdventurerTrainingDomainService.ActivityTown }
                => ManagedEventClientAnchor.AfterTownReturn,
            ManagedEventClientContext.Refresh { Reason: EventRefreshReason.EventSignal { EventId: IAdventurerTrainingDomainService.EventId } }
                when characters.StandingOf(context.Session) is { Area.TownId: IAdventurerTrainingDomainService.ActivityTown }
                => ManagedEventClientAnchor.RefreshTail,
            _ => (ManagedEventClientAnchor?)null,
        };
        if (anchor is not { } placement
            || await training.ReadAsync(context.Session, context.At, ct).ConfigureAwait(false) is not { } state)
            return [];
        // USER_AREA checks the cached age to open the naming flow. Only the first round can
        // leave the empty state until after arrival; a restarted round must clear the old age first.
        if (context is ManagedEventClientContext.TownAreaEntering && state.Age == 0 && state.Progress.Completions == 0)
            return [];
        return [new(placement, [new TrainingStateMessage(state)])];
    }
}

internal static class AdventurerTrainingRegistration
{
    internal static void AddAdventurerTrainingSlice(this IServiceCollection services)
    {
        ClientMessageType[] commands = [ClientMessageType.GameAdventurerTrainingCreate, ClientMessageType.GameAdventurerTrainingGrow,
            ClientMessageType.GameAdventurerTrainingReset, ClientMessageType.GameAdventurerTrainingVacation, ClientMessageType.GameAdventurerTrainingVisit];
        services.AddProtocolCommandHandler<TrainingCommand, bool, TrainingCommandHandler>(
            commands.Select(command => new ProtocolCommandMessageBinding(command, typeof(TrainingRequest))).ToArray());
        foreach (var command in commands)
        {
            services.AddGameCmdMessageDecoder<TrainingDecoder>(command);
            services.RegisterProtocolMessageHandler<TrainingHandler, TrainingRequest, TrainingCommand>(command);
        }
        services.AddGameCmdMessageEncoder<TrainingResponse, TrainingResponseEncoder>();
        services.AddGameNotiMessageEncoder<TrainingStateMessage, GameNotiStateSynchronizationEncoder<TrainingStateMessage>>();
        services.AddSessionEntryParticipant<TrainingLoginParticipant>();
        services.AddManagedEventClientParticipant<TrainingTownParticipant>(
            new(ManagedEventClientAnchor.BeforeTownAreaArrival, 502), new(ManagedEventClientAnchor.AfterTownAreaArrival, 502), new(ManagedEventClientAnchor.AfterTownReturn, 502),
            new(ManagedEventClientAnchor.RefreshTail, 502));
    }
}
