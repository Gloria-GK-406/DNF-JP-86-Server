using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;
using Microsoft.Extensions.Configuration;

namespace Dfo.Server.Application.Events;

internal static class ManagedEventCalendarProjection
{
    /// <summary>Rows for an open event whose configuration has a complete period.</summary>
    public static EventInfo[] Project(RegisteredManagedEvent managedEvent, EventConfiguration configuration)
    {
        if (managedEvent.Definition.Calendar.IsEmpty) return [];
        var declared = managedEvent.Definition.Calendar
            .Select(row => Project(managedEvent.Definition, row, configuration)).ToArray();
        return managedEvent.DynamicSurface?.ProjectCalendar(configuration, declared) ?? declared;
    }

    // A detail-less row never transmits its text, so owners sharing a marker project the same row.
    private static EventInfo Project(ManagedEventDefinition definition, ManagedEventCalendarRow row, EventConfiguration c) =>
        new(row.ClientEventId ?? definition.EventId, row.HasDetail ? c.Title : "", row.HasDetail ? c.ShortName : "",
            row.HasDetail ? c.Description : "",
            row.CarriesNotices ? c.StartNotice : "", row.CarriesNotices ? c.EndNotice : "",
            c.StartsAt!.Value, c.EndsAt!.Value, row.LinkKey)
        {
            HasDetail = row.HasDetail,
            ClientSettings = row.ClientSettings,
        };
}

internal sealed class ManagedEventDeploymentSwitches(IConfiguration configuration)
{
    public bool IsEnabled(ManagedEventDefinition definition, ManagedEventSurface surface) =>
        definition.Deployment is not { } deployment || !deployment.SwitchedSurfaces.Contains(surface)
        || configuration.GetValue(deployment.SwitchKey(surface),
            deployment.FallbackKey(surface) is { } fallback && configuration.GetValue(fallback, false));
}

/// <summary>Dynamic <c>0x027F</c> placements declared by managed events (Document/TownEventNpcVisibility.md).</summary>
internal sealed class ManagedEventTownNpcDomainService : IActivityTownNpcDomainService
{
    private readonly ManagedEventConfigurationDomainService configurations;
    private readonly ManagedEventDeploymentSwitches switches;
    private readonly ManagedEventTownNpcRuleService rules;
    private readonly TimeProvider clock;

    public ManagedEventTownNpcDomainService(ManagedEventConfigurationDomainService configurations,
        ManagedEventDeploymentSwitches switches, ManagedEventTownNpcRuleService rules, TimeProvider clock)
    {
        (this.configurations, this.switches, this.rules, this.clock) = (configurations, switches, rules, clock);
        foreach (var managedEvent in configurations.All)
            if (managedEvent.Definition.TownNpcsOpenWith.FirstOrDefault(id => configurations.Find(id) is null) is > 0 and var missing)
                throw new InvalidOperationException(
                    $"Town NPCs of '{managedEvent.Definition.TypeKey}' open with unregistered managed event {missing}.");
    }

    public async ValueTask<IReadOnlyList<TownNpcDisplay>> ReadDisplaysAsync(byte townId, byte areaId,
        int? changedEventId, DateTimeOffset? at, CancellationToken ct)
    {
        var now = at ?? clock.GetUtcNow();
        List<TownNpcDisplay> displays = [];
        foreach (var managedEvent in configurations.All.OrderBy(e => e.Definition.EventId))
        {
            var definition = managedEvent.Definition;
            if (changedEventId is { } changed && changed != definition.EventId
                && !definition.TownNpcsOpenWith.Contains(changed)) continue;
            if (definition.TownNpcs.IsEmpty && managedEvent.DynamicSurface is null) continue;
            if (!switches.IsEnabled(definition, ManagedEventSurface.TownNpc)) continue;
            if (definition.TownNpcsAwaitConfiguration && !await AnySavedAsync(definition, ct).ConfigureAwait(false)) continue;

            List<TownNpcPlacement> candidates = [..definition.TownNpcs
                .Select(npc => npc.Placement).Where(npc => npc.TownId == townId && npc.AreaId == areaId)];
            if (managedEvent.DynamicSurface is { } dynamic)
                candidates.AddRange(await dynamic.ReadTownNpcsAsync(townId, areaId, ct).ConfigureAwait(false));
            if (candidates.Count == 0
                || managedEvent.DynamicSurface is { } prerequisite && !await prerequisite.CanPlaceTownNpcsAsync(ct).ConfigureAwait(false))
                continue;

            List<TownNpcPlacement> placeable = [];
            foreach (var npc in candidates)
                if (!await rules.IsPlacedByContentAsync(npc, ct).ConfigureAwait(false)) placeable.Add(npc);
            if (placeable.Count == 0) continue;

            var open = await OpensAtAsync(managedEvent, now, ct).ConfigureAwait(false);
            foreach (var linked in definition.TownNpcsOpenWith)
                open = open || await OpensAtAsync(configurations.Find(linked)!, now, ct).ConfigureAwait(false);
            displays.AddRange(placeable.Select(npc => new TownNpcDisplay(npc, open)));
        }
        return displays;
    }

    private async ValueTask<bool> OpensAtAsync(RegisteredManagedEvent managedEvent, DateTimeOffset now, CancellationToken ct) =>
        await configurations.IsOpenAsync(managedEvent,
            await configurations.ReadAsync(managedEvent.Definition, ct).ConfigureAwait(false), now, ct).ConfigureAwait(false);

    private async ValueTask<bool> AnySavedAsync(ManagedEventDefinition definition, CancellationToken ct)
    {
        foreach (var id in definition.TownNpcsOpenWith.Prepend(definition.EventId))
            if (await configurations.HasSavedAsync(id, ct).ConfigureAwait(false)) return true;
        return false;
    }
}

internal sealed class ManagedEventTownNpcRuleService(ITownDefinitionSource towns)
{
    // One placement source per spot: a static placement in the area map or either regional variant wins.
    public async ValueTask<bool> IsPlacedByContentAsync(TownNpcPlacement npc, CancellationToken ct)
    {
        if ((await towns.GetAsync(npc.TownId, ct).ConfigureAwait(false))?.AreaAt(npc.AreaId) is not { } area) return true;
        var map = area.MapPath.Replace('\\', '/');
        var nameStart = map.LastIndexOf('/') + 1;
        foreach (var path in new[] { map, map.Insert(nameStart, "(r)"), map.Insert(nameStart, "(f)") })
            if ((await towns.GetNpcIdsAsync(path, ct).ConfigureAwait(false)).Contains(npc.Position.NpcId))
                return true;
        return false;
    }
}
