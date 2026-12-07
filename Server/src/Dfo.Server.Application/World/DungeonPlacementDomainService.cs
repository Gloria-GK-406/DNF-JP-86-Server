using System.Collections.Immutable;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.World;

internal sealed class DungeonPlacementDomainService : IDungeonPlacementRegistry
{
    private sealed record Registration(long Generation, IDungeonPlacementRule Rule);

    private readonly object gate = new();
    private readonly TimeProvider clock;
    private ImmutableSortedDictionary<string, Registration> registrations =
        ImmutableSortedDictionary.Create<string, Registration>(StringComparer.Ordinal);
    private long generation;

    public DungeonPlacementDomainService(IEnumerable<IDungeonPlacementRule> rules, TimeProvider clock)
    {
        this.clock = clock;
        foreach (var rule in rules)
            Register(rule);
    }

    public void Register(IDungeonPlacementRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentException.ThrowIfNullOrWhiteSpace(rule.Owner);
        lock (gate)
            registrations = registrations.SetItem(rule.Owner, new(++generation, rule));
    }

    public bool Unregister(string owner)
    {
        lock (gate)
        {
            if (!registrations.ContainsKey(owner)) return false;
            registrations = registrations.Remove(owner);
            return true;
        }
    }

    public async ValueTask<ImmutableArray<PlannedDungeonPlacement>> PlanAsync(
        DungeonPlacementContext context, CancellationToken cancellationToken)
    {
        var snapshot = Snapshot();
        if (snapshot.IsEmpty) return [];

        var planned = ImmutableArray.CreateBuilder<PlannedDungeonPlacement>();
        foreach (var (owner, registration) in snapshot)
        {
            if (await registration.Rule.ActiveRevisionAsync(context.StartedAt, cancellationToken).ConfigureAwait(false) is not { } revision)
                continue;
            var placements = await registration.Rule.PlanAsync(context, cancellationToken).ConfigureAwait(false);
            foreach (var placement in placements)
                if (context.Layout.Cells.ContainsKey(placement.Cell))
                    planned.Add(new(owner, registration.Generation, revision, placement));
        }
        return planned.ToImmutable();
    }

    public async ValueTask<IReadOnlyList<DungeonPlacement>> ForCellAsync(
        DungeonCellCreationContext context, CancellationToken cancellationToken)
    {
        if (context.Layout.Placements.IsDefaultOrEmpty) return [];

        var snapshot = Snapshot();
        var selected = new List<PlannedDungeonPlacement>();
        var candidates = context.Layout.Placements.Where(plan => plan.Placement.Cell == context.Cell
            && (plan.Placement.MapId is null || plan.Placement.MapId == context.MapId));
        foreach (var group in candidates.GroupBy(plan => plan.Owner))
        {
            if (!snapshot.TryGetValue(group.Key, out var registration)) continue;
            var currentPlans = group.Where(plan => plan.Registration == registration.Generation).ToArray();
            if (currentPlans.Length == 0) continue;
            var revision = await registration.Rule.ActiveRevisionAsync(clock.GetUtcNow(), cancellationToken).ConfigureAwait(false);
            selected.AddRange(currentPlans.Where(plan => plan.ActiveRevision == revision));
        }

        // A registration may have been replaced while an activity's availability was read.
        snapshot = Snapshot();
        return selected.Where(plan => snapshot.TryGetValue(plan.Owner, out var current)
                && current.Generation == plan.Registration)
            .Select(plan => plan.Placement).ToArray();
    }

    private ImmutableSortedDictionary<string, Registration> Snapshot()
    {
        lock (gate) return registrations;
    }
}
