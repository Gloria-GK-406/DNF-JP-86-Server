using Dfo.Server.Abstractions.Accounts;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Application.Execution;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Parties;
using Dfo.Server.Protocol.Game.CharacterDeath;
using Dfo.Server.Protocol.Game.DeleteItem;
using Dfo.Server.Protocol.Game.DungeonClear;
using Dfo.Server.Protocol.Game.DungeonEntry;
using Dfo.Server.Protocol.Game.DungeonSelection;
using Dfo.Server.Protocol.Game.FinishLoading;
using Dfo.Server.Protocol.Game.GroundPickup;
using Dfo.Server.Protocol.Game.IllusionTowerContinue;
using Dfo.Server.Protocol.Game.IllusionTowerInfo;
using Dfo.Server.Protocol.Game.IllusionTowerMap;
using Dfo.Server.Protocol.Game.IllusionTowerRanking;
using Dfo.Server.Protocol.Game.IllusionTowerReward;
using Dfo.Server.Protocol.Game.MonsterDeath;
using Dfo.Server.Protocol.Game.TownProjection;
using Dfo.Server.Protocol.Game.Weakness;
using Dfo.Server.Protocol.Game;
using Microsoft.Extensions.Hosting;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Sessions;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.AccountRoster;
using Dfo.Server.Protocol.Game.CharacterRename;
using Dfo.Server.Protocol.Game.HonorLevel;
using Dfo.Server.Protocol.Game.Party;
using Dfo.Server.Protocol.Game.PvpTotalMatchTeam;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Protocol.Game.LuckyCharacter;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.ReturnToSelection;

