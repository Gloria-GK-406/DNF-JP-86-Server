using Dfo.Server.Application.Events;
using Dfo.Server.Abstractions.Transactions;
using System.Collections.Concurrent;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.World;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

[Trait("Category", "Unit")]
public sealed class ManagedEventClientParticipantTests
{
    [Fact]
    public void Duplicate_order_at_the_same_anchor_prevents_production_host_build()
    {
        var error = Assert.Throws<InvalidOperationException>(() => ProductionComposition.Build(services =>
        {
            services.AddManagedEventClientParticipant<MarkerParticipant>(
                new ManagedEventClientPlacement(ManagedEventClientAnchor.RefreshTail, 90));
            services.AddManagedEventClientParticipant<EarlierMarkerParticipant>(
                new ManagedEventClientPlacement(ManagedEventClientAnchor.RefreshTail, 90));
        }));

        Assert.Contains("Duplicate order 90", error.Message);
        Assert.Contains(nameof(ManagedEventClientAnchor.RefreshTail), error.Message);
        Assert.Contains(nameof(MarkerParticipant), error.Message);
        Assert.Contains(nameof(EarlierMarkerParticipant), error.Message);
    }

    [Fact]
    public void A_second_fatigue_override_prevents_production_host_build_even_with_a_distinct_order()
    {
        var error = Assert.Throws<InvalidOperationException>(() => ProductionComposition.Build(services =>
            services.AddManagedEventClientParticipant<MarkerParticipant>(
                new ManagedEventClientPlacement(ManagedEventClientAnchor.EntryFatigueAcceleration, 90))));

        Assert.Contains(nameof(ManagedEventClientAnchor.EntryFatigueAcceleration), error.Message);
        Assert.Contains("allows only one participant", error.Message);
    }

    [Fact]
    public async Task An_entry_participant_cannot_open_its_own_transaction()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync(configureServices: services =>
            services.AddManagedEventClientParticipant<OpensTransactionParticipant>(
                new ManagedEventClientPlacement(ManagedEventClientAnchor.EntryBeforeSkills, 90)));
        await server.SeedPlayerAsync();

