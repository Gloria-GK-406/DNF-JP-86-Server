using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.CardGame;

internal sealed class CardGameClientParticipant(ICardGameDomainService cardGame) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context, CancellationToken ct)
    {
        if (context is ManagedEventClientContext.TownReturn { OwnState: false })
            return [];

        var status = context is ManagedEventClientContext.TownAreaArrival arrival
            ? await cardGame.ReadArrivalStatusAsync(context.Session, arrival.TownId, arrival.AreaId, context.At, ct).ConfigureAwait(false)
            : await cardGame.ReadStatusAsync(context.Session.AccountId, context.At, ct).ConfigureAwait(false);
        if (status is null) return [];

        var anchor = context.Moment switch
        {
            ManagedEventClientMoment.Entry => ManagedEventClientAnchor.EntryAfterSchedules,
            ManagedEventClientMoment.Refresh => ManagedEventClientAnchor.RefreshTail,
            ManagedEventClientMoment.TownReturn => ManagedEventClientAnchor.AfterTownReturn,
            ManagedEventClientMoment.TownAreaArrival => ManagedEventClientAnchor.AfterTownAreaArrival,
            _ => throw new ArgumentOutOfRangeException(nameof(context)),
        };
        return [new(anchor, [new CardGameStatusMessage(status)])];
    }
}

internal static class CardGameRegistration
{
    internal static void AddCardGameSlice(this IServiceCollection services)
    {
        const ClientMessageType game = ClientMessageType.GameCardGame, compound = ClientMessageType.GameCardGameCompound;
        services.AddGameCmdMessageDecoder<CardGameDecoder>(ClientMessageType.GameCardGame);
        services.AddGameCmdMessageDecoder<CardGameCompoundDecoder>(ClientMessageType.GameCardGameCompound);
        services.AddGameCmdMessageEncoder<CardGameReply, CardGameReplyEncoder>();
        services.AddGameCmdMessageEncoder<CardGameCompoundReply, CardGameCompoundReplyEncoder>();
        services.AddGameNotiMessageEncoder<CardGameStatusMessage, GameNotiStateSynchronizationEncoder<CardGameStatusMessage>>();
        services.AddProtocolCommandHandler<GameCardGameCommand, bool, GameCardGameCommandHandler>(
            [CommandRegistrationExit.CommittedReplayCurrentStateBatch], new ProtocolCommandMessageBinding(game, typeof(CardGameRequest)));
        services.AddProtocolCommandHandler<GameCardGameCompoundCommand, bool, GameCardGameCompoundCommandHandler>(
            [CommandRegistrationExit.CommittedReplayCurrentStateBatch], new ProtocolCommandMessageBinding(compound, typeof(CardGameCompoundRequest)));
        services.RegisterProtocolMessageHandler<CardGameHandler, CardGameRequest, GameCardGameCommand>(game);
        services.RegisterProtocolMessageHandler<CardGameCompoundHandler, CardGameCompoundRequest, GameCardGameCompoundCommand>(compound);
        services.AddManagedEventClientParticipant<CardGameClientParticipant>(
            new(ManagedEventClientAnchor.EntryAfterSchedules, 40),
            new(ManagedEventClientAnchor.RefreshTail, 50),
            new(ManagedEventClientAnchor.AfterTownReturn, 40),
            new(ManagedEventClientAnchor.AfterTownAreaArrival, 40));
    }
}
