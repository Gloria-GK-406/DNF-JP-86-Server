using System.Collections.Immutable;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Scheduling;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Dfo.Server.Application.Events;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.Scheduling;

namespace Dfo.Server.Application.World;

internal sealed class TerraRaceEvent : IManagedEventDeclaration, IManagedEventInfoContribution
{
    public static ManagedEventDefinition Definition { get; } = new(ITerraRaceDomainService.EventId, "terra-race",
        new(0, "initial", false, "泰拉遗迹竞速", "泰拉遗迹竞速",
            "单人限时击破遗迹目标，个人最佳成绩进入本期排行榜。", "", "", null, null), SupportsNewSeason: true);

    public EventInfo[] ProjectInfo(EventConfiguration configuration) => [Definition.DetailedInfo(configuration, "")];
}

internal sealed class TerraRaceTownRuleService(ITownDefinitionSource towns)
{
    private const int EntranceNpcId = 207;

    internal async ValueTask<TownNpcPlacement?> ReadPlacementAsync(byte townId, byte areaId, CancellationToken ct)
    {
        if ((await towns.GetAsync(townId, ct).ConfigureAwait(false))?.AreaAt(areaId) is not { Kind: TownAreaKind.Gate } room)
            return null;

        var map = room.MapPath.Replace('\\', '/');
        var nameStart = map.LastIndexOf('/') + 1;
        foreach (var variant in new[] { map, map.Insert(nameStart, "(r)"), map.Insert(nameStart, "(f)") })
            if ((await towns.GetNpcIdsAsync(variant, ct).ConfigureAwait(false)).Contains(EntranceNpcId))
                return null;

        return new(townId, areaId, new(544, 200) { NpcId = EntranceNpcId }, FacesLeft: true);
    }
}

internal sealed record TerraRaceOptions(TimeSpan Limit, int EntryItem, int RewardItem, int RewardCount)
{
    public static TerraRaceOptions From(IConfiguration configuration)
    {
        var section = configuration.GetSection("TerraRace");
        var seconds = section.GetValue("LimitSeconds", 180);
        var entryItem = section.GetValue("EntryItem", 0);
        var rewardItem = section.GetValue("RewardItem", 0);
        var rewardCount = section.GetValue("RewardCount", 1);
        if (seconds is < 1 or > 3600 || entryItem < 0 || rewardItem < 0 || rewardCount is < 1 or > 100)
            throw new InvalidDataException("Invalid TerraRace limit, ticket or reward configuration.");
        return new(TimeSpan.FromSeconds(seconds), entryItem, rewardItem, rewardCount);
    }
}

