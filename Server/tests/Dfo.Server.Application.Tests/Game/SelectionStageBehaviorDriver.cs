using Dfo.Server.Abstractions.Accounts;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Testing;
using System.Runtime.ExceptionServices;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Sessions;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;

using Dfo.Server.Protocol.Game.SelectCharacter;
using Dfo.Server.Protocol.Game.ReturnToSelection;
namespace Dfo.Server.Application.Tests.Game;

internal interface ISelectionStage<TResult> where TResult:notnull;
internal interface ISelectionStageHandler<TStage,TResult> where TResult:notnull { ValueTask<TResult> HandleAsync(CommandExecutionContext context,TStage stage,CancellationToken ct); }
internal sealed record PrepareSelectedCharacterSessionStage(
    AccountId AccountId,
    ushort RosterIndex,
    ChannelEntryIdentity Channel,
    NetworkConnectionId ConnectionId,
    long ExpectedConnectionGeneration)
    : ISelectionStage<PreparedSelectedCharacterSession>;
internal sealed record CleanupExpiredCharacterItemsStage(SelectedSessionIdentity Session)
    : ISelectionStage<bool>;
internal sealed record PrepareSelectedCharacterStateStage(
    SelectedSessionIdentity Session,
    ActiveCharacterState Selected,
    ChannelEntryIdentity Channel) : ISelectionStage<SelectCharacterResult>;
internal sealed record ApplySelectedCharacterDailyRefillStage(
    SelectedSessionIdentity Session,
    SelectCharacterResult State)
    : ISelectionStage<EntryInventoryPreparation>;
internal sealed record PublishSelectedCharacterSessionStage(
    SelectedSessionIdentity Session,
    SelectCharacterResult State)
    : ISelectionStage<PublishedSelectedCharacterSession>;
internal sealed record MarkSelectedCharacterPvpReadyStage(
    SelectedSessionIdentity Session,
    SelectCharacterResult State)
    : ISelectionStage<SelectedCharacterPvpPublication>;
internal sealed record SynchronizeSelectedCharacterQuestsStage(
    SelectedSessionIdentity Session,
    SelectCharacterResult State)
    : ISelectionStage<SynchronizedSelectedCharacterQuests>;
internal sealed record ReviveSelectedCharacterPetStage(
    SelectedSessionIdentity Session,
    SelectCharacterResult State)
    : ISelectionStage<RevivedSelectedCharacterPet>;
internal sealed record CompensateSelectedCharacterSessionStage(
    SelectedSessionIdentity Session)
    : ISelectionStage<CompensatedSelectedCharacterSession>;
internal sealed record CompensatedSelectedCharacterSession(
    NetworkConnectionId ConnectionId);
internal sealed record PrepareReturnToSelectionStage(
    AccountId AccountId, NetworkConnectionId ConnectionId, long Generation)
    : ISelectionStage<PreparedReturnToSelection>;
internal sealed record CompleteReturnToSelectionStage(PreparedReturnToSelection Prepared)
    : ISelectionStage<CompletedReturnToSelection>;
internal sealed record CompletedReturnToSelection;
internal sealed record EnsureDailyContractPuppetsStage(SelectedSessionIdentity Session) : ISelectionStage<bool>;
internal sealed record InitializeHousingStage(SelectedSessionIdentity Session) : ISelectionStage<bool>;
internal sealed record RefillTauStage(SelectedSessionIdentity Session) : ISelectionStage<bool>;

