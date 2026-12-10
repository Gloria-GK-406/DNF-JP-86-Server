
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.Party;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.DungeonEntry;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Testing;
namespace Dfo.Server.Application.Tests.Support;
// Directly exercises the production mode-routing algorithm for pre-existing domain fixtures.
// It intentionally does not stand in for decoder/dispatcher/outbox/scope wire oracles.
internal static class DungeonEntryRouteDriver
{
    internal static async ValueTask<bool> WholeBodyAsync(IServiceProvider services, SelectedSessionIdentity session, int dungeon = 11001, CancellationToken token = default)
    {
        var intents = services.GetRequiredService<IDungeonEntryIntentDomainService>();
        intents.RestoreIfAbsent(session, DungeonEntryIntent.Directed(dungeon));
        services.GetRequiredService<IOnlineUserQueryDomainService>().TryGetByConnection(session.ConnectionId, out var user);
        var dispatch = new NetworkDispatchContext(user!.Connection);
        var input = new SelectDungeonRequest(GameMessageMetadata.Empty,dungeon,0,0,0);
        var request = new CommandRequestContext.ProtocolNonEffect(dispatch,input,new ProtocolFrameMetadata.Game(input.Metadata),()=>true);
        var context = DomainCommandFixture.Context(Guid.NewGuid(),typeof(GameSelectDungeonCommand),typeof(GameSelectDungeonCommandHandler)) with { Request=request };
        var handler = new GameSelectDungeonCommandHandler(ActivatorUtilities.CreateInstance<DungeonEntryCoordinator>(services));
        var result = await handler.HandleAsync(context,new(dispatch,input),token);
        await request.DrainOperationsAsync(); request.Close();
        return result;
    }

