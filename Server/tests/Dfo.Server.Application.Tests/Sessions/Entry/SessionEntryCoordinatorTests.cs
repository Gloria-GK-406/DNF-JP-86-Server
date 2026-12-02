using System.Runtime.CompilerServices;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Tests.Sessions.Lifecycle;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.OnlineUsers;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.SelectCharacter;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Dfo.Server.Testing;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Application.Tests.Sessions.Entry;

/// <summary>
/// RQ-003 mechanism (AC-003): the entry coordinator owns every boundary and every registration. Before publication
/// one write transaction holds every participant and the frames follow its commit in slot order; after publication a
/// write slot's participant and each of its next steps get a transaction of their own, a slot without one registers
/// at once, a tolerant slot fails alone and any other failure ends the entry.
/// </summary>
/// <remarks>
/// The participants are test doubles. A durable write goes through <see cref="SessionDepartureCoordinatorTests.Store"/>,
/// which joins the ambient transaction the way a domain store does, so commits and rollbacks are what the store saw.
/// Registrations are logged with whether a transaction was still open when they were made.
/// </remarks>
[Trait("Category", "Unit")]
public sealed class SessionEntryCoordinatorTests
{
    private static readonly SelectedSessionIdentity Entering =
        SelectedSessionIdentity.Create(new(7), new(70), new("entry:7"), 1, 10011);

    // ---- before publication ---------------------------------------------------------------------------------------

    [Fact]
    public async Task Before_publication_every_participant_shares_one_transaction_and_its_frames_follow_the_commit_in_slot_order()
    {
        var world = new Entries();
        var recovered = Opaque<ActiveCharacterState>();
        var read = Opaque<SelectCharacterResult>();
        var refilled = Opaque<SelectCharacterResult>();
        ActiveCharacterState? readFrom = null;
        var coordinator = world.Coordinator(
            // Registered out of slot order: the slot table decides, not the registration.
            world.Participant(SessionEntrySlots.DailyRefill, async (context, token) =>
            {
                world.Store.Write("refill");
                context.Replace(refilled);
                await context.Frames.RegisterAsync(new Noti("refill"), token);
            }),
            world.Participant(SessionEntrySlots.ExpiredItems, async (context, token) =>
            {
                world.Store.Write("expired");
                await context.Frames.RegisterAsync(new Cmd("expired"), token);
            }),
            world.Participant(SessionEntrySlots.DungeonEffectRecovery, (context, _) =>
            {
                context.ReplaceCharacter(recovered);
                return ValueTask.CompletedTask;
            }),
            world.Participant(SessionEntrySlots.SpawnPlacement, (_, _) =>
            {
                world.Store.Write("spawn");
                return ValueTask.CompletedTask;
            }),
            world.Participant(SessionEntrySlots.BatchAfterHotkeys, (context, token) =>
                context.Frames.RegisterExplicitAsync(new([new Noti("record"), new Cmd("team")], []), token)),
            world.Participant(SessionEntrySlots.BatchRelations, (context, token) =>
                context.Frames.NotifyAsync(new NotificationAudience.TheseSessions([context.Session]), new Notice("friends"), token)));

        await world.RunAsync(async (execution, entry) =>
        {
            entry.Select(Entering, Opaque<ActiveCharacterState>());
            await coordinator.RunPrePublicationAsync(execution, entry, (character, _) =>
            {
                readFrom = character;
                world.Log.Add("read snapshot");
                return ValueTask.FromResult(read);
            }, world.Body, CancellationToken.None);
            Assert.Same(refilled, entry.Snapshot);
        });

        Assert.Equal([SessionEntryCoordinator.PrePublicationUnitName], world.Units.Select(unit => unit.Name));
        Assert.Empty(Assert.Single(world.Units).Participants);
        Assert.Same(recovered, readFrom);
        Assert.Equal(["expired", "spawn", "refill"], world.Store.Committed);
        Assert.Equal(
        [
            "begin PrepareSelectedCharacterEntry", "read snapshot", "commit PrepareSelectedCharacterEntry",
            "cmd expired",
            "noti body BatchOpening", "noti body BatchBody",
            "explicit record,team",
            "noti body BatchEvents", "noti body BatchWallet",
            "notify friends",
            "noti body BatchClosing",
            "noti refill",
            "noti body PrePublicationSupplement",
        ], world.Log);
        // The batch reads the snapshot before the refill replaced it; the supplement reads the replacement.
        Assert.Same(read, world.BodySnapshots[SessionEntrySlots.BatchClosing]);
        Assert.Same(refilled, world.BodySnapshots[SessionEntrySlots.PrePublicationSupplement]);
    }

    [Fact]
    public async Task A_failure_before_publication_rolls_back_the_whole_stage_and_registers_nothing()
    {
        var world = new Entries();
        var failure = new InvalidDataException("lease");
        var coordinator = world.Coordinator(
            world.Participant(SessionEntrySlots.ExpiredItems, async (context, token) =>
            {
                world.Store.Write("expired");
                await context.Frames.RegisterAsync(new Cmd("expired"), token);
            }),
            world.Participant(SessionEntrySlots.ContainerLease, (_, _) => throw failure),
            world.Participant(SessionEntrySlots.DailyRefill, (_, _) => throw new InvalidOperationException("not reached")));

        var error = await Assert.ThrowsAsync<InvalidDataException>(() => world.RunPrePublicationAsync(coordinator));

        Assert.Same(failure, error);
        Assert.Empty(world.Store.Committed);
        Assert.Equal(["expired"], world.Store.RolledBack);
        Assert.Equal(["begin PrepareSelectedCharacterEntry", "read snapshot", "rollback PrepareSelectedCharacterEntry"], world.Log);
    }

