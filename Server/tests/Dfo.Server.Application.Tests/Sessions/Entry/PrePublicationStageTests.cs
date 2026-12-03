using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Tests.Transactions;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Persistence.Database;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.EntryInventory;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Protocol.Game.TownProjection;
using Dfo.Server.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using static Dfo.Server.Application.Tests.Commands.ProtocolCommandExecutionTests;
using static Dfo.Server.Application.Tests.Sessions.SessionDepartureHarness;

namespace Dfo.Server.Application.Tests.Sessions.Entry;

/// <summary>
/// The selection's pre-publication stage as one transaction, through the production participants and the production
/// work units: what its failures take back, and how a refusal reaches the selection.
/// </summary>
/// <remarks>
/// RQ-009 (b) and (c) are D9 differences. Before the stage was one transaction, the expired item cleanup, the stored spawn
/// and every write before the refill had committed in units of their own when the refill failed, and the entry batch had
/// already been registered. Now a failed refill takes all of them back and nothing of the batch is registered.
/// </remarks>
[Trait("Category", "Unit")]
public sealed class PrePublicationStageTests
{
    private static readonly SelectedSessionIdentity Entering = SelectedSessionIdentity.Create(new(7), new(70), new("entry:7"), 1, 10011);

    // ---- D9: one transaction ---------------------------------------------------------------------------------------

    /// <summary>
    /// RQ-009 (b), (c): through the whole selection, a refill that fails takes back the contract puppets, the housing
    /// and the stored spawn made before it, and not one frame of the entry batch is registered.
    /// </summary>
    [Fact]
    public async Task A_failed_refill_takes_back_every_earlier_write_and_registers_no_batch_frame()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        NetworkConnectionContext connection = null!;
        await world.RunAsync(() => connection = world.Connect("Game:next", SelectingAccount));

        var error = await Assert.ThrowsAnyAsync<Exception>(() => world.SelectAsync(connection, entry: new SessionEntryOptions
        {
            RealEntryBatch = true,
            DurableEntryWrites = true,
            FailAt = "refill",
        }));
        await world.Xo.SettledAsync();

