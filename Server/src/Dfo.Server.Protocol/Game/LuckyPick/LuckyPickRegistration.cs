using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.LuckyPick;

internal static class LuckyPickRegistration
{
    internal static void AddLuckyPickSlice(this IServiceCollection services)
    {
        ClientMessageType[] types = [ClientMessageType.GameGetLuckyPickBoard, ClientMessageType.GameDrawLuckyPick,
            ClientMessageType.GameRefreshLuckyPickChance];
        services.AddProtocolCommandHandler<LuckyPickCommand, bool, LuckyPickCommandHandler>(
            [.. types.Select(type => new ProtocolCommandMessageBinding(type, typeof(LuckyPickRequest)))]);
        foreach (var type in types)
        {
            services.AddGameCmdMessageDecoder<LuckyPickDecoder>(type);
            services.RegisterProtocolMessageHandler<LuckyPickHandler, LuckyPickRequest, LuckyPickCommand>(type);
        }

        services.AddGameCmdMessageEncoder<LuckyPickBoardMessage, GameCmdStateSynchronizationEncoder<LuckyPickBoardMessage>>();
        services.AddGameCmdMessageEncoder<LuckyPickDrawMessage, GameCmdStateSynchronizationEncoder<LuckyPickDrawMessage>>();
        services.AddGameCmdMessageEncoder<LuckyPickChanceNotGrantedMessage, GameCmdStateSynchronizationEncoder<LuckyPickChanceNotGrantedMessage>>();
        services.AddManagedEventClientParticipant<LuckyPickClientParticipant>(
            new(ManagedEventClientAnchor.EntryAfterInformation, 129), new(ManagedEventClientAnchor.RefreshAfterInformation, 129),
            new(ManagedEventClientAnchor.AfterTownReturn, 129));
        services.AddSessionEntryParticipant<LuckyPickLoginParticipant>();
    }
}

internal sealed class LuckyPickLoginParticipant(ILuckyPickDomainService picks, TimeProvider clock) : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.LuckyPickLogin;

    public ValueTask EnterAsync(ISessionEntryContext context, CancellationToken ct) =>
        context.Channel.Kind == ChannelEntryKind.General
            ? picks.RecordLoginAsync(context.Account, clock.GetUtcNow(), ct)
            : ValueTask.CompletedTask;
}

internal sealed class LuckyPickClientParticipant(ILuckyPickDomainService picks) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(
        ManagedEventClientContext context, CancellationToken ct)
    {
        if (context is ManagedEventClientContext.Refresh refresh
            && (refresh.Reason is not EventRefreshReason.ManagedEventChanged change
                || change.EventId != LuckyPickActivity.EventId))
            return [];

        var board = await picks.ReadAsync(context.Session.AccountId, context.At, ct).ConfigureAwait(false);
        if (board is null) return [];
        var anchor = context.Moment switch
        {
            ManagedEventClientMoment.Entry => ManagedEventClientAnchor.EntryAfterInformation,
            ManagedEventClientMoment.TownReturn => ManagedEventClientAnchor.AfterTownReturn,
            _ => ManagedEventClientAnchor.RefreshAfterInformation,
        };
        return [new(anchor, [new LuckyPickBoardMessage(board)])];
    }
}