    [Fact]
    public async Task A_refusal_rolls_back_the_whole_stage_and_ends_the_entry_with_the_refusal()
    {
        var world = new Entries();
        var cause = new IOException("cleanup");
        var refusal = new SessionEntryRefusal(0x02, "Character entry failed. Please log in again.", cause);
        var later = 0;
        var coordinator = world.Coordinator(
            world.Participant(SessionEntrySlots.ExpiredItems, async (context, token) =>
            {
                world.Store.Write("expired");
                await context.Frames.RegisterAsync(new Cmd("expired"), token);
                context.Refuse(refusal);
            }),
            world.Participant(SessionEntrySlots.ContractPuppets, (_, _) =>
            {
                later++;
                return ValueTask.CompletedTask;
            }));

        var error = await Assert.ThrowsAsync<SessionEntryRefusedException>(() => world.RunPrePublicationAsync(coordinator));

        Assert.Same(refusal, error.Refusal);
        Assert.Same(cause, error.InnerException);
        Assert.Equal(0, later);
        Assert.Equal(["expired"], world.Store.RolledBack);
        Assert.Equal(["begin PrepareSelectedCharacterEntry", "rollback PrepareSelectedCharacterEntry"], world.Log);
        Assert.Collection(refusal.Frames,
            frame => Assert.Equal(0x02, Assert.IsType<Dfo.Server.Protocol.Game.StateSynchronization.EntryAdmissionRejectedCommandMessage>(frame).ErrorCode),
            frame => Assert.Equal(refusal.Message, Assert.IsType<Dfo.Server.Protocol.Game.StateSynchronization.EntryAdmissionNoticeMessage>(frame).Message));
    }

    // ---- after publication ----------------------------------------------------------------------------------------

    [Fact]
    public async Task After_publication_each_write_slot_participant_has_a_transaction_of_its_own_and_a_slot_without_one_has_none()
    {
        var world = new Entries();
        var coordinator = world.Coordinator(
            world.Participant(SessionEntrySlots.Ruins, async (context, token) =>
            {
                world.Store.Write("ruins");
                await context.Frames.RegisterAsync(new Noti("ruins"), token);
            }),
            world.Participant(SessionEntrySlots.Hotkeys, (context, token) => context.Frames.RegisterAsync(new Cmd("hotkeys"), token)),
            world.Participant(SessionEntrySlots.Quests, async (context, token) =>
            {
                world.Store.Write("quests");
                await context.Frames.RegisterAsync(new Noti("quests"), token);
            }),
            world.Participant(SessionEntrySlots.GuildVolunteer, (context, _) =>
            {
                context.Then(world.Step("guild-volunteer-projection", async (step, token) =>
                {
                    world.Store.Write("volunteer");
                    await step.Frames.NotifyAsync(new NotificationAudience.TheseSessions([step.Session]), new Notice("volunteer"), token);
                }));
                return ValueTask.CompletedTask;
            }));

        await world.RunPostPublicationAsync(coordinator);

        Assert.Equal(["RecoverDarkElfRuinsRewards", "SynchronizeSelectedCharacterQuests", "guild-volunteer-projection"],
            world.Units.Select(unit => unit.Name));
        // Recipient: the exact session, its current connection and the request's frame metadata; Session: the session alone.
        Assert.Equal(new SelectedSessionRecipient(Entering, world.Connection, GameMessageMetadata.Empty),
            Assert.Single(world.Units[0].Participants));
        Assert.Empty(world.Units[1].Participants);
        Assert.Equal(new SelectedSessionRecipient(Entering, null), Assert.Single(world.Units[2].Participants));
        Assert.Equal(["ruins", "quests", "volunteer"], world.Store.Committed);
        Assert.Equal(
        [
            "begin RecoverDarkElfRuinsRewards", "commit RecoverDarkElfRuinsRewards", "noti ruins",
            "cmd hotkeys",
            "noti body TrailingEquipmentLock",
            "begin SynchronizeSelectedCharacterQuests", "commit SynchronizeSelectedCharacterQuests", "noti quests",
            "noti body PremiumService",
            "begin guild-volunteer-projection", "commit guild-volunteer-projection", "notify volunteer",
        ], world.Log);
    }

    [Fact]
    public async Task Next_steps_each_run_in_a_unit_of_their_own_after_the_step_that_handed_them_over_committed()
    {
        var world = new Entries();
        var coordinator = world.Coordinator(
            world.Participant(SessionEntrySlots.Ruins, async (context, token) =>
            {
                world.Store.Write("ruins");
                await context.Frames.RegisterAsync(new Noti("ruins"), token);
                context.Then(world.Step("AfterRuins", async (step, stepToken) =>
                {
                    world.Store.Write("after");
                    await step.Frames.RegisterAsync(new Noti("after"), stepToken);
                    step.Then(world.Step("AfterAfterRuins", (_, _) =>
                    {
                        world.Store.Write("after after");
                        return ValueTask.CompletedTask;
                    }));
                }));
                context.Then(world.Step("LastAfterRuins", (_, _) =>
                {
                    world.Store.Write("last");
                    return ValueTask.CompletedTask;
                }));
            }),
            world.Participant(SessionEntrySlots.Hotkeys, (context, token) => context.Frames.RegisterAsync(new Cmd("hotkeys"), token)));

        await world.RunPostPublicationAsync(coordinator);

        // Depth first: a step's own next steps run before the next step handed over beside it.
        Assert.Equal(["RecoverDarkElfRuinsRewards", "AfterRuins", "AfterAfterRuins", "LastAfterRuins"], world.Units.Select(unit => unit.Name));
        // Each step declares the slot's protection.
        Assert.All(world.Units, unit => Assert.Equal(Entering, Assert.Single(unit.Participants).Session));
        Assert.Equal(["ruins", "after", "after after", "last"], world.Store.Committed);
        Assert.Equal(
        [
            "begin RecoverDarkElfRuinsRewards", "commit RecoverDarkElfRuinsRewards", "noti ruins",
            "begin AfterRuins", "commit AfterRuins", "noti after",
            "begin AfterAfterRuins", "commit AfterAfterRuins",
            "begin LastAfterRuins", "commit LastAfterRuins",
            "cmd hotkeys",
        ], world.Log.Where(entry => !entry.Contains(" body ", StringComparison.Ordinal)));
    }

