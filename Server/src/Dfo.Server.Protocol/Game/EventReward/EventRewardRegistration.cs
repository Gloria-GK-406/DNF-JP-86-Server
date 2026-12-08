using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.EventReward;

internal static class EventRewardRegistration
{
    internal static IServiceCollection AddEventRewardSlice(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<EventRewardDecoder>(ClientMessageType.GameEventReward);
        services.RegisterProtocolMessageHandler<EventRewardHandler, EventRewardRequest, GameEventRewardCommand>(ClientMessageType.GameEventReward);
        services.AddProtocolCommandHandler<GameEventRewardCommand, bool, GameEventRewardCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameEventReward, typeof(EventRewardRequest)));
        services.AddGameNotiMessageEncoder<PhantomAnvilInfoMessage, GameNotiStateSynchronizationEncoder<PhantomAnvilInfoMessage>>();
        services.AddManagedEventClientParticipant<PhantomAnvilClientParticipant>(
            new(ManagedEventClientAnchor.EntryAfterInformation, 75),
            new(ManagedEventClientAnchor.RefreshAfterInformation, 75));
        return services;
    }
}

internal sealed record EventRewardRequest(GameMessageMetadata Metadata, PhantomAnvilAction? Action, int SelectionIndex = 0)
    : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameEventReward;
}

internal sealed class EventRewardDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        if (body.Length < 8 || BinaryPrimitives.ReadUInt32LittleEndian(body) != PhantomAnvilClient.EventId)
            return new EventRewardRequest(metadata, null);

        return (BinaryPrimitives.ReadUInt32LittleEndian(body[4..]), body.Length) switch
        {
            (1, 12) => new EventRewardRequest(metadata, PhantomAnvilAction.NativeWeapon,
                BinaryPrimitives.ReadInt32LittleEndian(body[8..])),
            (2, 8) => new EventRewardRequest(metadata, PhantomAnvilAction.NativeDaily),
            _ => new EventRewardRequest(metadata, null),
        };
    }
}

internal sealed record GameEventRewardCommand(NetworkDispatchContext Dispatch, EventRewardRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class EventRewardHandler(ICommandBus commands)
    : ClientMessageHandler<EventRewardRequest>, IProtocolCommandMessageHandler<GameEventRewardCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, EventRewardRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameEventRewardCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class GameEventRewardCommandHandler(ISelectedSessionDomainService sessions, IPhantomAnvilDomainService anvil,
    ICommandWorkUnits units, IGameCommandOutbox outbox, TimeProvider clock) : ICommandHandler<GameEventRewardCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameEventRewardCommand command, CancellationToken ct)
    {
        var input = command.Input;
        if (input.Action is not { } action || GameRequestFreshness.IsStale(input.Metadata)
            || sessions.FindByConnection(command.Dispatch.Connection.ConnectionId) is not { } session
            || !sessions.IsInWorld(session))
            return false;

        var recipient = new SelectedSessionRecipient(session, command.Dispatch.Connection, input.Metadata);
        var (outcome, state) = await units.WriteAsync(execution, new("ClaimPhantomAnvilReward", [recipient]),
            async (_, token) =>
            {
                var result = await anvil.UseAsync(session, action, input.SelectionIndex, token).ConfigureAwait(false);
                var claimState = await anvil.ClaimStateAsync(session.AccountId, clock.GetUtcNow(), token).ConfigureAwait(false);
                return (result.Outcome, claimState);
            }, ct).ConfigureAwait(false);
        if (state is not null)
            await outbox.RegisterSessionExplicitAsync(session, new([new PhantomAnvilInfoMessage(state)], []), ct).ConfigureAwait(false);
        return outcome is PhantomAnvilOutcome.WeaponGranted or PhantomAnvilOutcome.DailyGranted;
    }
}

internal sealed record PhantomAnvilInfoMessage(PhantomAnvilClaimState State) : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x0271;
    internal override byte[] EncodeBody() =>
        [State.WeaponClaimed ? (byte)1 : (byte)0, State.DailyClaimed ? (byte)1 : (byte)0, State.MaximumLevel];
}

internal sealed class PhantomAnvilClientParticipant(IPhantomAnvilDomainService anvil) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context, CancellationToken ct)
    {
        var state = await anvil.ClaimStateAsync(context.Session.AccountId, context.At, ct).ConfigureAwait(false);
        if (state is null) return [];

        var anchor = context.Moment == ManagedEventClientMoment.Entry
            ? ManagedEventClientAnchor.EntryAfterInformation : ManagedEventClientAnchor.RefreshAfterInformation;
        return [new(anchor, [new PhantomAnvilInfoMessage(state)])];
    }
}
