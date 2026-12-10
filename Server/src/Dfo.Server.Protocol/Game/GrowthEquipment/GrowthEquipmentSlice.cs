using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.GrowthEquipment;

internal sealed record GrowthEquipmentRequest(GameMessageMetadata Metadata, GrowthEquipmentAction Action) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameGrowthEquipment;
}

internal sealed class GrowthEquipmentDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        if (body.Length != 18) throw new InvalidDataException("Growth equipment action requires 18 bytes.");
        return new GrowthEquipmentRequest(metadata, (GrowthEquipmentAction)BinaryPrimitives.ReadInt32LittleEndian(body[14..]));
    }
}

internal sealed record GrowthEquipmentAcknowledgement(bool Succeeded) : GameStateSynchronizationMessage, IGameCmdMessage
{
    internal override ushort Type => 0x03E1;
    internal override byte[] EncodeBody() => Succeeded ? GameCmdEnvelope.Accept() : GameCmdEnvelope.Refuse(0);
}

internal sealed record GrowthEquipmentStateMessage(GrowthEquipmentState? State) : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x03E3;
    internal override byte[] EncodeBody()
    {
        var body = new byte[24];
        if (State is not { } state) return body;
        var page = state.Participation switch
        {
            GrowthEquipmentParticipation.Unclaimed => 0,
            GrowthEquipmentParticipation.Restricted => 1,
            GrowthEquipmentParticipation.Registered => 3,
            _ => throw new InvalidDataException("Unknown growth equipment participation."),
        };
        BinaryPrimitives.WriteInt32LittleEndian(body, page);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(4), state.Reinforced ? 1 : 0);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(8), state.Permanent ? 1 : 0);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(12), state.Points);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(16), state.DailyClears);
        return body;
    }
}

internal sealed class GrowthEquipmentLoginParticipant(IGrowthEquipmentDomainService activity, TimeProvider clock)
    : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.GrowthEquipmentLogin;

    public ValueTask EnterAsync(ISessionEntryContext context, CancellationToken ct) =>
        activity.RecordLoginAsync(context.Account, context.Character.Identity.CharacterId, clock.GetUtcNow(), ct);
}

internal sealed class GrowthEquipmentClientParticipant(IGrowthEquipmentDomainService activity) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context,
        CancellationToken ct)
    {
        var ownLifecycle = context is ManagedEventClientContext.Refresh { Reason: EventRefreshReason.ManagedEventChanged changed }
            && changed.EventId == GrowthEquipmentEvent.Definition.EventId;
        var ownScore = context is ManagedEventClientContext.Refresh { Reason: EventRefreshReason.EventSignal signal }
            && signal.EventId == GrowthEquipmentEvent.Definition.EventId
            && signal.Kind is GrowthEquipmentEvent.ScoreRefreshKind or ManagedEventProgressChanged.DungeonClearKind;
        if (context is ManagedEventClientContext.Refresh && !ownLifecycle && !ownScore)
            return [];
        if (context is ManagedEventClientContext.TownReturn { OwnState: false }) return [];

        var state = await activity.StateAsync(context.Session, context.At, ct).ConfigureAwait(false);
        if (state is null && !ownLifecycle) return [];
        var registered = state is { Participation: GrowthEquipmentParticipation.Registered };
        if (!registered && context is ManagedEventClientContext.TownReturn or ManagedEventClientContext.TownAreaArrival)
            return [];
        if (registered && context is ManagedEventClientContext.Entry { Snapshot.Events.Information: { } information })
        {
            // A21 registers the HUD button while rebuilding the world interface. Its progress handler
            // can update an existing button but cannot create one. Prime the event table before selection.
            return
            [
                new(ManagedEventClientAnchor.EntryBeforeCharacter, [new EventInformationMessage(information)]),
                new(ManagedEventClientAnchor.EntryAfterInformation, [new GrowthEquipmentStateMessage(state)]),
            ];
        }

        var anchor = context.Moment switch
        {
            ManagedEventClientMoment.Entry => ManagedEventClientAnchor.EntryAfterInformation,
            ManagedEventClientMoment.Refresh => ManagedEventClientAnchor.RefreshAfterInformation,
            ManagedEventClientMoment.TownReturn => ManagedEventClientAnchor.AfterTownReturn,
            ManagedEventClientMoment.TownAreaArrival => ManagedEventClientAnchor.AfterTownAreaArrival,
            _ => throw new ArgumentOutOfRangeException(nameof(context)),
        };
        return [new(anchor, [new GrowthEquipmentStateMessage(state)])];
    }
}

internal sealed record GameGrowthEquipmentCommand(NetworkDispatchContext Dispatch, GrowthEquipmentRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class GrowthEquipmentHandler(ICommandBus commands) : ClientMessageHandler<GrowthEquipmentRequest>,
    IProtocolCommandMessageHandler<GameGrowthEquipmentCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, GrowthEquipmentRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameGrowthEquipmentCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class GameGrowthEquipmentCommandHandler(ISelectedSessionDomainService sessions, IGrowthEquipmentDomainService activity,
    TimeProvider clock, ICommandWorkUnits units, IGameCommandOutbox outbox, ILogger<GameGrowthEquipmentCommandHandler> logger)
    : ICommandHandler<GameGrowthEquipmentCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameGrowthEquipmentCommand command, CancellationToken ct)
    {
        var connection = command.Dispatch.Connection;
        var session = sessions.FindByConnection(connection.ConnectionId);
        if (session is null || !sessions.IsInWorld(session)) return false;
        var now = clock.GetUtcNow();
        var result = await units.WriteAsync(execution,
            new("growth-equipment.act", [new(session, connection, command.Input.Metadata)]),
            (_, token) => activity.ActAsync(session, command.Input.Action, now, token), ct).ConfigureAwait(false);
        if (!sessions.IsInWorld(session)) return false;

        var state = await activity.StateAsync(session, now, ct).ConfigureAwait(false);
        logger.LogDebug("Growth equipment claim character={CharacterId} action={Action} success={Success} points={Points}",
            session.CharacterId, command.Input.Action, result, state?.Points);
        await outbox.RegisterExplicitAsync(connection.ConnectionId,
            new([new GrowthEquipmentAcknowledgement(result), new GrowthEquipmentStateMessage(state)], []), ct).ConfigureAwait(false);
        return result;
    }
}