    /// <summary>
    /// A steps slot opens no unit for its participant: only the steps it hands over get one each, named by the step
    /// and declaring the slot's protection, and a participant that hands over none opens nothing at all.
    /// </summary>
    [Fact]
    public async Task A_steps_slot_opens_a_unit_per_step_and_none_for_the_participant_itself()
    {
        var world = new Entries();
        var coordinator = world.Coordinator(
            world.Participant(SessionEntrySlots.TicketRefill, (context, _) =>
            {
                world.Log.Add(world.Scope.Current is null ? "refills decide" : "refills decide (in transaction)");
                context.Then(world.Step("RefillOnlineTauTicket", async (step, token) =>
                {
                    world.Store.Write("tau");
                    await step.Frames.RegisterAsync(new Noti("tau"), token);
                }));
                context.Then(world.Step("RefillOnlineSouthernTicket", (_, _) =>
                {
                    world.Store.Write("southern");
                    return ValueTask.CompletedTask;
                }));
                return ValueTask.CompletedTask;
            }),
            // A guild step that does not apply: nothing is handed over, so nothing is opened.
            world.Participant(SessionEntrySlots.GuildAttendance, (_, _) => ValueTask.CompletedTask),
            world.Participant(SessionEntrySlots.GuildVolunteer, (_, _) => ValueTask.CompletedTask),
            world.Participant(SessionEntrySlots.Hotkeys, (context, token) => context.Frames.RegisterAsync(new Cmd("hotkeys"), token)));

        await world.RunPostPublicationAsync(coordinator);

        Assert.Equal(["RefillOnlineTauTicket", "RefillOnlineSouthernTicket"], world.Units.Select(unit => unit.Name));
        Assert.All(world.Units, unit => Assert.Equal(
            new SelectedSessionRecipient(Entering, world.Connection, GameMessageMetadata.Empty), Assert.Single(unit.Participants)));
        Assert.Equal(["tau", "southern"], world.Store.Committed);
        Assert.Equal(
        [
            "refills decide",
            "begin RefillOnlineTauTicket", "commit RefillOnlineTauTicket", "noti tau",
            "begin RefillOnlineSouthernTicket", "commit RefillOnlineSouthernTicket",
            "cmd hotkeys",
        ], world.Log.Where(entry => !entry.Contains(" body ", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task A_failed_step_outside_a_tolerant_slot_ends_the_entry_and_nothing_after_it_runs()
    {
        var world = new Entries();
        var failure = new IOException("tau");
        var coordinator = world.Coordinator(
            world.Participant(SessionEntrySlots.TicketRefill, (context, _) =>
            {
                context.Then(world.Step("RefillOnlineTauTicket", async (step, token) =>
                {
                    world.Store.Write("tau");
                    await step.Frames.RegisterAsync(new Noti("tau"), token);
                    throw failure;
                }));
                context.Then(world.Step("RefillOnlineSouthernTicket", (_, _) =>
                {
                    world.Store.Write("southern");
                    return ValueTask.CompletedTask;
                }));
                return ValueTask.CompletedTask;
            }),
            world.Participant(SessionEntrySlots.Hotkeys, (context, token) => context.Frames.RegisterAsync(new Cmd("hotkeys"), token)));

        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => world.RunPostPublicationAsync(coordinator)));

        Assert.Equal(["RefillOnlineTauTicket"], world.Units.Select(unit => unit.Name));
        Assert.Equal(["tau"], world.Store.RolledBack);
        Assert.Empty(world.Store.Committed);
        Assert.DoesNotContain("noti tau", world.Log);
        Assert.DoesNotContain("cmd hotkeys", world.Log);
    }

    [Fact]
    public async Task A_participant_without_a_transaction_registers_at_once_so_other_people_hear_in_completion_order()
    {
        var world = new Entries();
        var coordinator = world.Coordinator(
            world.Participant(SessionEntrySlots.Town, async (context, token) =>
            {
                world.Log.Add("town starts");
                await context.Frames.NotifyAsync(new NotificationAudience.TheseSessions([context.Session]), new Notice("town"), token);
                await context.Frames.RegisterAsync(new Noti("town newcomer"), token);
                world.Log.Add("town ends");
            }),
            world.Participant(SessionEntrySlots.RelationPresence, async (context, token) =>
            {
                world.Log.Add("relations start");
                await context.Frames.NotifyAsync(new NotificationAudience.TheseSessions([context.Session]), new Notice("friend online"), token);
                world.Log.Add("relations end");
            }));

        await world.RunPostPublicationAsync(coordinator);

        Assert.Empty(world.Units);
        Assert.Equal(
        [
            "town starts", "notify town", "noti town newcomer", "town ends",
            "relations start", "notify friend online", "relations end",
        ], world.Log.Where(entry => !entry.Contains(" body ", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task A_declined_tolerant_participant_rolls_back_alone_is_logged_and_the_entry_continues()
    {
        var world = new Entries();
        var cause = new InvalidDataException("attendance");
        var coordinator = world.Coordinator(
            world.Participant(SessionEntrySlots.GuildAttendance, (context, _) =>
            {
                context.Then(world.Step("RecordGuildAttendance", async (step, token) =>
                {
                    world.Store.Write("attendance");
                    await step.Frames.RegisterAsync(new Noti("attendance"), token);
                    step.Decline(cause);
                }));
                return ValueTask.CompletedTask;
            }),
            world.Participant(SessionEntrySlots.GuildContribution, (context, _) =>
            {
                context.Then(world.Step("GuildDailyContribution", async (step, token) =>
                {
                    world.Store.Write("contribution");
                    await step.Frames.RegisterAsync(new Noti("contribution"), token);
                }));
                return ValueTask.CompletedTask;
            }),
            world.Participant(SessionEntrySlots.GuildDungeon, (context, token) => context.Frames.RegisterAsync(new Noti("dungeon"), token)));

        await world.RunPostPublicationAsync(coordinator);

        Assert.Equal(["attendance"], world.Store.RolledBack);
        Assert.Equal(["contribution"], world.Store.Committed);
        Assert.Equal(
        [
            "begin RecordGuildAttendance", "rollback RecordGuildAttendance",
            "begin GuildDailyContribution", "commit GuildDailyContribution", "noti contribution",
            "noti dungeon",
        ], world.Log.Where(entry => !entry.Contains(" body ", StringComparison.Ordinal)));
        // The participant that declined has logged its own warning; the coordinator only records that the entry went on.
        Assert.Empty(world.Logger.Warnings);
        var continued = Assert.Single(world.Logger.Debugs);
        Assert.Same(cause, continued.Error);
        Assert.Contains(nameof(SessionEntrySlots.GuildAttendance), continued.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("throws")]
    [InlineData("commit rolls back")]
    public async Task A_tolerant_participant_that_throws_or_whose_commit_rolls_back_fails_alone(string failure)
    {
        var world = new Entries();
        if (failure == "commit rolls back") world.CommitFails.Add("RecordGuildAttendance");
        var coordinator = world.Coordinator(
            world.Participant(SessionEntrySlots.GuildAttendance, (context, _) =>
            {
                context.Then(world.Step("RecordGuildAttendance", async (step, token) =>
                {
                    world.Store.Write("attendance");
                    await step.Frames.RegisterAsync(new Noti("attendance"), token);
                    step.Then(world.Step("AttendancePanel", (_, _) => throw new InvalidOperationException("not reached")));
                    if (failure == "throws") throw new InvalidDataException("attendance");
                }));
                context.Then(world.Step("AfterAttendance", (_, _) => throw new InvalidOperationException("not reached")));
                return ValueTask.CompletedTask;
            }),
            world.Participant(SessionEntrySlots.GuildDungeon, (context, token) => context.Frames.RegisterAsync(new Noti("dungeon"), token)));

        await world.RunPostPublicationAsync(coordinator);

        Assert.Equal(["attendance"], world.Store.RolledBack);
        Assert.Equal(["RecordGuildAttendance"], world.Units.Select(unit => unit.Name));
        Assert.DoesNotContain("noti attendance", world.Log);
        Assert.Contains("noti dungeon", world.Log);
        Assert.Single(world.Logger.Warnings);
    }

    [Theory]
    [InlineData("transaction")]
    [InlineData("outbox")]
    [InlineData("wrapped projection")]
    [InlineData("declined violation")]
    public async Task A_boundary_violation_rolls_back_the_tolerant_step_and_ends_the_entry(string violation)
    {
        var world = new Entries();
        var coordinator = world.Coordinator(
            world.Participant(SessionEntrySlots.GuildAttendance, (context, cancellationToken) =>
            {
                context.Then(world.Step("RecordGuildAttendance", async (step, token) =>
                {
                    world.Store.Write("attendance");
                    await step.Frames.RegisterAsync(new Noti("attendance"), token);
                    switch (violation)
                    {
                        case "transaction":
                            await using (world.Scope.Begin()) { }
                            break;
                        case "outbox":
                            _ = step.Outbox;
                            break;
                        case "wrapped projection":
                            try { _ = step.Projections; }
                            catch (InvalidOperationException error) { throw new AggregateException(new IOException("other"), error); }
                            break;
                        case "declined violation":
                            try { _ = step.Outbox; }
                            catch (InvalidOperationException error) { step.Decline(error); }
                            break;
                        default:
                            throw new ArgumentOutOfRangeException(nameof(violation));
                    }
                }));
                return ValueTask.CompletedTask;
            }),
            world.Participant(SessionEntrySlots.GuildDungeon,
                (context, token) => context.Frames.RegisterAsync(new Noti("dungeon"), token)));

        var error = await Record.ExceptionAsync(() => world.RunPostPublicationAsync(coordinator));
        Assert.NotNull(error);
        if (violation == "transaction")
            Assert.IsType<ParticipantTransactionFenceException>(error);
        else if (violation == "wrapped projection")
            Assert.IsType<ParticipantContextException>(Assert.IsType<AggregateException>(error).InnerExceptions[1]);
        else
            Assert.IsType<ParticipantContextException>(error);
        Assert.Equal(["attendance"], world.Store.RolledBack);
        Assert.DoesNotContain("noti attendance", world.Log);
        Assert.DoesNotContain("noti dungeon", world.Log);
        Assert.Empty(world.Logger.Warnings);
    }

    [Fact]
    public async Task A_cancelled_tolerant_participant_still_ends_the_entry()
    {
        var world = new Entries();
        var coordinator = world.Coordinator(
            world.Participant(SessionEntrySlots.GuildAttendance, (context, _) =>
            {
                context.Then(world.Step("RecordGuildAttendance", (_, _) => throw new OperationCanceledException()));
                return ValueTask.CompletedTask;
            }),
            world.Participant(SessionEntrySlots.GuildDungeon, (context, token) => context.Frames.RegisterAsync(new Noti("dungeon"), token)));

        await Assert.ThrowsAsync<OperationCanceledException>(() => world.RunPostPublicationAsync(coordinator));

        Assert.DoesNotContain("noti dungeon", world.Log);
        Assert.Empty(world.Logger.Warnings);
    }

    [Fact]
    public async Task A_failure_outside_a_tolerant_slot_ends_the_entry_where_it_happened()
    {
        var world = new Entries();
        var failure = new IOException("quests");
        var coordinator = world.Coordinator(
            world.Participant(SessionEntrySlots.Ruins, async (context, token) =>
            {
                world.Store.Write("ruins");
                await context.Frames.RegisterAsync(new Noti("ruins"), token);
            }),
            world.Participant(SessionEntrySlots.Quests, async (context, token) =>
            {
                world.Store.Write("quests");
                await context.Frames.RegisterAsync(new Noti("quests"), token);
                throw failure;
            }),
            world.Participant(SessionEntrySlots.Pet, (_, _) =>
            {
                world.Store.Write("pet");
                return ValueTask.CompletedTask;
            }),
            world.Participant(SessionEntrySlots.Weakness, (context, token) => context.Frames.RegisterAsync(new Noti("weakness"), token)));

        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => world.RunPostPublicationAsync(coordinator)));

        Assert.Equal(["ruins"], world.Store.Committed);
        Assert.Equal(["quests"], world.Store.RolledBack);
        Assert.Contains("noti ruins", world.Log);
        Assert.DoesNotContain("noti quests", world.Log);
        Assert.DoesNotContain("noti weakness", world.Log);
        Assert.DoesNotContain("noti body PremiumService", world.Log);
    }

    [Fact]
    public async Task A_session_no_longer_selected_ends_the_entry_before_the_next_slot()
    {
        var world = new Entries();
        var later = 0;
        var coordinator = world.Coordinator(
            world.Participant(SessionEntrySlots.Hotkeys, (_, _) =>
            {
                world.Current = false;
                return ValueTask.CompletedTask;
            }),
            world.Participant(SessionEntrySlots.Town, (_, _) =>
            {
                later++;
                return ValueTask.CompletedTask;
            }));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => world.RunPostPublicationAsync(coordinator));

        Assert.Equal("Selected session is no longer current.", error.Message);
        Assert.Equal(0, later);
    }

    [Fact]
    public async Task A_session_replaced_while_a_write_slot_committed_registers_none_of_its_frames_and_ends_the_entry()
    {
        var world = new Entries();
        var replaced = Opaque<SelectCharacterResult>();
        SessionEntryState? state = null;
        var coordinator = world.Coordinator(
            world.Participant(SessionEntrySlots.Quests, async (context, token) =>
            {
                world.Store.Write("quests");
                await context.Frames.RegisterAsync(new Noti("quests"), token);
                context.Replace(replaced);
                context.Then(world.Step("AfterQuests", (_, _) => throw new InvalidOperationException("not reached")));
                // Another selection takes the session over while this one commits.
                world.Current = false;
            }),
            world.Participant(SessionEntrySlots.Pet, (_, _) => throw new InvalidOperationException("not reached")));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            world.RunPostPublicationAsync(coordinator, entry => state = entry));

        Assert.Equal("Selected session is no longer current.", error.Message);
        Assert.Equal(["quests"], world.Store.Committed);
        Assert.Equal(["SynchronizeSelectedCharacterQuests"], world.Units.Select(unit => unit.Name));
        Assert.DoesNotContain("noti quests", world.Log);
        Assert.NotSame(replaced, state!.Snapshot);
    }

    [Fact]
    public async Task A_snapshot_replaced_in_a_write_slot_counts_only_once_its_transaction_committed()
    {
        var world = new Entries();
        var synchronized = Opaque<SelectCharacterResult>();
        var declined = Opaque<SelectCharacterResult>();
        SelectCharacterResult? seen = null;
        SelectCharacterResult? seenAfterDecline = null;
        var coordinator = world.Coordinator(
            world.Participant(SessionEntrySlots.Quests, (context, _) =>
            {
                context.Replace(synchronized);
                seen = context.Snapshot;
                return ValueTask.CompletedTask;
            }),
            world.Participant(SessionEntrySlots.GuildAttendance, (context, _) =>
            {
                context.Then(world.Step("RecordGuildAttendance", (step, _) =>
                {
                    step.Replace(declined);
                    step.Decline(new InvalidDataException("attendance"));
                    return ValueTask.CompletedTask;
                }));
                return ValueTask.CompletedTask;
            }),
            world.Participant(SessionEntrySlots.GuildDungeon, (context, _) =>
            {
                seenAfterDecline = context.Snapshot;
                return ValueTask.CompletedTask;
            }));

        SessionEntryState? state = null;
        await world.RunPostPublicationAsync(coordinator, entry => state = entry);

        Assert.Same(synchronized, seen);
        Assert.Same(synchronized, seenAfterDecline);
        Assert.Same(synchronized, state!.Snapshot);
    }

    // ---- admission ------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Admission_opens_no_transaction_and_may_leave_the_roster_out()
    {
        var world = new Entries();
        var coordinator = world.Coordinator(world.Participant(SessionEntrySlots.RosterRefreshVeto, (context, _) =>
        {
            Assert.Equal(new AccountId(7), context.Account);
            Assert.Equal((ushort)3, context.RosterIndex);
            Assert.Same(world.Connection, context.Connection);
            context.SkipRosterRefresh();
            return ValueTask.CompletedTask;
        }));

        await world.RunAsync(async (execution, entry) =>
        {
            Assert.True(entry.RefreshesRoster);
            await coordinator.RunAdmissionAsync(execution, entry, CancellationToken.None);
            Assert.False(entry.RefreshesRoster);
        });

        Assert.Empty(world.Units);
        Assert.Empty(world.Log);
    }

    // ---- construction ---------------------------------------------------------------------------------------------

    [Fact]
    public void A_participant_naming_a_slot_outside_the_table_is_refused_when_the_coordinator_is_built()
    {
        var world = new Entries();
        var stray = new SessionEntrySlot("Stray", SessionEntryStage.PostPublication);

        var error = Assert.Throws<InvalidOperationException>(() =>
            world.Coordinator(world.Participant(stray, (_, _) => ValueTask.CompletedTask)));

        Assert.Contains("'Stray'", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_participant_for_an_entry_body_slot_is_refused_when_the_coordinator_is_built()
    {
        var world = new Entries();

        var error = Assert.Throws<InvalidOperationException>(() =>
            world.Coordinator(world.Participant(SessionEntrySlots.BatchBody, (_, _) => ValueTask.CompletedTask)));

        Assert.Contains("entry body", error.Message, StringComparison.Ordinal);
    }

    // ---- the context ----------------------------------------------------------------------------------------------

    /// <summary>
    /// What each kind of slot may use: the character only before the snapshot, the snapshot once read, the
    /// publication only after it, frames from the selection on, shared projection access only as declared by a slot,
    /// a refusal only before publication, a decline only where failures are tolerated, next steps only
    /// with a transaction of its own or where only steps are handed over, which may do nothing else.
    /// </summary>
    [Theory]
    [InlineData("admission",
        "Connection Account RosterIndex Channel SendsTrailingFrames SkipRosterRefresh DemandCurrent")]
    [InlineData("before snapshot",
        "Connection Account RosterIndex Channel SendsTrailingFrames Session Character Frames ReplaceCharacter DemandCurrent Refuse")]
    [InlineData("after snapshot",
        "Connection Account RosterIndex Channel SendsTrailingFrames Session Snapshot Frames Replace DemandCurrent Refuse")]
    [InlineData("write",
        "Connection Account RosterIndex Channel SendsTrailingFrames Session Snapshot Publication Frames Replace DemandCurrent Then")]
    [InlineData("tolerant",
        "Connection Account RosterIndex Channel SendsTrailingFrames Session Snapshot Publication Frames Replace DemandCurrent Decline Then")]
    [InlineData("steps",
        "Connection Account RosterIndex Channel SendsTrailingFrames Session Snapshot Publication DemandCurrent Then")]
    [InlineData("registered",
        "Connection Account RosterIndex Channel SendsTrailingFrames Session Snapshot Publication Frames Replace DemandCurrent")]
    [InlineData("town",
        "Connection Account RosterIndex Channel SendsTrailingFrames Session Snapshot Publication Frames Projections Replace DemandCurrent")]
    [InlineData("lobby",
        "Connection Account RosterIndex Channel SendsTrailingFrames Session Snapshot Publication Frames Outbox Replace DemandCurrent")]
    public async Task Each_member_of_the_context_is_available_only_where_its_stage_and_slot_allow_it(string where, string expected)
    {
        var world = new Entries();
        var slot = where switch
        {
            "admission" => SessionEntrySlots.RosterRefreshVeto,
            "before snapshot" => SessionEntrySlots.ExpiredItems,
            "after snapshot" => SessionEntrySlots.SpawnPlacement,
            "write" => SessionEntrySlots.Quests,
            "tolerant" or "steps" => SessionEntrySlots.GuildAttendance,
            "town" => SessionEntrySlots.Town,
            "lobby" => SessionEntrySlots.PvpLobby,
            _ => SessionEntrySlots.Hotkeys,
        };
        string? seen = null;
        // A tolerant slot's work runs in the steps its participant hands over; the probe is such a step.
        var coordinator = world.Coordinator(world.Participant(slot, (context, _) =>
        {
            if (where == "tolerant")
                context.Then(world.Step("Probe", (step, _) =>
                {
                    seen = Available(step);
                    return ValueTask.CompletedTask;
                }));
            else
                seen = Available(context);
            return ValueTask.CompletedTask;
        }));

        await world.RunAsync(async (execution, entry) =>
        {
            await coordinator.RunAdmissionAsync(execution, entry, CancellationToken.None);
            entry.Select(Entering, Opaque<ActiveCharacterState>());
            try
            {
                await coordinator.RunPrePublicationAsync(execution, entry,
                    (_, _) => ValueTask.FromResult(Opaque<SelectCharacterResult>()), world.Body, CancellationToken.None);
            }
            catch (SessionEntryRefusedException)
            {
                // The probe's own refusal: the stage it probed has ended, and nothing after it is probed.
                return;
            }

            entry.Publish(Opaque<PublishedSelectedCharacterSession>());
            await coordinator.RunPostPublicationAsync(execution, entry, world.Body, CancellationToken.None);
        });

        Assert.Equal(expected, seen);
    }

    /// <summary>Uses every member once and names those that did not refuse; replacements hand back what is there.</summary>
    private static string Available(ISessionEntryContext context)
    {
        var members = new (string Name, Action Use)[]
        {
            (nameof(context.Connection), () => _ = context.Connection),
            (nameof(context.Account), () => _ = context.Account),
            (nameof(context.RosterIndex), () => _ = context.RosterIndex),
            (nameof(context.Channel), () => _ = context.Channel),
            (nameof(context.SendsTrailingFrames), () => _ = context.SendsTrailingFrames),
            (nameof(context.Session), () => _ = context.Session),
            (nameof(context.Character), () => _ = context.Character),
            (nameof(context.Snapshot), () => _ = context.Snapshot),
            (nameof(context.Publication), () => _ = context.Publication),
            (nameof(context.Frames), () => _ = context.Frames),
            (nameof(context.Outbox), () => _ = context.Outbox),
            (nameof(context.Projections), () => _ = context.Projections),
            (nameof(context.ReplaceCharacter), () => context.ReplaceCharacter(Current(() => context.Character))),
            (nameof(context.Replace), () => context.Replace(Current(() => context.Snapshot))),
            (nameof(context.SkipRosterRefresh), () => context.SkipRosterRefresh()),
            (nameof(context.DemandCurrent), () => context.DemandCurrent()),
            (nameof(context.Refuse), () => context.Refuse(new SessionEntryRefusal(0, "probe"))),
            (nameof(context.Decline), () => context.Decline(new InvalidDataException("probe"))),
            (nameof(context.Then), () => context.Then(new NoStep())),
        };
        var available = new List<string>();
        foreach (var (name, use) in members)
        {
            try
            {
                use();
                available.Add(name);
            }
            catch (InvalidOperationException)
            {
            }
        }

        return string.Join(" ", available);
    }

    private static T Current<T>(Func<T> read)
    {
        try { return read(); }
        catch (InvalidOperationException) { return Opaque<T>(); }
    }

    private sealed class NoStep : ISessionEntryStep
    {
        public string UnitName => "NoStep";

        public ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }

    [Fact]
    public async Task A_context_used_after_its_participant_returned_is_refused()
    {
        var world = new Entries();
        ISessionEntryContext? kept = null;
        ISessionEntryFrames? keptFrames = null;
        IGameCommandOutbox? keptOutbox = null;
        var coordinator = world.Coordinator(world.Participant(SessionEntrySlots.PvpLobby, (context, _) =>
        {
            kept = context;
            keptFrames = context.Frames;
            keptOutbox = context.Outbox;
            return ValueTask.CompletedTask;
        }));

        await world.RunPostPublicationAsync(coordinator);

        Assert.Throws<ParticipantContextException>(() => kept!.Session);
        await Assert.ThrowsAsync<ParticipantContextException>(() => keptFrames!.RegisterAsync(new Noti("late"), default).AsTask());
        await Assert.ThrowsAsync<ParticipantContextException>(() =>
            keptOutbox!.RegisterNotiAsync(Entering.ConnectionId, new Noti("late"), default).AsTask());
        Assert.DoesNotContain("noti late", world.Log);
    }

    [Theory]
    [InlineData("before snapshot")]
    [InlineData("write")]
    [InlineData("registered")]
    public async Task A_participant_cannot_open_a_transaction_of_its_own(string where)
    {
        var world = new Entries();
        var slot = where switch
        {
            "before snapshot" => SessionEntrySlots.ExpiredItems,
            "write" => SessionEntrySlots.Quests,
            _ => SessionEntrySlots.Hotkeys,
        };
        var coordinator = world.Coordinator(world.Participant(slot, async (_, _) =>
        {
            await using var own = world.Scope.Begin();
            await own.CommitAsync(default);
        }));

        var run = where == "before snapshot" ? world.RunPrePublicationAsync(coordinator) : world.RunPostPublicationAsync(coordinator);
        await Assert.ThrowsAsync<ParticipantTransactionFenceException>(() => run);
    }

    /// <summary>An instance standing for an entry value the mechanism only carries and never reads.</summary>
    internal static T Opaque<T>() => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

    // ---- the world ------------------------------------------------------------------------------------------------

    internal sealed record Cmd(string Name) : IGameCmdMessage
    {
        public ServerMessageType MessageType => default;
    }

    internal sealed record Noti(string Name) : IGameNotiMessage
    {
        public ServerMessageType MessageType => default;
    }

    internal sealed record Notice(string Name) : INotification<Notice>;

    internal sealed class Participant(SessionEntrySlot slot, Func<ISessionEntryContext, CancellationToken, ValueTask> enter)
        : ISessionEntryParticipant
    {
        public SessionEntrySlot Slot => slot;

        public ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken) => enter(context, cancellationToken);
    }

    internal sealed class Step(string unitName, Func<ISessionEntryContext, CancellationToken, ValueTask> enter) : ISessionEntryStep
    {
        public string UnitName => unitName;

        public ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken) => enter(context, cancellationToken);
    }

    internal sealed class Entries
    {
        public Entries() => Store = new(Scope);

        public DomainTransactionScope Scope { get; } = TestRequired.TransactionScope();

        public SessionDepartureCoordinatorTests.Store Store { get; }

        public List<string> Log { get; } = [];

        public List<CommandWorkUnitDeclaration> Units { get; } = [];

        public HashSet<string> CommitFails { get; } = [];

        public bool Current { get; set; } = true;

        public NetworkConnectionContext Connection { get; } = new(Entering.ConnectionId, NetworkEndpointKind.Game, 10011);

        public RecordingLogger Logger { get; } = new();

        public Dictionary<SessionEntrySlot, SelectCharacterResult> BodySnapshots { get; } = [];

        /// <summary>The entry body stand-in: one NOTI per body slot, named for it.</summary>
        public ISessionEntryBody Body => new BodyStandIn(this);

        public SessionEntryCoordinator Coordinator(params ISessionEntryParticipant[] participants) =>
            new(participants, new CountingUnits(this), Scope, new Users(Connection),
                TestRequired.Absent<ISelectedSessionDomainService>((method, _) =>
                    method.Name == nameof(ISelectedSessionDomainService.IsSelected) ? Current : null),
                new Outbox(this), new Projections(this),
                TestRequired.Absent<Dfo.Server.Abstractions.Channel.IChannelEntryDomainService>(), TestRequired.Absent<Dfo.Server.Application.Commands.ICommandSessionDeparture>(),
                TestRequired.Absent<Dfo.Server.Abstractions.Networking.ICommandConnectionClosures>(), TestRequired.Absent<Dfo.Server.Abstractions.Characters.ISelectCharacterPreparationDomainService>(),
                TestRequired.Absent<Dfo.Server.Abstractions.Sessions.ISelectCharacterSessionEntryDomainService>(), TestRequired.Absent<Dfo.Server.Protocol.Game.SelectCharacter.Entry.ISessionEntryBody>(),
                Dfo.Server.Protocol.Game.SelectCharacter.SelectCharacterDeliveryOptions.Everything, Logger);

        public Participant Participant(SessionEntrySlot slot, Func<ISessionEntryContext, CancellationToken, ValueTask> enter) =>
            new(slot, enter);

        public Step Step(string unitName, Func<ISessionEntryContext, CancellationToken, ValueTask> enter) => new(unitName, enter);

        /// <summary>One selection request on one gameplay job, with the entry state the fixed steps would carry.</summary>
        public Task RunAsync(Func<CommandExecutionContext, SessionEntryState, Task> body) =>
            TestGameplay.RunAsync(async () =>
            {
                var request = new CommandRequestContext.ProtocolNonEffect(new NetworkDispatchContext(Connection),
                    new SelectCharacterRequest(GameMessageMetadata.Empty, 3), new ProtocolFrameMetadata.Game(GameMessageMetadata.Empty),
                    () => true);
                var execution = new CommandExecutionContext(Guid.NewGuid(), typeof(GameSelectCharacterCommand),
                    typeof(SessionEntryCoordinatorTests)) { Request = request };
                await body(execution, new SessionEntryState(Connection, new AccountId(7), 3,
                    new ChannelEntryIdentity(1, 10011, ChannelEntryKind.General), sendsTrailingFrames: true));
            });

        public Task RunPrePublicationAsync(SessionEntryCoordinator coordinator) =>
            RunAsync((execution, entry) =>
            {
                entry.Select(Entering, Opaque<ActiveCharacterState>());
                return coordinator.RunPrePublicationAsync(execution, entry, (_, _) =>
                {
                    Log.Add("read snapshot");
                    return ValueTask.FromResult(Opaque<SelectCharacterResult>());
                }, Body, CancellationToken.None).AsTask();
            });

        /// <summary>The post-publication stage alone, on an entry whose earlier stages are taken as done.</summary>
        public Task RunPostPublicationAsync(SessionEntryCoordinator coordinator, Action<SessionEntryState>? observe = null) =>
            RunAsync(async (execution, entry) =>
            {
                entry.Select(Entering, Opaque<ActiveCharacterState>());
                entry.Prepare(Opaque<SelectCharacterResult>());
                entry.Publish(Opaque<PublishedSelectedCharacterSession>());
                observe?.Invoke(entry);
                await coordinator.RunPostPublicationAsync(execution, entry, Body, CancellationToken.None);
            });

        public void Registered(string entry) =>
            Log.Add(Scope.Current is null ? entry : entry + " (in transaction)");
    }

    private sealed class BodyStandIn(Entries world) : ISessionEntryBody
    {
        public ValueTask WriteAsync(SessionEntrySlot slot, SessionEntryState entry, ISessionEntryFrames frames,
            CancellationToken cancellationToken)
        {
            world.BodySnapshots[slot] = entry.Snapshot;
            return frames.RegisterAsync(new Noti("body " + slot.Name), cancellationToken);
        }
    }

    /// <summary>Opens a real transaction on the scope for every write unit and records what it was declared as.</summary>
    private sealed class CountingUnits(Entries world) : ICommandWorkUnits
    {
        public async ValueTask<T> WriteAsync<T>(CommandExecutionContext context, CommandWorkUnitDeclaration declaration,
            Func<CommandWorkUnit, CancellationToken, ValueTask<T>> action, CancellationToken cancellationToken = default)
            where T : notnull =>
            ((CommandWriteResult<T>.Returned)await RunAsync(context, declaration, action, recover: false, cancellationToken)).Value;

        public ValueTask<CommandWriteResult<T>> WriteResultAsync<T>(CommandExecutionContext context,
            CommandWorkUnitDeclaration declaration, Func<CommandWorkUnit, CancellationToken, ValueTask<T>> action,
            CancellationToken cancellationToken = default) where T : notnull =>
            RunAsync(context, declaration, action, recover: true, cancellationToken);

        public ValueTask<T> ReadOnlyAsync<T>(CommandExecutionContext context, CommandWorkUnitDeclaration declaration,
            Func<CancellationToken, ValueTask<T>> action, CancellationToken cancellationToken = default) where T : notnull =>
            throw new InvalidOperationException("The entry coordinator opens no read-only unit.");

        private async ValueTask<CommandWriteResult<T>> RunAsync<T>(CommandExecutionContext context,
            CommandWorkUnitDeclaration declaration, Func<CommandWorkUnit, CancellationToken, ValueTask<T>> action, bool recover,
            CancellationToken cancellationToken) where T : notnull
        {
            world.Units.Add(declaration);
            world.Log.Add("begin " + declaration.Name);
            var lease = world.Scope.Begin();
            var unit = new CommandWorkUnit(lease.Transaction, context.Request!);
            try
            {
                var result = await action(unit, cancellationToken);
                var rollbackOnly = lease.Transaction.IsRollbackOnly;
                if (rollbackOnly || world.CommitFails.Contains(declaration.Name))
                {
                    await RollBackAsync();
                    if (rollbackOnly) return new CommandWriteResult<T>.Returned(result);
                    var cause = new IOException("commit " + declaration.Name);
                    if (recover) return new CommandWriteResult<T>.CommitRolledBack(cause);
                    throw cause;
                }

                await lease.CommitAsync(cancellationToken);
                world.Log.Add("commit " + declaration.Name);
                return new CommandWriteResult<T>.Returned(result);
            }
            catch when (lease.Completion == DomainTransactionCompletion.Open)
            {
                await RollBackAsync();
                throw;
            }
            finally
            {
                unit.Close();
            }

            async ValueTask RollBackAsync()
            {
                await lease.DisposeAsync();
                world.Log.Add("rollback " + declaration.Name);
            }
        }
    }

    private sealed class Users(NetworkConnectionContext connection) : IOnlineUserQueryDomainService
    {
        public OnlineUserSnapshot GetRequired(OnlineUserId onlineUserId) => throw new NotSupportedException();

        public bool TryGetByConnection(NetworkConnectionId connectionId, out OnlineUserSnapshot? onlineUser)
        {
            onlineUser = connectionId == connection.ConnectionId
                ? new(new OnlineUserId(Guid.Empty), connection, new AccountId(7), null, default, 1)
                : null;
            return onlineUser is not null;
        }
    }

    private sealed class Outbox(Entries world) : IGameCommandOutbox
    {
        public ValueTask RegisterCmdAsync(NetworkConnectionId connectionId, IGameCmdMessage message, CancellationToken cancellationToken) =>
            Record(connectionId, "cmd " + ((Cmd)message).Name);

        public ValueTask RegisterNotiAsync(NetworkConnectionId connectionId, IGameNotiMessage message, CancellationToken cancellationToken) =>
            Record(connectionId, "noti " + ((Noti)message).Name);

        public ValueTask RegisterBatchAsync(NetworkConnectionContext expectedConnection, IReadOnlyList<IGameServerMessage> messages,
            CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask RegisterExplicitAsync(NetworkConnectionId requiredDirectConnectionId, GameExplicitMessageDelivery delivery,
            CancellationToken cancellationToken) =>
            Record(requiredDirectConnectionId, "explicit " + string.Join(",", delivery.RequiredDirectMessages.Select(message => message switch
            {
                Cmd command => command.Name,
                Noti notification => notification.Name,
                _ => message.GetType().Name,
            })));

        private ValueTask Record(NetworkConnectionId connectionId, string entry)
        {
            Assert.Equal(Entering.ConnectionId, connectionId);
            world.Registered(entry);
            return ValueTask.CompletedTask;
        }
    }

    private sealed class Projections(Entries world) : ICommandProjections
    {
        public ValueTask<NotificationDelivery> ProjectAsync<TNotification>(NotificationAudience audience, TNotification notification,
            CancellationToken cancellationToken = default) where TNotification : class, INotification<TNotification>
        {
            world.Registered("notify " + ((Notice)(object)notification).Name);
            return ValueTask.FromResult(new NotificationDelivery([]));
        }
    }

    internal sealed class RecordingLogger : ILogger<SessionEntryCoordinator>
    {
        public List<(Exception? Error, string Message)> Warnings { get; } = [];

        public List<(Exception? Error, string Message)> Debugs { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning) Warnings.Add((exception, formatter(state, exception)));
            if (logLevel == LogLevel.Debug) Debugs.Add((exception, formatter(state, exception)));
        }
    }
}