        await Assert.ThrowsAsync<ParticipantTransactionFenceException>(() => server.EntryAsync());
    }

    [Fact]
    public async Task Select_character_rejects_an_entry_participant_transaction_before_publication()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync(configureServices: services =>
        {
            ManagedEventBaselineHost.RegisterIsolatedSelection(services);
            services.AddManagedEventClientParticipant<OpensTransactionParticipant>(
                new ManagedEventClientPlacement(ManagedEventClientAnchor.EntryBeforeSkills, 90));
        });
        await server.SeedPlayerAsync();

        var failure = await Assert.ThrowsAsync<TransactionOutcomeUncertainException>(server.SelectCharacterAsync);
        Assert.IsType<ParticipantTransactionFenceException>(failure.InnerException);

        Assert.False(server.PlayerIsInWorld);
        Assert.Equal(server.PlayerConnection, Assert.Single(server.CloseRequests));
        Assert.Empty(server.SelectedFrames);
    }

    [Fact]
    public async Task A_participant_returning_the_same_anchor_twice_is_named_in_the_error()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync(configureServices: services =>
            services.AddManagedEventClientParticipant<DuplicateContributionParticipant>(
                new ManagedEventClientPlacement(ManagedEventClientAnchor.EntryBeforeSkills, 90)));
        await server.SeedPlayerAsync();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => server.EntryAsync());

        Assert.Contains(nameof(DuplicateContributionParticipant), error.Message);
        Assert.Contains(nameof(ManagedEventClientAnchor.EntryBeforeSkills), error.Message);
        Assert.Contains("more than once", error.Message);
    }

    [Fact]
    public async Task An_unnamed_anchor_is_refused_when_the_moment_has_several()
    {
        await using var server = await ManagedEventBaselineHost.StartAsync(configureServices: services =>
            services.AddManagedEventClientParticipant<UnnamedAnchorParticipant>(
                new ManagedEventClientPlacement(ManagedEventClientAnchor.EntryBeforeSkills, 90),
                new ManagedEventClientPlacement(ManagedEventClientAnchor.EntryAfterInformation, 90)));
        await server.SeedPlayerAsync();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => server.EntryAsync());

        Assert.Contains(nameof(UnnamedAnchorParticipant), error.Message);
        Assert.Contains("must name one", error.Message);
    }

    [Fact]
    public async Task Town_return_without_a_snapshot_skips_activity_participants()
    {
        var trace = new ConcurrentQueue<ManagedEventClientContext>();
        await using var server = await ManagedEventBaselineHost.StartAsync(configureServices: services =>
        {
            services.AddSingleton(trace);
            services.AddManagedEventClientParticipant<MarkerParticipant>(
                new ManagedEventClientPlacement(ManagedEventClientAnchor.AfterTownReturn, 90));
        });
        await server.SeedPlayerAsync();
        await server.ConnectPlayerAsync();

        var returned = await server.TownReturnAsync(withoutSnapshot: true);

        Assert.Equal("batch-frames=3", returned[0]);
        Assert.Empty(trace);
    }

    [Fact]
    public async Task A_registered_participant_emits_at_each_moment_and_order_is_independent_of_registration()
    {
        var trace = new ConcurrentQueue<ManagedEventClientContext>();
        await using var server = await ManagedEventBaselineHost.StartAsync(configureServices: services =>
        {
            services.AddSingleton(trace);
            services.AddManagedEventClientParticipant<MarkerParticipant>(
                new(ManagedEventClientAnchor.EntryBeforeSkills, 90),
                new(ManagedEventClientAnchor.RefreshAfterInformation, 90),
                new(ManagedEventClientAnchor.AfterTownReturn, 90));
            services.AddManagedEventClientParticipant<EarlierMarkerParticipant>(
                new ManagedEventClientPlacement(ManagedEventClientAnchor.RefreshAfterInformation, 5));
        });
        await server.SeedPlayerAsync();
        await server.ConnectPlayerAsync();

        var entry = (await server.EntryAsync()).ToList();
        var entryMarker = entry.FindIndex(line => HasMarker(line, "A1"));
        Assert.True(entryMarker > 0);
        Assert.Contains(" 0:0013 ", entry[entryMarker + 1]);

        var refresh = await server.ConfigureAsGmAsync(ManagedEvents.Southern, ManagedEventBaselineHost.Edit(ManagedEvents.Southern));
        Assert.Contains(" 0:006C ", refresh[0]);
        Assert.True(HasMarker(refresh[1], "A4"));
        Assert.Contains(" 0:042D ", refresh[2]);
        Assert.True(HasMarker(refresh[3], "A2"));
        Assert.Contains(" 0:033F ", refresh[4]);

        var returned = await server.TownReturnAsync();
        Assert.Equal("batch-frames=4", returned[0]);
        Assert.Contains(" 0:0018 ", returned[^2]);
        Assert.True(HasMarker(returned[^1], "A3"));

        Assert.Collection(trace,
            context =>
            {
                var entry = Assert.IsType<ManagedEventClientContext.Entry>(context);
                Assert.Equal(entry.Snapshot.World.PreparedAt, entry.At);
            },
            context =>
            {
                var refresh = Assert.IsType<ManagedEventClientContext.Refresh>(context);
                Assert.Equal(SouthernDaleEntranceEvent.Definition.EventId,
                    Assert.IsType<EventRefreshReason.ConfigurationChanged>(refresh.Reason).EventId);
            },
            context => Assert.IsType<ManagedEventClientContext.TownReturn>(context));
        Assert.All(trace, context => Assert.Equal(server.Now, context.At));
    }

    private static bool HasMarker(string line, string state) =>
        line.Contains(" 0:01EB ", StringComparison.Ordinal) && line.EndsWith("00F0" + state, StringComparison.Ordinal);

    private sealed class MarkerParticipant(ConcurrentQueue<ManagedEventClientContext> trace) : IManagedEventClientParticipant
    {
        public ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context, CancellationToken ct)
        {
            trace.Enqueue(context);
            var anchor = context.Moment switch
            {
                ManagedEventClientMoment.Entry => ManagedEventClientAnchor.EntryBeforeSkills,
                ManagedEventClientMoment.Refresh => ManagedEventClientAnchor.RefreshAfterInformation,
                ManagedEventClientMoment.TownReturn => ManagedEventClientAnchor.AfterTownReturn,
                _ => throw new ArgumentOutOfRangeException(nameof(context)),
            };
            return ValueTask.FromResult<IReadOnlyList<ManagedEventClientContribution>>(
                [new(anchor, [new FatigueAccelerationStateMessage(0xF000, (byte)(0xA1 + (int)context.Moment))])]);
        }
    }

    private sealed class OpensTransactionParticipant(DomainTransactionScope transactions) : IManagedEventClientParticipant
    {
        public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(
            ManagedEventClientContext context, CancellationToken ct)
        {
            Assert.IsType<ManagedEventClientContext.Entry>(context);
            await Task.Yield();
            await using var transaction = transactions.Begin(readOnly: true);
            return [];
        }
    }

    private sealed class DuplicateContributionParticipant : IManagedEventClientParticipant
    {
        public ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context, CancellationToken ct)
        {
            var contribution = new ManagedEventClientContribution(ManagedEventClientAnchor.EntryBeforeSkills,
                [new FatigueAccelerationStateMessage(0xF000, 0xA1)]);
            return ValueTask.FromResult<IReadOnlyList<ManagedEventClientContribution>>([contribution, contribution]);
        }
    }

    private sealed class UnnamedAnchorParticipant : IManagedEventClientParticipant
    {
        public ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context, CancellationToken ct) =>
            ValueTask.FromResult<IReadOnlyList<ManagedEventClientContribution>>(
                [new([new FatigueAccelerationStateMessage(0xF000, 0xA5)])]);
    }

    private sealed class EarlierMarkerParticipant : IManagedEventClientParticipant
    {
        public ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context, CancellationToken ct) =>
            ValueTask.FromResult<IReadOnlyList<ManagedEventClientContribution>>(
                [new(ManagedEventClientAnchor.RefreshAfterInformation, [new FatigueAccelerationStateMessage(0xF000, 0xA4)])]);
    }
}