internal sealed class TerraRaceDomainService(TerraRaceOptions options, IEventManagementDomainService activities,
    IEventPersistence configurations, ITerraRaceDomainStore standings, IDungeonStructureRuleService layouts,
    IDungeonRoomActorSource actors, IDungeonAdmissionDomainService admission, IDungeonVisitDomainService visits,
    IItemDeliveryDomainService delivery, IDailyDungeonEntryLedger entries, IDailyResetRuleService days, TimeProvider clock) : ITerraRaceDomainService
{
    private const int DailyEntries = 1;
    internal const int DungeonId = ITerraRaceDomainService.DungeonId;
    private const int MapId = 11016;
    // One arena and the same nine destruction stages for every competitor in the first season.
    private static readonly ImmutableHashSet<int> Targets = Enumerable.Range(64707, 9).ToImmutableHashSet();
    private static readonly ImmutableArray<DungeonClearCondition> ClearConditions = [..
        Targets.Order().Select(code => new DungeonClearCondition(DungeonClearConditionKind.HuntMonster, [code], 1))];

    internal static bool AcceptsActor(DungeonRunState run, int code)
    {
        if (!Targets.Contains(code)) return true;
        var completed = run.KillSummary.ByMonsterCode;
        return ClearConditions.Select(condition => condition.Targets[0])
            .FirstOrDefault(target => !completed.ContainsKey(target)) == code;
    }

    public ValueTask<bool> IsOpenAsync(DateTimeOffset at, CancellationToken ct) =>
        activities.IsOpenAsync<TerraRaceEvent>(at, ct);

    public async ValueTask<byte> ReadRemainingEntriesAsync(AccountId account, DateTimeOffset at, CancellationToken ct) =>
        await IsOpenAsync(at, ct).ConfigureAwait(false)
            ? (byte)Math.Max(0, DailyEntries - await entries.ReadConsumedAsync(DungeonId, account, days.PeriodDay(at), ct).ConfigureAwait(false))
            : (byte)0;

    private async ValueTask<EventConfiguration?> OpenConfigurationAsync(DateTimeOffset at, CancellationToken ct) =>
        await IsOpenAsync(at, ct).ConfigureAwait(false)
            ? await configurations.ConfigurationAsync(TerraRaceEvent.Definition.EventId, ct).ConfigureAwait(false)
            : null;

    public async ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct)
    {
        if (context.DungeonId != DungeonId || context.Participants.Count != 1 || context.PracticeMode != 0
            || context.RequestMode != 0 || context.MirrorQuestId is not null
            || context.Facts.Intent.Kind is not (DungeonEntryIntentKind.Directed or DungeonEntryIntentKind.Interactive))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);
        var now = clock.GetUtcNow();
        if (await OpenConfigurationAsync(now, ct).ConfigureAwait(false) is not { } period)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.OutsideOpeningHours);

        var account = context.Participants[0].AccountId;
        var day = days.PeriodDay(now);
        if (await entries.ReadConsumedAsync(DungeonId, account, day, ct).ConfigureAwait(false) >= DailyEntries)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.DailyEntryLimitReached);

        var facts = context.Facts with { Difficulty = DungeonDifficulty.Normal };
        DungeonLayout? layout;
        try
        {
            layout = await layouts.ResolveTopologyAsync(DungeonId, facts, Random.Shared.Next(), ct).ConfigureAwait(false);
            if (layout is null || layout.Cells.Count != 1 || layout.StartCell != layout.BossCell)
                return DungeonEntryAttempt.Refused(DungeonEntryFailure.ConfigurationInvalid, "Missing Terra race arena layout.");
            var declared = await actors.GetAsync(MapId, ct).ConfigureAwait(false);
            if (!Targets.IsSubsetOf(declared.Select(actor => actor.Code)))
                return DungeonEntryAttempt.Refused(DungeonEntryFailure.ConfigurationInvalid, "Missing Terra race targets.");
            var cell = layout.Cells[layout.StartCell];
            layout = await layouts.PrepareLayoutAsync(layout with
            {
                Mode = new DungeonRunMode.TerraRace(new(period.SeasonId, options.Limit, options.RewardItem, options.RewardCount)),
                Cells = new Dictionary<MazeCell, DungeonCellDefinition> { [layout.StartCell] = cell with { MapCandidates = [MapId] } },
                ConsumesFatigue = false,
                NoGiveupPenalty = true,
                RequiredCombatantCodes = Targets,
                ClearConditions = ClearConditions,
            }, ct).ConfigureAwait(false);
        }
        catch (InvalidDataException error)
        {
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.ConfigurationInvalid, error.Message);
        }

        return await admission.ExecuteAsync(context with { Facts = facts }, new()
        {
            RequireMinimumLevel = true,
            EnforceOrdinaryDifficulty = false,
            ConsumesFatigue = false,
            RequiredItemsOverride = options.EntryItem == 0
                ? [] : [new(options.EntryItem, 1, Consume: true) { AllowSharedMaterial = false }],
        }, async (receipt, token) =>
        {
            var attempt = await visits.EnterGrantedPartyAsync(context.Participants, layout, facts, receipt, token)
                .ConfigureAwait(false);
            if (attempt.Entry?.Change is not { } change)
                return attempt;
            return await entries.TryConsumeAsync(DungeonId, account, day, change.Run.RunId, DailyEntries, token)
                .ConfigureAwait(false) ? attempt : DungeonEntryAttempt.Refused(DungeonEntryFailure.DailyEntryLimitReached);
        }, ct).ConfigureAwait(false);
    }

    public async ValueTask<TerraRaceBoard?> QueryAsync(CharacterId character, CancellationToken ct) =>
        await OpenConfigurationAsync(clock.GetUtcNow(), ct).ConfigureAwait(false) is { } period
            ? await standings.ReadAsync(period.SeasonId, character, ct).ConfigureAwait(false)
            : null;

    public async ValueTask<TerraRaceResult?> SettleAsync(CharacterId character, DungeonRunState run, CancellationToken ct)
    {
        if (run is not { Layout.Mode: DungeonRunMode.TerraRace { Plan: var plan }, ClearOpen: true,
                ClearedAt: { } clearedAt, Participant: { } participant }
            || participant.CharacterId != character || run.Participants.Count != 1)
            return null;

        var elapsed = clearedAt - run.StartedAt;
        var millis = (int)Math.Clamp(Math.Ceiling(elapsed.TotalMilliseconds), 1, int.MaxValue);
        if (elapsed < TimeSpan.Zero || elapsed > plan.Limit)
            return new(millis, null, false);

        var first = await standings.RecordAsync(plan.Season, character, millis, clearedAt, ct).ConfigureAwait(false);
        var rewarded = false;
        if (first && plan.RewardItem > 0)
        {
            var receipt = await delivery.GrantByMailAsync(participant.AccountId, character,
                [new(plan.RewardItem, plan.RewardCount)], "泰拉遗迹竞速", ct,
                new(MailDeliveryKey: $"terra-race:{plan.Season}:{character.Value}")).ConfigureAwait(false);
            if (receipt.MailedCount != plan.RewardCount || receipt.MailIds.Count == 0)
                throw new InvalidDataException("Terra race reward delivery did not complete.");
            rewarded = true;
        }

        return new(millis, await standings.ReadAsync(plan.Season, character, ct).ConfigureAwait(false), rewarded);
    }
}

internal static class TerraRaceRegistration
{
    internal static void AddTerraRace(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddManagedEvent<TerraRaceEvent>();
        services.TryAddSingleton(TerraRaceOptions.From(configuration));
        services.TryAddSingleton<ITerraRaceDomainService, TerraRaceDomainService>();
        services.TryAddSingleton<TerraRaceTownRuleService>();
        services.AddScoped<DailyDungeonEntryRefresh<TerraRaceEvent>>();
        services.AddScheduledTaskFactory(sp => new("terra-race.daily-refresh",
            new DailyResetTaskSchedule(sp.GetRequiredService<IDailyResetRuleService>()), typeof(DailyDungeonEntryRefresh<TerraRaceEvent>)));
    }
}
