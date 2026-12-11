using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.FourDayChallenge;

internal sealed record FourDaySelectRequest(GameMessageMetadata Metadata, byte Id) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameFourDaySelect;
}

internal sealed record FourDayRewardRequest(GameMessageMetadata Metadata, byte? RewardId) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameFourDayReward;
}

internal sealed class FourDaySelectDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage? Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        body is [>= 1 and <= 7] ? new FourDaySelectRequest(metadata, body[0]) : null;
}

internal sealed class FourDayRewardDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage? Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) => body switch
    {
        [0] => new FourDayRewardRequest(metadata, null),
        [1, >= 1 and <= 11] => new FourDayRewardRequest(metadata, body[1]),
        _ => null,
    };
}

internal sealed record FourDayChallengeStateMessage(FourDayChallengeSnapshot Snapshot)
    : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x029E;

    internal override byte[] EncodeBody()
    {
        var body = new byte[19];
        var progress = Snapshot.Progress;
        var roundRewardClaimed = progress.Selected > 0 && (progress.Claimed & (1u << (progress.Selected - 1))) != 0;
        if (roundRewardClaimed)
        {
            // A21 hides the ordinary claim panel when there is no current target. Keep selection locked until rollover.
            body[0] = 1;
        }
        else
        {
            body[1] = progress.Selected;
            BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(2), checked((uint)progress.Progress));
        }
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(6), progress.Claimed);
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(10), checked((uint)Snapshot.At.ToUnixTimeSeconds()));
        return body;
    }
}

internal sealed record FourDaySelectCommand(NetworkDispatchContext Dispatch, FourDaySelectRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed record FourDayRewardCommand(NetworkDispatchContext Dispatch, FourDayRewardRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class FourDaySelectHandler(ICommandBus commands)
    : ClientMessageHandler<FourDaySelectRequest>, IProtocolCommandMessageHandler<FourDaySelectCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, FourDaySelectRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new FourDaySelectCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class FourDayRewardHandler(ICommandBus commands)
    : ClientMessageHandler<FourDayRewardRequest>, IProtocolCommandMessageHandler<FourDayRewardCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, FourDayRewardRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new FourDayRewardCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class FourDayChallengeCommandHandler(ISelectedSessionDomainService sessions, IFourDayChallengeDomainService challenge,
    ICommandWorkUnits units, IGameCommandOutbox outbox, TimeProvider clock)
    : ICommandHandler<FourDaySelectCommand, bool>, ICommandHandler<FourDayRewardCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, FourDaySelectCommand command, CancellationToken ct)
    {
        var connection = command.Dispatch.Connection;
        var metadata = command.Input.Metadata;
        if (GameRequestFreshness.IsStale(metadata) || !sessions.TryGetInWorld(connection.ConnectionId, out var session)
            || session.ListenerPort != connection.ListenerPort) return false;
        var at = clock.GetUtcNow();
        var result = await units.WriteAsync<WriteResult>(context, new("four-day-select", [new(session, connection, metadata)]),
            async (_, token) => new(await challenge.SelectAsync(session.AccountId, command.Input.Id, at, token)), ct);
        var state = result.State;
        if (state is null || !sessions.IsInWorld(session)) return false;
        await outbox.RegisterBatchAsync(connection, [new FourDayChallengeStateMessage(state)], ct);
        return true;
    }

    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, FourDayRewardCommand command, CancellationToken ct)
    {
        var connection = command.Dispatch.Connection;
        var metadata = command.Input.Metadata;
        if (GameRequestFreshness.IsStale(metadata) || !sessions.TryGetInWorld(connection.ConnectionId, out var session)
            || session.ListenerPort != connection.ListenerPort) return false;
        var at = clock.GetUtcNow();
        var state = command.Input.RewardId is { } id
            ? (await units.WriteAsync<WriteResult>(context, new("four-day-claim", [new(session, connection, metadata)]),
                async (_, token) => new(await challenge.ClaimAsync(session.AccountId, session.CharacterId, id, at, token)), ct)).State
            : await challenge.StateAsync(session.AccountId, at, ct);
        if (state is null || !sessions.IsInWorld(session)) return false;
        await outbox.RegisterBatchAsync(connection, [new FourDayChallengeStateMessage(state)], ct);
        return true;
    }

    private readonly record struct WriteResult(FourDayChallengeSnapshot? State);
}

internal sealed class FourDayChallengeParticipant(IFourDayChallengeDomainService challenge) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context, CancellationToken ct)
    {
        if (context is ManagedEventClientContext.TownAreaEntering or ManagedEventClientContext.TownAreaArrival) return [];
        if (context is ManagedEventClientContext.Refresh { Reason: EventRefreshReason.EventSignal signal }
            && (signal.EventId != IFourDayChallengeDomainService.EventId || signal.Kind != ManagedEventProgressChanged.DungeonClearKind))
            return [];
        var state = await challenge.StateAsync(context.Session.AccountId, context.At, ct);
        if (state is null) return [];
        var anchor = context.Moment switch
        {
            ManagedEventClientMoment.Entry => ManagedEventClientAnchor.EntryAfterInformation,
            ManagedEventClientMoment.Refresh => ManagedEventClientAnchor.RefreshAfterInformation,
            ManagedEventClientMoment.TownReturn => ManagedEventClientAnchor.AfterTownReturn,
            ManagedEventClientMoment.TownAreaEntering or ManagedEventClientMoment.TownAreaArrival
                or ManagedEventClientMoment.CarriedItemsChanged or ManagedEventClientMoment.FatigueProjected or ManagedEventClientMoment.Published =>
                throw new InvalidOperationException(),
        };
        return [new(anchor, [new FourDayChallengeStateMessage(state)])];
    }
}

internal static class FourDayChallengeRegistration
{
    internal static void AddFourDayChallengeSlice(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<FourDaySelectDecoder>(ClientMessageType.GameFourDaySelect);
        services.AddGameCmdMessageDecoder<FourDayRewardDecoder>(ClientMessageType.GameFourDayReward);
        services.AddGameNotiMessageEncoder<FourDayChallengeStateMessage, GameNotiStateSynchronizationEncoder<FourDayChallengeStateMessage>>();
        services.AddManagedEventClientParticipant<FourDayChallengeParticipant>(
            new(ManagedEventClientAnchor.EntryAfterInformation, 20), new(ManagedEventClientAnchor.RefreshAfterInformation, 20),
            new(ManagedEventClientAnchor.AfterTownReturn, 20));
        services.AddProtocolCommandHandler<FourDaySelectCommand, bool, FourDayChallengeCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameFourDaySelect, typeof(FourDaySelectRequest)));
        services.AddProtocolCommandHandler<FourDayRewardCommand, bool, FourDayChallengeCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameFourDayReward, typeof(FourDayRewardRequest)));
        services.RegisterProtocolMessageHandler<FourDaySelectHandler, FourDaySelectRequest, FourDaySelectCommand>(ClientMessageType.GameFourDaySelect);
        services.RegisterProtocolMessageHandler<FourDayRewardHandler, FourDayRewardRequest, FourDayRewardCommand>(ClientMessageType.GameFourDayReward);
    }
}
