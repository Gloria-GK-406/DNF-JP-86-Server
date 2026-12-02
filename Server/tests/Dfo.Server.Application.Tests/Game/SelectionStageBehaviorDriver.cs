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
    : ISelectionStage<SelectedSessionIdentity>;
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

// Preflight, the previous session's departure and the selection are the entry coordinator's fixed steps now; the
// lifecycle fixture only reads the domain services this stage carries and hands them to the whole command.
internal sealed class PrepareSelectedCharacterSessionStageHandler(IOnlineUserQueryDomainService users,ISelectCharacterPreparationDomainService preparation,ISelectedSessionDomainService sessions,ICommandSessionDeparture departure)
{
    public IOnlineUserQueryDomainService Users => users;
    public ISelectCharacterPreparationDomainService Preparation => preparation;
    public ISelectedSessionDomainService Sessions => sessions;
    public ICommandSessionDeparture Departure => departure;
}
// These three stages run inside the one pre-publication transaction now (the expired items participant, the snapshot
// read with the spawn and container participants around it, the daily refill participant); the lifecycle fixture only
// reads the domain service each carries and hands it to the whole command.
internal sealed class CleanupExpiredCharacterItemsStageHandler(IExpiredCharacterItemCleanupDomainService expiredItems)
{
    public IExpiredCharacterItemCleanupDomainService ExpiredItems => expiredItems;
}
internal sealed class PrepareSelectedCharacterStateStageHandler(ISelectCharacterPreparationDomainService preparation,ISelectCharacterEntryInventoryDomainService inventory)
{
    public ISelectCharacterPreparationDomainService Preparation => preparation;
    public ISelectCharacterEntryInventoryDomainService Inventory => inventory;
}
internal sealed class ApplySelectedCharacterDailyRefillStageHandler(ISelectCharacterEntryInventoryDomainService inventory)
{
    public ISelectCharacterEntryInventoryDomainService Inventory => inventory;
}
// Publication is the entry coordinator's fixed step now; the lifecycle fixture only reads the services it carries.
internal sealed class PublishSelectedCharacterSessionStageHandler(ISelectedSessionDomainService sessions,ISelectCharacterSessionEntryDomainService entry)
{
    public ISelectedSessionDomainService Sessions => sessions;
    public ISelectCharacterSessionEntryDomainService Entry => entry;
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
// A failed selection is not compensated any more (D9); the departure this carries is the one a replaced session
// leaves through, which the lifecycle fixture hands to the whole command.
internal sealed class CompensateSelectedCharacterSessionStageHandler(ICommandSessionDeparture departure,ISelectedSessionDomainService sessions)
{
    public ICommandSessionDeparture Departure => departure;
    public ISelectedSessionDomainService Sessions => sessions;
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
// The isolation fixtures execute the production return-to-selection algorithm. Only the footprint adapter over the
// departure is test owned; real runner and wire tests exercise production admission.
internal static class ProductionSelectionStages
{
    internal static GameReturnToSelectionCommandHandler Return(IOnlineUserQueryDomainService users,ISelectedSessionDomainService sessions,
        ICharacterRosterDomainService characters,ICommandSessionDeparture departure) =>
        new(users,sessions,characters,TestRequired.InitialHonor,null!,departure,null!,null!,
            representativeSwitch: new Dfo.Server.Application.Pvp.PvpTotalMatchRepresentativeSwitchDomainService(),
            luckyCharacters: null!,
            rename: TestRequired.Absent<ICharacterRenameDomainService>(), clock: TimeProvider.System);
    /// <summary>The real departure without its command gate: the stages run on contexts that carry no request.</summary>
    internal sealed class DepartureAdapter(Dfo.Server.Application.Sessions.Lifecycle.SessionDepartureCoordinator coordinator) : ICommandSessionDeparture
    {
        public void RecordDisconnectedDeliveryFailure(CommandExecutionContext context, Exception cause) => throw new NotSupportedException("This fixture only drives selection stages.");
        public ValueTask<Dfo.Server.Application.Sessions.Lifecycle.SessionDepartureResult> DepartAsync(CommandExecutionContext context,
            SelectedSessionIdentity session,bool notifyOwner,CancellationToken cancellationToken) =>
            Dfo.Server.Application.Tests.Sessions.Lifecycle.SessionDepartureComposition.DepartUngatedAsync(coordinator,session,notifyOwner);
    }
}
