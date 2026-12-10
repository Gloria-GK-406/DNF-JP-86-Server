using System.Buffers.Binary;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.DailyAttendance;

internal sealed record DailyAttendanceStateMessage(DailyAttendanceState? State)
    : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => GameWireKey.TypeOf(ServerMessageType.GameIntegratedEventData);

    internal override byte[] EncodeBody()
    {
        // The selector is 0, followed by the 32-byte A21 short form. The
        // final three words retain ServerS4A21's compatibility values.
        var body = new byte[37];
        BinaryPrimitives.WriteUInt32LittleEndian(body, checked((uint)DailyAttendanceEvent.Definition.EventId));
        if (State is { } state)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(5), checked((uint)state.AttendedDays));
            for (var stage = 0; stage < 3; stage++)
                BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(9 + stage * 4), (uint)state.CumulativeRewards[stage]);
            BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(21), checked((uint)state.RecommendedClears));
        }
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(25), 3);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(29), 4);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(33), 5);
        return body;
    }
}

public sealed record DailyAttendanceClaimRequest(GameMessageMetadata Metadata) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameDailyAttendance;
}

internal sealed class DailyAttendanceClaimDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) => body.Length == 14
        ? new DailyAttendanceClaimRequest(metadata)
        : throw new InvalidDataException("AT_DAILY_ATTENDANCE requires a 14-byte request.");
}

internal sealed record DailyAttendanceClaimResponse : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameDailyAttendance;
}

internal sealed class DailyAttendanceClaimResponseEncoder : GameCmdMessageEncoder<DailyAttendanceClaimResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(DailyAttendanceClaimResponse message) =>
        OnePayload(message, ReadOnlyMemory<byte>.Empty);
}

public sealed record GameDailyAttendanceClaimCommand(NetworkDispatchContext Dispatch, DailyAttendanceClaimRequest Input)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

public sealed class DailyAttendanceClaimHandler(ICommandBus commands)
    : ClientMessageHandler<DailyAttendanceClaimRequest>, IProtocolCommandMessageHandler<GameDailyAttendanceClaimCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, DailyAttendanceClaimRequest message,
        CancellationToken ct) =>
        _ = await commands.SendAsync(new GameDailyAttendanceClaimCommand(context, message), ct).ConfigureAwait(false);
}

public sealed class GameDailyAttendanceClaimCommandHandler(ISelectedSessionDomainService sessions, IDailyAttendanceDomainService attendance,
    TimeProvider clock, ICommandWorkUnits units, IGameCommandOutbox outbox, ICommandProjections projections)
    : ICommandHandler<GameDailyAttendanceClaimCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameDailyAttendanceClaimCommand command, CancellationToken ct)
    {
        if (GameRequestFreshness.IsStale(command.Input.Metadata)
            || sessions.FindByConnection(command.Dispatch.Connection.ConnectionId) is not { } session || !sessions.IsInWorld(session))
            return false;

        var claimed = await units.WriteAsync(execution, new("ClaimDailyAttendance",
            [new(session, command.Dispatch.Connection, command.Input.Metadata)]),
            (_, token) => attendance.ClaimAsync(session.AccountId, session.CharacterId, clock.GetUtcNow(), token), ct);

        await outbox.RegisterCmdAsync(session.ConnectionId, new DailyAttendanceClaimResponse(), ct);
        var signal = new EventRefreshReason.EventSignal(DailyAttendanceEvent.Definition.EventId, DailyAttendanceEvent.ClaimRefreshKind);
        await projections.ProjectAsync(new NotificationAudience.TheseSessions([session]), new EventsChanged(signal), ct);
        return claimed;
    }
}

internal sealed class DailyAttendanceClientParticipant(IDailyAttendanceDomainService attendance) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context,
        CancellationToken ct)
    {
        var eventId = context is ManagedEventClientContext.Refresh refresh ? refresh.Reason switch
        {
            EventRefreshReason.ManagedEventChanged change => change.EventId,
            EventRefreshReason.EventSignal signal => signal.EventId,
            _ => (int?)null,
        } : null;
        if (eventId is { } changed && changed != DailyAttendanceEvent.Definition.EventId)
            return [];
        if (context is ManagedEventClientContext.TownReturn { OwnState: false })
            return [];

        var state = await attendance.StateAsync(context.Session.AccountId, context.At, ct);
        if (state is null && eventId is null)
            return [];

        var anchor = context.Moment switch
        {
            ManagedEventClientMoment.Entry => ManagedEventClientAnchor.EntryAfterInformation,
            ManagedEventClientMoment.Refresh => ManagedEventClientAnchor.RefreshAfterInformation,
            ManagedEventClientMoment.TownReturn => ManagedEventClientAnchor.AfterTownReturn,
            _ => throw new ArgumentOutOfRangeException(nameof(context)),
        };
        return [new(anchor, [new DailyAttendanceStateMessage(state)])];
    }
}

internal static class DailyAttendanceRegistration
{
    public static void AddDailyAttendanceSlice(this IServiceCollection services)
    {
        services.AddManagedEventClientParticipant<DailyAttendanceClientParticipant>(
            new(ManagedEventClientAnchor.EntryAfterInformation, 502),
            new(ManagedEventClientAnchor.RefreshAfterInformation, 502),
            new(ManagedEventClientAnchor.AfterTownReturn, 504));
        services.RegisterProtocolMessageHandler<DailyAttendanceClaimHandler, DailyAttendanceClaimRequest, GameDailyAttendanceClaimCommand>(
            ClientMessageType.GameDailyAttendance);
        services.AddProtocolCommandHandler<GameDailyAttendanceClaimCommand, bool, GameDailyAttendanceClaimCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameDailyAttendance, typeof(DailyAttendanceClaimRequest)));
        services.AddGameCmdMessageDecoder<DailyAttendanceClaimDecoder>(ClientMessageType.GameDailyAttendance);
        services.AddGameCmdMessageEncoder<DailyAttendanceClaimResponse, DailyAttendanceClaimResponseEncoder>();
        services.AddGameNotiMessageEncoder<DailyAttendanceStateMessage, GameNotiStateSynchronizationEncoder<DailyAttendanceStateMessage>>();
    }
}