    internal static ValueTask<DungeonEntryAttempt> EnterAsync(IServiceProvider services, DungeonEntryContext entry, CancellationToken token = default) =>
        new(TestGameplay.RunAsync(services, async () => {
            var scope=services.GetRequiredService<DomainTransactionScope>();
            if(scope.Current is not null) return await new Handler(services).Enter(entry,token);
            await using var tx=scope.Begin(); var result=await new Handler(services).Enter(entry,token); await tx.CommitAsync(token); return result;
        }));
    private sealed class Handler(IServiceProvider p)
    {
        private readonly Dfo.Server.Abstractions.World.IDungeonEntryRoutingDomainService router = new Dfo.Server.Application.World.DungeonEntryRoutingDomainService((p.GetService<ILostLandDungeonDomainService>() ?? ProtocolAlgorithmFixture.Default<ILostLandDungeonDomainService>()), ProtocolAlgorithmFixture.Default<IMoroLaboratoryEntryDomainService>(), (p.GetService<IGuardianAltarDomainService>() ?? ProtocolAlgorithmFixture.Default<IGuardianAltarDomainService>()), (p.GetService<IGiantDragonDomainService>() ?? ProtocolAlgorithmFixture.Default<IGiantDragonDomainService>()), (p.GetService<ICoupleDungeonDomainService>() ?? ProtocolAlgorithmFixture.Default<ICoupleDungeonDomainService>()), (p.GetService<IRoundTableDungeonDomainService>() ?? ProtocolAlgorithmFixture.Default<IRoundTableDungeonDomainService>()), (p.GetService<IGoldSilverHornDomainService>() ?? ProtocolAlgorithmFixture.Default<IGoldSilverHornDomainService>()), (p.GetService<ISealedTreasureDomainService>() ?? ProtocolAlgorithmFixture.Default<ISealedTreasureDomainService>()), (p.GetService<ISouthernDaleDomainService>() ?? ProtocolAlgorithmFixture.Default<ISouthernDaleDomainService>()), (p.GetService<IHerasDungeonDomainService>() ?? ProtocolAlgorithmFixture.Default<IHerasDungeonDomainService>()), (p.GetService<ITauKingdomDomainService>() ?? ProtocolAlgorithmFixture.Default<ITauKingdomDomainService>()), (p.GetService<IHalloweenTrainDomainService>() ?? ProtocolAlgorithmFixture.Default<IHalloweenTrainDomainService>()), (p.GetService<IAltarDungeonDomainService>() ?? ProtocolAlgorithmFixture.Default<IAltarDungeonDomainService>()), (p.GetService<ITournamentDungeonDomainService>() ?? ProtocolAlgorithmFixture.Default<ITournamentDungeonDomainService>()), (p.GetService<ISaoTowerDomainService>() ?? ProtocolAlgorithmFixture.Default<ISaoTowerDomainService>()), (p.GetService<IDespairTowerDomainService>() ?? ProtocolAlgorithmFixture.Default<IDespairTowerDomainService>()), (p.GetService<IMirrorDungeonEntryDomainService>() ?? ProtocolAlgorithmFixture.Default<IMirrorDungeonEntryDomainService>()), (p.GetService<ICycleDungeonEntryDomainService>() ?? ProtocolAlgorithmFixture.Default<ICycleDungeonEntryDomainService>()), (p.GetService<IDungeonEntryDecisionDomainService>() ?? ProtocolAlgorithmFixture.Default<IDungeonEntryDecisionDomainService>()), (p.GetService<IDimensionDungeonDomainService>() ?? ProtocolAlgorithmFixture.NoDimension(p.GetRequiredService<IDungeonVisitDomainService>())), (p.GetService<IHellDungeonEntryDomainService>() ?? ProtocolAlgorithmFixture.Default<IHellDungeonEntryDomainService>()), (p.GetService<IDarkElfRuinsDomainService>() ?? ProtocolAlgorithmFixture.Default<IDarkElfRuinsDomainService>()), ProtocolAlgorithmFixture.Default<Dfo.Server.Abstractions.Raids.IAntonRaidDomainService>(), ProtocolAlgorithmFixture.Default<Dfo.Server.Abstractions.Guilds.IGuildDungeonDomainService>(), ProtocolAlgorithmFixture.Default<IBeanstalkDungeonDomainService>(),
            p.GetService<IBattleshipGraciaDomainService>() ?? ProtocolAlgorithmFixture.Default<IBattleshipGraciaDomainService>(),
            p.GetService<IThreeKingdomsDungeonDomainService>() ?? ProtocolAlgorithmFixture.Default<IThreeKingdomsDungeonDomainService>(),
            ProtocolAlgorithmFixture.Default<IGothicPartyDungeonDomainService>(),
            p.GetService<IKronosDungeonDomainService>() ?? ProtocolAlgorithmFixture.Default<IKronosDungeonDomainService>(),
            p.GetService<IYundyRunDomainService>() ?? ProtocolAlgorithmFixture.Default<IYundyRunDomainService>(),
            p.GetService<ITerraRaceDomainService>() ?? ProtocolAlgorithmFixture.Default<ITerraRaceDomainService>(),
            ProtocolAlgorithmFixture.Default<Dfo.Server.Abstractions.Events.IAdventurerTrainingDomainService>(), ProtocolAlgorithmFixture.Default<ITownAreaDomainService>(),
            p.GetService<IEpicRoadDomainService>() ?? ProtocolAlgorithmFixture.Default<IEpicRoadDomainService>(),

            p.GetService<ITreasureCityDomainService>() ?? ProtocolAlgorithmFixture.Default<ITreasureCityDomainService>());
        internal ValueTask<DungeonEntryAttempt> Enter(DungeonEntryContext entry, CancellationToken token) => router.EnterAsync(entry, token);
    }

    private sealed class NullOutbox : IGameCommandOutbox
    {
        public ValueTask RegisterCmdAsync(NetworkConnectionId c,IGameCmdMessage m,CancellationToken t)=>throw new NotSupportedException();
        public ValueTask RegisterNotiAsync(NetworkConnectionId c,IGameNotiMessage m,CancellationToken t)=>throw new NotSupportedException();
        public ValueTask RegisterBatchAsync(NetworkConnectionContext c,IReadOnlyList<IGameServerMessage> m,CancellationToken t)=>throw new NotSupportedException();
        public ValueTask RegisterExplicitAsync(NetworkConnectionId c,GameExplicitMessageDelivery m,CancellationToken t)=>throw new NotSupportedException();
    }
}
