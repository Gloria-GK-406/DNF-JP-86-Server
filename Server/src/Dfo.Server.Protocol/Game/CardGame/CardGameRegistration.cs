using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.DungeonEntry;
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
        var entrance = state.Entrance;
        var placement = new TownNpcPlacement(entrance.Town, entrance.Area,
            new(entrance.X, entrance.Y) { NpcId = CardGameEntrance.NativeNpcId }, FacesLeft: false);
        var npc = ActivityNpcDisplayMessage.Project(placement, state.Visible);
        return state.Status is { } status ? [.. npc, new CardGameStatusMessage(status)] : npc;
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
            new(ManagedEventClientAnchor.EntryAfterInformation, 40), new(ManagedEventClientAnchor.RefreshAfterInformation, 40),
            new(ManagedEventClientAnchor.AfterTownReturn, 40));
    }
}
