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
// What the selection lifecycle fixture records it saw, named after the units and domain calls the selection used to
// dispatch as stages: the selecting unit, the steps of the one pre-publication unit, publication, the duel lobby's plan,
// the quest and pet participants' units, the puppets, housing and Tau steps. They carry nothing; nothing handles them.
internal sealed record PrepareSelectedCharacterSessionStage;
internal sealed record CleanupExpiredCharacterItemsStage;
internal sealed record PrepareSelectedCharacterStateStage;
internal sealed record ApplySelectedCharacterDailyRefillStage;
internal sealed record PublishSelectedCharacterSessionStage;
internal sealed record MarkSelectedCharacterPvpReadyStage;
internal sealed record SynchronizeSelectedCharacterQuestsStage;
internal sealed record ReviveSelectedCharacterPetStage;
internal sealed record PrepareReturnToSelectionStage(
    AccountId AccountId, NetworkConnectionId ConnectionId, long Generation)
    : ISelectionStage<PreparedReturnToSelection>;
internal sealed record CompleteReturnToSelectionStage(PreparedReturnToSelection Prepared)
    : ISelectionStage<CompletedReturnToSelection>;
internal sealed record CompletedReturnToSelection;
internal sealed record EnsureDailyContractPuppetsStage;
internal sealed record InitializeHousingStage;
internal sealed record RefillTauStage;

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