public sealed record GameReturnToSelectionCommand(NetworkDispatchContext Dispatch, ReturnToSelectionRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}
internal sealed class GameReturnToSelectionCommandHandler(IOnlineUserQueryDomainService users,
    ISelectedSessionDomainService sessions, ICharacterRosterDomainService rosterCharacters,
    IAccountHonorDomainService honor,
    ICommandWorkUnits units, ICommandSelectedSessionCleanup cleanup, IGameCommandOutbox outbox,
    ICommandProjections projections, ICommandConnectionClosures closures, IPartyService parties,
    IPartyProjectionStateDomainService projectionState,
    IOutboundOrdering ordering,
    IPvpTotalMatchRepresentativeSwitchDomainService representativeSwitch,
    Dfo.Server.Abstractions.Events.ILuckyCharacterPlayerDomainService luckyCharacters,
    Dfo.Server.Protocol.Game.AntonRaid.AntonRaidSquadProjection raidSquads,
    ICharacterRenameDomainService rename, TimeProvider clock)
    : ICommandHandler<GameReturnToSelectionCommand, bool>,
      ICommandHandler<GameActivateCharacterRenameCardCommand, CharacterRenameCardStatus>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameReturnToSelectionCommand command, CancellationToken ct)
    {
        var connection = command.Dispatch.Connection;
        var connectionId = connection.ConnectionId;
        if (!users.TryGetByConnection(connectionId, out var online) || online?.AccountId is not { } accountId)
            throw new InvalidOperationException("Return-to-selection requires an authenticated connection.");
        try
        {
            var prepared = await units.WriteAsync(execution, new("PrepareReturnToSelection", []),
                (_, token) => PrepareCoreAsync(accountId, connectionId, online.Generation, token), ct).ConfigureAwait(false);
            var completed = await CompleteAsync(execution, prepared, ct).ConfigureAwait(false);
            if (completed is { } plan) await DeliverCleanupAsync(plan, ct).ConfigureAwait(false);
            await RegisterSelectionProjectionAsync(connection, prepared, ct).ConfigureAwait(false);
            return true;
        }
        catch (Exception error)
        {
            await CloseFailedReturnAsync(connection, error).ConfigureAwait(false);
            throw;
        }
    }

    public async ValueTask<CharacterRenameCardStatus> HandleAsync(
        CommandExecutionContext execution, GameActivateCharacterRenameCardCommand command, CancellationToken ct)
    {
        if (GameRequestFreshness.IsStale(command.Request.Metadata))
            return CharacterRenameCardStatus.Unavailable;
        var connection = command.Dispatch.Connection;
        var connectionId = connection.ConnectionId;
        if (command.Request.Slot is not { } slot || !sessions.TryGetInWorld(connectionId, out var session))
        {
            await outbox.RegisterCmdAsync(connectionId, new ActivateCharacterRenameCardResponse(CharacterRenameCardStatus.Unavailable), ct)
                .ConfigureAwait(false);
            return CharacterRenameCardStatus.Unavailable;
        }

        var activation = await units.WriteAsync(execution, new("activate-character-rename-card", []),
            (_, token) => rename.ActivateAsync(session, slot, token), ct).ConfigureAwait(false);
        await outbox.RegisterCmdAsync(connectionId, new ActivateCharacterRenameCardResponse(activation.Status), ct).ConfigureAwait(false);
        if (activation.Status != CharacterRenameCardStatus.Activated)
            return activation.Status;

        var gameSlot = A21InventoryLayout.ToGameSlot(slot);
        var at = clock.GetUtcNow();
        var inventory = activation.Remaining is { } remaining
            ? GameInventoryDelivery.Notification(new(gameSlot.Space, [new(null, gameSlot.Index, remaining.ToCore())], at))
            : GameInventoryDelivery.ClearedSlotNotification(gameSlot.Space, gameSlot.Index, at);
        await outbox.RegisterNotiAsync(connectionId, inventory, ct).ConfigureAwait(false);

        if (!users.TryGetByConnection(connectionId, out var online) || online?.AccountId != session.AccountId)
            throw new InvalidOperationException("The character that activated the rename card is no longer authenticated.");
        try
        {
            var prepared = await units.WriteAsync(execution, new("PrepareReturnToSelection", []),
                (_, token) => PrepareCoreAsync(session.AccountId, connectionId, online.Generation, token), ct).ConfigureAwait(false);
            if (prepared.Session != session)
                throw new InvalidOperationException("The character that activated the rename card is no longer selected.");
            var completed = await CompleteAsync(execution, prepared, ct).ConfigureAwait(false);
            if (completed is { } plan) await DeliverCleanupAsync(plan, ct).ConfigureAwait(false);
            await RegisterSelectionProjectionAsync(connection, prepared, ct).ConfigureAwait(false);
            return activation.Status;
        }
        catch (Exception error)
        {
            await CloseFailedReturnAsync(connection, error).ConfigureAwait(false);
            throw;
        }
    }

    private async ValueTask RegisterSelectionProjectionAsync(NetworkConnectionContext connection,
        PreparedReturnToSelection prepared, CancellationToken ct)
    {
        var connectionId = connection.ConnectionId;
        if (prepared.ResetKnightDeck)
            await outbox.RegisterNotiAsync(connectionId,
                new KnightShieldDeckMessage(new int[KnightShieldDeck.SlotCount]), ct).ConfigureAwait(false);
        await outbox.RegisterCmdAsync(connectionId, new ReturnToSelectionResponse(), ct).ConfigureAwait(false);
        await LuckyCharacterRosterProjection.RegisterAsync(luckyCharacters, outbox, connection, ct).ConfigureAwait(false);
        await outbox.RegisterNotiAsync(connectionId, new AccountCharacterRosterResponse(prepared.Roster, AnswersRosterQuery: false), ct).ConfigureAwait(false);
        if (prepared.Session is not null)
            representativeSwitch.PublishRoster(connection, prepared.AccountId);
        var standing = await honor.ReadAsync(prepared.AccountId, ct).ConfigureAwait(false);
        await outbox.RegisterNotiAsync(connectionId, new HonorLevelInfoNotice(standing), ct).ConfigureAwait(false);
    }

    private async ValueTask CloseFailedReturnAsync(NetworkConnectionContext connection, Exception error)
    {
        if (error is SelectedSessionCleanupFailure cleanupFailure)
        {
            try { await DeliverCleanupAsync(cleanupFailure.NotificationPlan, CancellationToken.None).ConfigureAwait(false); }
            catch { /* Keep the teardown failure primary. */ }
        }
        await closures.RequestCloseAsync(connection, CancellationToken.None).ConfigureAwait(false);
    }

    internal async ValueTask<PreparedReturnToSelection> PrepareCoreAsync(Dfo.Server.Data.Accounts.AccountId accountId,
        NetworkConnectionId connectionId, long generation, CancellationToken token)
    {
            ReturnToSelectionOwnership.Require(users, sessions, accountId, connectionId, generation);
            var session = sessions.Find(accountId);
            var roster = await rosterCharacters.GetAccountRosterWithAppearanceAsync(accountId, token).ConfigureAwait(false);
            var reset = session is not null && roster.Characters.Any(
                character => character.CharacterId == session.CharacterId && character.Job == KnightShieldDeck.Job);
            return new PreparedReturnToSelection(accountId, connectionId, generation, session, roster, reset);
    }
    internal async ValueTask<SelectedSessionCleanupNotificationPlan?> CompleteAsync(CommandExecutionContext execution,
        PreparedReturnToSelection prepared, CancellationToken ct)
    {
        ReturnToSelectionOwnership.Require(users, sessions, prepared.AccountId, prepared.ConnectionId, prepared.Generation);
        if (prepared.Session is { } held ? sessions.StandingOf(held) is null : sessions.Find(prepared.AccountId) is not null)
            throw new InvalidOperationException("Return-to-selection session changed after preparation.");
        if (prepared.Session is not { } session) return null;
        return await cleanup.CleanupAsync(execution, session, includeOwner: false, cancellationToken: ct).ConfigureAwait(false);
    }
    private ValueTask DeliverCleanupAsync(SelectedSessionCleanupNotificationPlan plan, CancellationToken ct) =>
        CleanupNotificationStages.DeliverAsync(plan, outbox, projections, projectionState, parties, ordering, raidSquads, ct);
}