        Assert.IsType<InjectedEntryFailure>(error);
        Assert.Equal(["housing", "puppets", "refill"], world.EntryCommits.RolledBack.Order(StringComparer.Ordinal));
        Assert.Empty(world.EntryCommits.Committed);
        Assert.Equal([SelectedCharacter], world.Positions.RolledBack);
        Assert.Empty(world.Positions.Committed);
        Assert.DoesNotContain(world.Xo.Messages(connection.ConnectionId), message => message is CharacterEntryAcceptedMessage
            or CurrentUserStateMessage or FriendListStateMessage or CharacterPositionStateMessage);
        Assert.True(world.Xo.CloseRegistered(connection.ConnectionId));
    }

    [Fact]
    public async Task A_refill_sql_failure_rolls_back_the_stored_spawn_and_closes_the_exact_connection()
    {
        await using var world = await SessionDepartureHarness.CreateAsync();
        var path = Path.Combine(Path.GetTempPath(), $"dfo-entry-refill-{Guid.NewGuid():N}.db");
        try
        {
            var database = new SqliteDatabase(path, world.Scope);
            await using (var connection = new SqliteConnection(database.ConnectionString))
            {
                await connection.OpenAsync();
                await using var command = connection.CreateCommand();
                command.CommandText = """
                    INSERT INTO accounts(account_id,m_id) VALUES(501,'entry-refill');
                    INSERT INTO characters(character_id,account_id,name,town_id) VALUES(501,501,'entry',1);
                    INSERT INTO character_stats(character_id,carried_gold) VALUES(501,100);
                    CREATE TRIGGER fail_refill BEFORE UPDATE OF carried_gold ON character_stats
                    WHEN (SELECT town_id FROM characters WHERE character_id=NEW.character_id)=8
                    BEGIN SELECT RAISE(ABORT,'refill after spawn'); END;
                    """;
                await command.ExecuteNonQueryAsync();
            }

            var next = TestGameplay.Run(world.Xo.Services, () => world.Connect("Game:sqlite-entry", SelectingAccount));
            var error = await Assert.ThrowsAsync<SqliteException>(() => world.SelectAsync(next, entry: new SessionEntryOptions
            {
                RealEntryBatch = true,
                Spawn = TestRequired.Absent<ISelectCharacterSpawnDomainService>((method, args) =>
                    method.Name == nameof(ISelectCharacterSpawnDomainService.PlaceAtSpawnAsync)
                        ? StoreSpawn((SelectCharacterResult)args![1]!, (CancellationToken)args[2]!) : null),
                Inventory = TestRequired.Absent<ISelectCharacterEntryInventoryDomainService>((method, args) =>
                    method.Name switch
                    {
                        nameof(ISelectCharacterEntryInventoryDomainService.PrepareLeaseAsync) =>
                            ValueTask.FromResult((SelectCharacterResult)args![1]!),
                        nameof(ISelectCharacterEntryInventoryDomainService.ApplyDailyRefillAsync) =>
                            Refill((SelectCharacterResult)args![1]!, (CancellationToken)args[2]!),
                        _ => null,
                    }),
            }));
            Assert.Contains("refill after spawn", error.Message);
            await world.Xo.SettledAsync();

            Assert.Equal((1L, 100L), await database.ReadAsync(async (command, ct) =>
            {
                command.CommandText = """
                    SELECT town_id,carried_gold FROM characters JOIN character_stats USING(character_id)
                    WHERE character_id=501
                    """;
                await using var reader = await command.ExecuteReaderAsync(ct);
                Assert.True(await reader.ReadAsync(ct));
                return (reader.GetInt64(0), reader.GetInt64(1));
            }, default));
            Assert.DoesNotContain(world.Xo.Messages(next.ConnectionId), message => message is CharacterEntryAcceptedMessage
                or CurrentUserStateMessage or CharacterPositionStateMessage);
            Assert.Same(next, Assert.Single(world.Xo.Recorder.Entries, entry => entry.IsClose).Connection);
            Assert.False(world.Sessions.IsInWorld(Assert.IsType<SelectedSessionIdentity>(world.Sessions.Find(SelectingAccount))));
            await world.DisconnectAsync(next);
            await world.Xo.SettledAsync();
            Assert.Null(world.Sessions.Find(SelectingAccount));

            async ValueTask<SelectCharacterResult> StoreSpawn(SelectCharacterResult result, CancellationToken ct)
            {
                await database.WriteAsync(async (command, token) =>
                {
                    command.CommandText = "UPDATE characters SET town_id=8 WHERE character_id=501";
                    Assert.Equal(1, await command.ExecuteNonQueryAsync(token));
                }, ct);
                return result;
            }

            async ValueTask<EntryInventoryPreparation> Refill(SelectCharacterResult result, CancellationToken ct)
            {
                await database.WriteAsync(async (command, token) =>
                {
                    command.CommandText = "UPDATE character_stats SET carried_gold=200 WHERE character_id=501";
                    await command.ExecuteNonQueryAsync(token);
                }, ct);
                return new(result, []);
            }
        }
        finally
        {
            using var pool = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path }.ToString());
            SqliteConnection.ClearPool(pool);
            File.Delete(path);
        }
    }

    /// <summary>
    /// RQ-009 (b): the expired item cleanup and the stored spawn share the refill's transaction, so its failure takes them
    /// back too, and the batch the body handed over before it is never registered.
    /// </summary>
    [Fact]
    public async Task A_failed_refill_takes_back_the_expired_item_cleanup_and_the_spawn()
    {
        await using var world = new CommandWorld();
        var transactions = world.Services.GetRequiredService<IDomainTransactionAccessor>();
        var expired = new RecordingParticipant("expired", [], true);
        // One participant per transaction may still fail its commit; the spawn joins as one that cannot.
        var spawn = new RecordingParticipant("spawn", [], false);
        var registered = new List<string>();
        var failure = new IOException("refill");
        var coordinator = Coordinator(world, registered,
            new ExpiredItemsEntryParticipant(TestRequired.Absent<IExpiredCharacterItemCleanupDomainService>((method, _) =>
            {
                transactions.Current!.Enlist("expired", () => expired);
                return ValueTask.FromResult(new ExpiredItemCleanupResult(true, []));
            })),
            new SpawnPlacementEntryParticipant(TestRequired.Absent<ISelectCharacterSpawnDomainService>((method, args) =>
            {
                transactions.Current!.Enlist("spawn", () => spawn);
                return ValueTask.FromResult((SelectCharacterResult)args![1]!);
            })),
            new DailyRefillEntryParticipant(TestRequired.Absent<ISelectCharacterEntryInventoryDomainService>((method, _) =>
                method.Name == nameof(ISelectCharacterEntryInventoryDomainService.ApplyDailyRefillAsync)
                    ? ValueTask.FromException<EntryInventoryPreparation>(failure) : null)));
        Exception? thrown = null;
        world.Settings.Action = async context =>
        {
            try { await RunAsync(coordinator, context); }
            catch (Exception error) { thrown = error; throw; }
            return 1;
        };

        await Assert.ThrowsAnyAsync<Exception>(() => world.Internal(new InternalProbe()).AsTask());

        Assert.Same(failure, thrown);
        Assert.True(expired.RolledBack);
        Assert.True(spawn.RolledBack);
        Assert.False(expired.Applied);
        Assert.False(spawn.Applied);
        Assert.Empty(registered);
    }

    // ---- the expired item refusal ----------------------------------------------------------------------------------

    public static TheoryData<string> Refusals => ["not owned", "cleanup fails", "cleanup fails after marking a rollback"];

    /// <summary>
    /// Through the production work units, a refusal leaves the stage as the refusal itself, not wrapped in what the
    /// rollback left behind, and it is the request's one failure: the selection answers it with the rejection pair.
    /// </summary>
    [Theory]
    [MemberData(nameof(Refusals))]
    public async Task An_expired_item_refusal_is_the_requests_one_failure_and_stays_unwrapped(string refusal)
    {
        await using var world = new CommandWorld();
        var transactions = world.Services.GetRequiredService<IDomainTransactionAccessor>();
        var cleaned = new RecordingParticipant("expired", [], true);
        var cause = new IOException("database write failed");
        var registered = new List<string>();
        var coordinator = Coordinator(world, registered,
            new ExpiredItemsEntryParticipant(TestRequired.Absent<IExpiredCharacterItemCleanupDomainService>((method, _) =>
            {
                var transaction = transactions.Current!;
                transaction.Enlist("expired", () => cleaned);
                if (refusal == "not owned") return ValueTask.FromResult(new ExpiredItemCleanupResult(false, []));
                if (refusal == "cleanup fails after marking a rollback") transaction.RequireRollback();
                return ValueTask.FromException<ExpiredItemCleanupResult>(cause);
            })));
        Exception? thrown = null;
        var onlyFailure = false;
        world.Settings.Action = async context =>
        {
            try { await RunAsync(coordinator, context); }
            catch (Exception error)
            {
                thrown = error;
                onlyFailure = context.Request!.HasOnlyFailure(error);
                throw;
            }
            return 1;
        };

        await Assert.ThrowsAnyAsync<Exception>(() => world.Internal(new InternalProbe()).AsTask());

        var refused = Assert.IsType<SessionEntryRefusedException>(thrown);
        Assert.True(onlyFailure);
        Assert.True(cleaned.RolledBack);
        Assert.Empty(registered);
        Assert.Equal((ExpiredItemsEntryParticipant.RejectionCode, ExpiredItemsEntryParticipant.RejectionNotice),
            (refused.Refusal.ErrorCode, refused.Refusal.Message));
        var reason = Assert.IsType<InvalidOperationException>(refused.Refusal.Cause);
        if (refusal == "not owned") Assert.Null(reason.InnerException);
        else Assert.Same(cause, reason.InnerException);
    }

    /// <summary>A cleanup that was cancelled is not refused: the cancellation ends the selection as it is.</summary>
    [Fact]
    public async Task A_cancelled_expired_item_cleanup_is_not_a_refusal()
    {
        await using var world = new CommandWorld();
        var cancelled = new OperationCanceledException("cancelled");
        var coordinator = Coordinator(world, [],
            new ExpiredItemsEntryParticipant(TestRequired.Absent<IExpiredCharacterItemCleanupDomainService>((_, _) =>
                ValueTask.FromException<ExpiredItemCleanupResult>(cancelled))));
        Exception? thrown = null;
        world.Settings.Action = async context =>
        {
            try { await RunAsync(coordinator, context); }
            catch (Exception error) { thrown = error; throw; }
            return 1;
        };

        await Assert.ThrowsAnyAsync<Exception>(() => world.Internal(new InternalProbe()).AsTask());

        Assert.Same(cancelled, thrown);
    }

    // ---- the world -------------------------------------------------------------------------------------------------

    /// <summary>The production coordinator over the production work units and fence; registrations are only recorded.</summary>
    private static SessionEntryCoordinator Coordinator(CommandWorld world, List<string> registered,
        params ISessionEntryParticipant[] participants) =>
        new(participants, world.Services.GetRequiredService<ICommandWorkUnits>(),
            world.Services.GetRequiredService<IParticipantTransactionFence>(), TestRequired.Absent<IOnlineUserQueryDomainService>(),
            TestRequired.Absent<ISelectedSessionDomainService>((method, _) =>
                method.Name == nameof(ISelectedSessionDomainService.IsSelected) ? true : null),
            TestRequired.Absent<IGameCommandOutbox>((method, _) =>
            {
                registered.Add(method.Name);
                return ValueTask.CompletedTask;
            }),
            TestRequired.Absent<ICommandProjections>((method, _) =>
            {
                registered.Add(method.Name);
                return null;
            }),
            TestRequired.Absent<Dfo.Server.Abstractions.Channel.IChannelEntryDomainService>(), TestRequired.Absent<Dfo.Server.Application.Commands.ICommandSessionDeparture>(),
            TestRequired.Absent<Dfo.Server.Abstractions.Networking.ICommandConnectionClosures>(), TestRequired.Absent<Dfo.Server.Abstractions.Characters.ISelectCharacterPreparationDomainService>(),
            TestRequired.Absent<Dfo.Server.Abstractions.Sessions.ISelectCharacterSessionEntryDomainService>(), TestRequired.Absent<Dfo.Server.Protocol.Game.SelectCharacter.Entry.ISessionEntryBody>(),
            Dfo.Server.Protocol.Game.SelectCharacter.SelectCharacterDeliveryOptions.Everything, NullLogger<SessionEntryCoordinator>.Instance);

    /// <summary>The pre-publication stage for <see cref="Entering"/>, with a body that hands over a frame at each body slot.</summary>
    private static async Task RunAsync(SessionEntryCoordinator coordinator, CommandExecutionContext context)
    {
        var connection = new NetworkConnectionContext(Entering.ConnectionId, NetworkEndpointKind.Game, 10011);
        var entry = new SessionEntryState(connection, Entering.AccountId, 3,
            new ChannelEntryIdentity(1, 10011, ChannelEntryKind.General), sendsTrailingFrames: true);
        entry.Select(Entering, SessionEntryCoordinatorTests.Opaque<ActiveCharacterState>());
        await coordinator.RunPrePublicationAsync(context, entry,
            (_, _) => ValueTask.FromResult(SessionEntryCoordinatorTests.Opaque<SelectCharacterResult>()),
            new FramePerSlot(), CancellationToken.None);
    }

    private sealed class FramePerSlot : ISessionEntryBody
    {
        public ValueTask WriteAsync(SessionEntrySlot slot, SessionEntryState entry, ISessionEntryFrames frames,
            CancellationToken cancellationToken) => frames.RegisterAsync(new BodyFrame(slot.Name), cancellationToken);
    }

    private sealed record BodyFrame(string Slot) : IGameNotiMessage
    {
        public Dfo.Server.Data.Networking.ServerMessageType MessageType =>
            Dfo.Server.Data.Networking.ServerMessageType.GameStateSynchronization;
    }
}
