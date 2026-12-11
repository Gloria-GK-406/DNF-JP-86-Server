using System.Collections.Immutable;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class EventManagementDomainService(ManagedEventConfigurationDomainService configurations,
    IManagedEventLifecycleDomainService lifecycle, IEnumerable<ITrunkEventInfoDomainService> infoEntries) : IEventManagementDomainService
{
    private readonly ImmutableArray<RegisteredManagedEvent> events =
        configurations.All.OrderBy(e => e.Definition.EventId).ToImmutableArray();

    public async ValueTask<ManagedEventList> ListAsync(DateTimeOffset now, CancellationToken ct)
    {
        var entries = new List<ManagedEventEntry>();
        foreach (var managedEvent in events)
        {
            var description = await configurations.DescribeAsync(managedEvent, now, ct);
            var applied = await lifecycle.AppliedAsync(managedEvent.Definition.EventId, ct);
            entries.Add(description with
            {
                AppliedActive = applied?.Active,
                AppliedRevision = applied?.ConfigurationRevision,
                AppliedAt = applied?.AppliedAt,
            });
        }
        return new([..entries]);
    }

    public async ValueTask<bool> IsOpenAsync<TDeclaration>(DateTimeOffset now, CancellationToken ct)
        where TDeclaration : class, IManagedEventDeclaration
    {
        var managedEvent = configurations.Find(TDeclaration.Definition.EventId);
        if (managedEvent?.DeclarationType != typeof(TDeclaration))
            throw new InvalidOperationException($"Managed event declaration {typeof(TDeclaration).FullName} is not registered.");

        return await configurations.IsOpenAsync(managedEvent, await configurations.ReadAsync(managedEvent.Definition, ct), now, ct);
    }

    public async ValueTask<EventInfo[]> GetEventInfoListAsync(AccountId account, DateTimeOffset now, CancellationToken ct) =>
        (await ReadContributionsAsync(account, now, ct)).Information;

    internal async ValueTask<PlayerEventContributions> ReadPlayerContributionsAsync(AccountId account, DateTimeOffset now, CancellationToken ct)
    {
        var (information, open) = await ReadContributionsAsync(account, now, ct);
        return new(information,
            ProjectScheduledRows(open, definition => Controlled(definition.ScheduledTargets?.DungeonOrder,
                definition.ControlledContent?.Dungeons), (id, isOpen) => new ScheduledDungeonState(id, isOpen)),
            ProjectScheduledRows(open, definition => definition.ScheduledTargets?.Activities,
                (target, isOpen) => new ScheduledActivityState(target.Category, target.ContentId, isOpen)),
            ProjectScheduledRows(open, definition => Controlled(definition.ScheduledTargets?.QuestOrder,
                definition.ControlledContent?.Quests), (id, isOpen) => new ScheduledQuestState(id, isOpen)));

        static ManagedEventScheduledRows<int>? Controlled(int? order, ImmutableArray<int>? content) =>
            order is { } position ? new(position, content ?? []) : null;
    }

    private TState[] ProjectScheduledRows<TTarget, TState>(HashSet<int> open,
        Func<ManagedEventDefinition, ManagedEventScheduledRows<TTarget>?> selectRows,
        Func<TTarget, bool, TState> project)
    {
        var contributions = events
            .Select(managedEvent => (managedEvent.Definition.EventId, Rows: selectRows(managedEvent.Definition)))
            .OrderBy(contribution => contribution.Rows?.Order);
        var states = new List<TState>();
        foreach (var (eventId, rows) in contributions)
        {
            if (rows is null) continue;
            var isOpen = open.Contains(eventId);
            foreach (var target in rows.Targets)
                states.Add(project(target, isOpen));
        }
        return [..states];
    }

    private async ValueTask<(EventInfo[] Information, HashSet<int> Open)> ReadContributionsAsync(
        AccountId account, DateTimeOffset now, CancellationToken ct)
    {
        var open = new HashSet<int>();
        var entries = new List<EventInfo>();
        if (account.Value > 0)
            foreach (var managedEvent in events)
            {
                if (managedEvent.Definition.ScheduledTargets is null && managedEvent.Definition.Calendar.IsEmpty) continue;
                var configuration = await configurations.ReadAsync(managedEvent.Definition, ct);
                if (!await configurations.IsOpenAsync(managedEvent, configuration, now, ct)) continue;
                open.Add(managedEvent.Definition.EventId);
                if (managedEvent.DynamicSurface?.ShowsCalendarTo(account) != false)
                    entries.AddRange(ManagedEventCalendarProjection.Project(managedEvent, configuration));
            }
        foreach (var provider in infoEntries)
            entries.AddRange(await provider.GetEventInfoEntriesAsync(account, now, ct));

        var unique = new Dictionary<int, EventInfo>();
        foreach (var entry in entries)
        {
            if (unique.TryAdd(entry.EventId, entry)) continue;
            var previous = unique[entry.EventId];
            // Detail-less dependencies do not transmit their owners' date ranges.
            if (previous == entry || !previous.HasDetail && !entry.HasDetail
                && previous.StartNotice == entry.StartNotice && previous.EndNotice == entry.EndNotice) continue;
            throw new InvalidDataException($"Conflicting event information for identity {entry.EventId}.");
        }
        return ([..unique.Values], open);
    }

    public async ValueTask<ManagedEventList> ChangeAsync(EventChange change, string actor, DateTimeOffset now, CancellationToken ct)
    {
        var managedEvent = configurations.Find(change.EventId) ?? throw new ArgumentException("活动未注册。");
        await configurations.ChangeAsync(managedEvent, change, actor, now, ct);
        // GM already records ManagedEventConfigurationChanged in this transaction.
        await lifecycle.ReconcileAsync(change.EventId, now, ct, notifyClients: false);
        return await ListAsync(now, ct);
    }
}

internal sealed record PlayerEventContributions(EventInfo[] Information, ScheduledDungeonState[] Dungeons,
    ScheduledActivityState[] Activities, ScheduledQuestState[] Quests);
