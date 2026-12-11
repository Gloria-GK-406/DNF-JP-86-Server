using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Protocol.Game.SendChat;

namespace Dfo.Server.Protocol.Game.FatigueReward;

public sealed record ClaimFatigueRewardRequest(GameMessageMetadata Metadata) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameClaimFatigueReward;
}

internal sealed class ClaimFatigueRewardDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        body.IsEmpty ? new ClaimFatigueRewardRequest(metadata) : throw new InvalidDataException("A21 fatigue reward claim expects an empty body.");
}

internal sealed record ClaimFatigueRewardResponse(FatigueRewardClaimStatus Status) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameClaimFatigueReward;
}

internal sealed class ClaimFatigueRewardEncoder : GameCmdMessageEncoder<ClaimFatigueRewardResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(ClaimFatigueRewardResponse message) =>
        OnePayload(message, message.Status == FatigueRewardClaimStatus.Claimed
            ? GameCmdEnvelope.Accept() : GameCmdEnvelope.Refuse(1));
}

internal sealed record FatigueRewardProgressMessage(FatigueRewardState State) : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x0239;

    internal override byte[] EncodeBody()
    {
        var body = new byte[5];
        if (State.NativeWindow)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(body, checked((uint)State.Progress.Points));
            // At the threshold, zero selects the client's already-participated branch.
            if (!State.Progress.Claimed && State.Progress.Points >= State.Required)
                body[4] = 1;
        }
        return body;
    }
}

public sealed record ClaimFatigueRewardCommand(NetworkDispatchContext Dispatch, ClaimFatigueRewardRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class ClaimFatigueRewardCommandHandler(ISelectedSessionDomainService sessions, IFatigueRewardDomainService rewards,
    ICommandWorkUnits units, IGameCommandOutbox outbox)
    : ICommandHandler<ClaimFatigueRewardCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, ClaimFatigueRewardCommand command, CancellationToken ct)
    {
        var connection = command.Dispatch.Connection;
        if (!sessions.TryGetInWorld(connection.ConnectionId, out var session)) return false;
        return await FatigueRewardPlayerAction.ClaimAsync(execution, new(session, connection, command.Input.Metadata), native: true,
            rewards, units, outbox, ct)
            .ConfigureAwait(false);
    }
}

public sealed class ClaimFatigueRewardHandler(ICommandBus commands)
    : ClientMessageHandler<ClaimFatigueRewardRequest>, IProtocolCommandMessageHandler<ClaimFatigueRewardCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, ClaimFatigueRewardRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new ClaimFatigueRewardCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class FatigueRewardClientParticipant(IFatigueRewardDomainService rewards) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context, CancellationToken ct)
    {
        if (context is ManagedEventClientContext.TownReturn { OwnState: false }) return [];
        var state = await rewards.ReadAsync(context.Session.AccountId, context.At, ct).ConfigureAwait(false);
        var changed = context is ManagedEventClientContext.Refresh { Reason: EventRefreshReason.ManagedEventChanged change }
            && change.EventId == FatigueRewardEvent.Definition.EventId;
        if (!state.NativeWindow && !changed) return [];
        var anchor = context.Moment switch
        {
            ManagedEventClientMoment.Entry => ManagedEventClientAnchor.EntryAfterInformation,
            ManagedEventClientMoment.Refresh => ManagedEventClientAnchor.RefreshAfterInformation,
            ManagedEventClientMoment.TownReturn => ManagedEventClientAnchor.AfterTownReturn,
            _ => throw new ArgumentOutOfRangeException(nameof(context)),
        };
        var progress = new FatigueRewardProgressMessage(state);
        if (anchor == ManagedEventClientAnchor.AfterTownReturn && state.Active
            && !state.Progress.Claimed && state.Progress.Points >= state.Required)
        {
            return [new(anchor, [progress, new GameServerNoticeMessage(
                "疲劳奖励已达标。点击底部疲劳活动图标领取，也可从活动日历打开领奖窗口。",
                GameServerNoticeModes.ChatLine)])];
        }
        return [new(anchor, [progress])];
    }
}

internal static class FatigueRewardRegistration
{
    internal static void AddFatigueRewardSlice(this IServiceCollection services)
    {
        services.AddChatCommand<FatigueRewardChat>();
        const ClientMessageType type = ClientMessageType.GameClaimFatigueReward;
        services.AddGameCmdMessageDecoder<ClaimFatigueRewardDecoder>(type);
        services.AddGameCmdMessageEncoder<ClaimFatigueRewardResponse, ClaimFatigueRewardEncoder>();
        services.AddGameNotiMessageEncoder<FatigueRewardProgressMessage, GameNotiStateSynchronizationEncoder<FatigueRewardProgressMessage>>();
        services.AddProtocolCommandHandler<ClaimFatigueRewardCommand, bool, ClaimFatigueRewardCommandHandler>(
            new ProtocolCommandMessageBinding(type, typeof(ClaimFatigueRewardRequest)));
        services.RegisterProtocolMessageHandler<ClaimFatigueRewardHandler, ClaimFatigueRewardRequest, ClaimFatigueRewardCommand>(type);
        services.AddManagedEventClientParticipant<FatigueRewardClientParticipant>(
            new(ManagedEventClientAnchor.EntryAfterInformation, 523),
            new(ManagedEventClientAnchor.RefreshAfterInformation, 523),
            new(ManagedEventClientAnchor.AfterTownReturn, 523));
    }
}
