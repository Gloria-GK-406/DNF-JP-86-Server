using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Application.Notifications;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.TownProjection;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.CardGame;

internal sealed class CardGameClientParticipant(ICardGameDomainService cardGame) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context, CancellationToken ct)
    {
        if (context is ManagedEventClientContext.TownReturn { OwnState: false }
            || await cardGame.ProjectionAsync(context.Session.AccountId, context.At, ct) is not { } state)
            return [];

        var anchor = context.Moment switch
        {
            ManagedEventClientMoment.Entry => ManagedEventClientAnchor.EntryAfterInformation,
            ManagedEventClientMoment.Refresh => ManagedEventClientAnchor.RefreshAfterInformation,
            ManagedEventClientMoment.TownReturn => ManagedEventClientAnchor.AfterTownReturn,
            _ => throw new ArgumentOutOfRangeException(nameof(context)),
        };
        return [new(anchor, Frames(state))];
    }

    internal static GameStateSynchronizationMessage[] Frames(CardGameProjection state)
    {
        var npc = new CardGameNpcMessage(state.Entrance, state.Visible);
        return state.Status is { } status ? [npc, new CardGameStatusMessage(status)] : [npc];
    }
}

internal sealed class CardGameTownArrivalHandler(ICardGameDomainService cardGame, CardGameEntrance entrance,
    ISelectedSessionDomainService sessions, ITownAreaDomainService towns, TimeProvider clock)
    : INotificationHandler<TownAreaEntered>
{
    public async ValueTask<IReadOnlyList<IServerNetworkMessage>> ComposeAsync(NotificationRecipient recipient,
        TownAreaEntered notice, CancellationToken ct)
    {
        if (notice.Session.ConnectionId != recipient.ConnectionId || !sessions.IsInWorld(notice.Session)
            || entrance.Town != notice.Area.TownId || entrance.Area != notice.Area.AreaId
            || towns.Find(notice.Session.CharacterId) is not { } visit || visit.Session != notice.Session || visit.Area != notice.Area)
            return [];

        return await cardGame.ProjectionAsync(notice.Session.AccountId, clock.GetUtcNow(), ct) is { } state
            ? CardGameClientParticipant.Frames(state) : [];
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
        services.AddGameNotiMessageEncoder<CardGameNpcMessage, GameNotiStateSynchronizationEncoder<CardGameNpcMessage>>();
        services.AddNotificationHandler<TownAreaEntered, CardGameTownArrivalHandler>();
        services.AddProtocolCommandHandler<GameCardGameCommand, bool, GameCardGameCommandHandler>(
            [CommandRegistrationExit.CommittedReplayCurrentStateBatch], new ProtocolCommandMessageBinding(game, typeof(CardGameRequest)));
        services.AddProtocolCommandHandler<GameCardGameCompoundCommand, bool, GameCardGameCompoundCommandHandler>(
            [CommandRegistrationExit.CommittedReplayCurrentStateBatch], new ProtocolCommandMessageBinding(compound, typeof(CardGameCompoundRequest)));
        services.RegisterProtocolMessageHandler<CardGameHandler, CardGameRequest, GameCardGameCommand>(game);
        services.RegisterProtocolMessageHandler<CardGameCompoundHandler, CardGameCompoundRequest, GameCardGameCompoundCommand>(compound);
        services.AddManagedEventClientParticipant<CardGameClientParticipant>(
            new(ManagedEventClientAnchor.EntryAfterInformation, 40), new(ManagedEventClientAnchor.RefreshAfterInformation, 40),
            new(ManagedEventClientAnchor.AfterTownReturn, 40));
    }
}