internal sealed class PrepareSelectedCharacterSessionStageHandler(IOnlineUserQueryDomainService users,ISelectCharacterPreparationDomainService preparation,ISelectedSessionDomainService sessions,ICommandSessionDeparture departure)
    : ISelectionStageHandler<PrepareSelectedCharacterSessionStage,PreparedSelectedCharacterSession>
{
    public ValueTask<PreparedSelectedCharacterSession> HandleAsync(CommandExecutionContext context,PrepareSelectedCharacterSessionStage stage,CancellationToken ct) =>
        ProductionSelectionStages.Select(users:users,preparation:preparation,sessions:sessions,departure:departure).PrepareSessionAsync(context,stage.AccountId,stage.RosterIndex,stage.Channel,stage.ConnectionId,stage.ExpectedConnectionGeneration,ct);
}
internal sealed class CleanupExpiredCharacterItemsStageHandler(IExpiredCharacterItemCleanupDomainService expiredItems) : ISelectionStageHandler<CleanupExpiredCharacterItemsStage,bool>
{
    public ValueTask<bool> HandleAsync(CommandExecutionContext context,CleanupExpiredCharacterItemsStage stage,CancellationToken ct) =>
        ProductionSelectionStages.Select(expiredItems:expiredItems).CleanupExpiredAsync(context,stage.Session,_=>{},ct);
}
internal sealed class PrepareSelectedCharacterStateStageHandler(ISelectCharacterPreparationDomainService preparation,ISelectCharacterEntryInventoryDomainService inventory)
    : ISelectionStageHandler<PrepareSelectedCharacterStateStage,SelectCharacterResult>
{
    public ValueTask<SelectCharacterResult> HandleAsync(CommandExecutionContext context,PrepareSelectedCharacterStateStage stage,CancellationToken ct) =>
        ProductionSelectionStages.Select(preparation:preparation,inventory:inventory).PrepareStateAsync(context,stage.Session,stage.Selected,stage.Channel,ct);
}
internal sealed class ApplySelectedCharacterDailyRefillStageHandler(ISelectCharacterEntryInventoryDomainService inventory) : ISelectionStageHandler<ApplySelectedCharacterDailyRefillStage,EntryInventoryPreparation>
{
    public ValueTask<EntryInventoryPreparation> HandleAsync(CommandExecutionContext context,ApplySelectedCharacterDailyRefillStage stage,CancellationToken ct) =>
        ProductionSelectionStages.Select(inventory:inventory).DailyRefillAsync(context,stage.Session,stage.State,ct);
}
internal sealed class PublishSelectedCharacterSessionStageHandler(ISelectedSessionDomainService sessions,ISelectCharacterSessionEntryDomainService entry) : ISelectionStageHandler<PublishSelectedCharacterSessionStage,PublishedSelectedCharacterSession>
{
    public ValueTask<PublishedSelectedCharacterSession> HandleAsync(CommandExecutionContext context,PublishSelectedCharacterSessionStage stage,CancellationToken ct) =>
        ProductionSelectionStages.Select(sessions:sessions,entry:entry).PublishAsync(stage.Session,stage.State,ct);
}
// These three stages run in the session entry participants now (PvP lobby, quest synchronization, pet revival); the
// lifecycle fixture only reads the domain service each carries and hands it to the whole command.
internal sealed class MarkSelectedCharacterPvpReadyStageHandler(ISelectCharacterSessionEntryDomainService entry)
{
    public ISelectCharacterSessionEntryDomainService Entry => entry;
}
internal sealed class SynchronizeSelectedCharacterQuestsStageHandler(ISelectCharacterQuestEntryDomainService quests)
{
    public ISelectCharacterQuestEntryDomainService Quests => quests;
}
internal sealed class ReviveSelectedCharacterPetStageHandler(ISelectCharacterPetEntryDomainService pets)
{
    public ISelectCharacterPetEntryDomainService Pets => pets;
}
internal sealed class CompensateSelectedCharacterSessionStageHandler(ICommandSessionDeparture departure,ISelectedSessionDomainService sessions) : ISelectionStageHandler<CompensateSelectedCharacterSessionStage,CompensatedSelectedCharacterSession>
{
    public async ValueTask<CompensatedSelectedCharacterSession> HandleAsync(CommandExecutionContext context,CompensateSelectedCharacterSessionStage stage,CancellationToken ct)
    {
        await ProductionSelectionStages.Select(sessions:sessions,departure:departure).CompensateAsync(context,stage.Session,ct);
        return new(stage.Session.ConnectionId);
    }
}
internal sealed class PrepareReturnToSelectionStageHandler(IOnlineUserQueryDomainService users,ISelectedSessionDomainService sessions,ICharacterRosterDomainService characters) : ISelectionStageHandler<PrepareReturnToSelectionStage,PreparedReturnToSelection>
{
    public ValueTask<PreparedReturnToSelection> HandleAsync(CommandExecutionContext context,PrepareReturnToSelectionStage stage,CancellationToken ct) =>
        ProductionSelectionStages.Return(users,sessions,characters,null!).PrepareCoreAsync(stage.AccountId,stage.ConnectionId,stage.Generation,ct);
}
internal sealed class CompleteReturnToSelectionStageHandler(IOnlineUserQueryDomainService users,ISelectedSessionDomainService sessions,ICommandSessionDeparture departure) : ISelectionStageHandler<CompleteReturnToSelectionStage,CompletedReturnToSelection>
{
    public async ValueTask<CompletedReturnToSelection> HandleAsync(CommandExecutionContext context,CompleteReturnToSelectionStage stage,CancellationToken ct)
    {
        await ProductionSelectionStages.Return(users,sessions,null!,departure).CompleteAsync(context,stage.Prepared,ct);
        return new();
    }
}
// The isolation fixtures execute the production ownership and compensation algorithms. Only the
// footprint adapter over the departure is test owned; real runner and wire tests exercise production admission.
internal static class ProductionSelectionStages
{
    internal static GameSelectCharacterCommandHandler Select(IOnlineUserQueryDomainService? users=null,
        ISelectCharacterPreparationDomainService? preparation=null,ISelectedSessionDomainService? sessions=null,ICommandSessionDeparture? departure=null,
        ISelectCharacterEntryInventoryDomainService? inventory=null,ISelectCharacterSessionEntryDomainService? entry=null,
        IExpiredCharacterItemCleanupDomainService? expiredItems=null) =>
        new(users!,null!,null!,sessions!,new UnusedOutbox(),null!,departure!,new InlineUnits(),preparation!,
            inventory!,entry!,expiredItems!,null!,null!,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<Dfo.Server.Protocol.Game.SelectCharacter.GameSelectCharacterCommandHandler>.Instance,SelectCharacterDeliveryOptions.Everything,TimeProvider.System,
            relations: ProtocolAlgorithmFixture.Default<Dfo.Server.Abstractions.Relations.ICharacterRelationQueryDomainService>(), identities: ProtocolAlgorithmFixture.Default<ICharacterIdentityQueryDomainService>(), pvpRecords: ProtocolAlgorithmFixture.Default<Dfo.Server.Abstractions.Pvp.IPvpRecordDomainService>(),
            pvpTotalMatchTeams: ProtocolAlgorithmFixture.Default<Dfo.Server.Abstractions.Pvp.IPvpTotalMatchTeamDomainService>(),
            representativeSwitch: new Dfo.Server.Application.Pvp.PvpTotalMatchRepresentativeSwitchDomainService(),
            coordinator: null!, body: null!);
    internal static GameReturnToSelectionCommandHandler Return(IOnlineUserQueryDomainService users,ISelectedSessionDomainService sessions,
        ICharacterRosterDomainService characters,ICommandSessionDeparture departure) =>
        new(users,sessions,characters,TestRequired.InitialHonor,null!,departure,null!,null!,
            representativeSwitch: new Dfo.Server.Application.Pvp.PvpTotalMatchRepresentativeSwitchDomainService(),
            luckyCharacters: null!,
            rename: TestRequired.Absent<ICharacterRenameDomainService>(), clock: TimeProvider.System);
    private sealed class InlineUnits : ICommandWorkUnits
    {
        public ValueTask<T> WriteAsync<T>(CommandExecutionContext context,CommandWorkUnitDeclaration declaration,Func<CommandWorkUnit,CancellationToken,ValueTask<T>> action,CancellationToken ct=default) where T:notnull => action(null!,ct);
        public ValueTask<T> ReadOnlyAsync<T>(CommandExecutionContext context,CommandWorkUnitDeclaration declaration,Func<CancellationToken,ValueTask<T>> action,CancellationToken ct=default) where T:notnull => action(ct);
        public ValueTask<CommandWriteResult<T>> WriteResultAsync<T>(CommandExecutionContext context,CommandWorkUnitDeclaration declaration,Func<CommandWorkUnit,CancellationToken,ValueTask<T>> action,CancellationToken ct=default) where T:notnull => throw new NotSupportedException();
    }
    /// <summary>The real departure without its command gate: the stages run on contexts that carry no request.</summary>
    internal sealed class DepartureAdapter(Dfo.Server.Application.Sessions.Lifecycle.SessionDepartureCoordinator coordinator) : ICommandSessionDeparture
    {
        public void RecordDisconnectedDeliveryFailure(CommandExecutionContext context, Exception cause) => throw new NotSupportedException("This fixture only drives selection stages.");
        public ValueTask<Dfo.Server.Application.Sessions.Lifecycle.SessionDepartureResult> DepartAsync(CommandExecutionContext context,
            SelectedSessionIdentity session,bool notifyOwner,CancellationToken cancellationToken) =>
            Dfo.Server.Application.Tests.Sessions.Lifecycle.SessionDepartureComposition.DepartUngatedAsync(coordinator,session,notifyOwner);
    }
    private sealed class UnusedOutbox : Dfo.Server.Protocol.Game.IGameCommandOutbox
    {
        public ValueTask RegisterCmdAsync(NetworkConnectionId id,Dfo.Server.Protocol.Game.IGameCmdMessage m,CancellationToken ct)=>throw new NotSupportedException();
        public ValueTask RegisterNotiAsync(NetworkConnectionId id,Dfo.Server.Protocol.Game.IGameNotiMessage m,CancellationToken ct)=>throw new NotSupportedException();
        public ValueTask RegisterBatchAsync(NetworkConnectionContext c,IReadOnlyList<Dfo.Server.Protocol.Game.IGameServerMessage> m,CancellationToken ct)=>throw new NotSupportedException();
        public ValueTask RegisterExplicitAsync(NetworkConnectionId id,Dfo.Server.Protocol.Game.GameExplicitMessageDelivery m,CancellationToken ct)=>throw new NotSupportedException();
    }
}
