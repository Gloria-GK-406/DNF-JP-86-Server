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

internal sealed class TerraRaceEvent(TerraRaceTownRuleService town)
    : IManagedEventDeclaration, IManagedEventInfoContribution, IManagedEventDynamicSurface
{
    public static ManagedEventDefinition Definition { get; } = new(ITerraRaceDomainService.EventId, "terra-race",
        new(0, "initial", false, "泰拉遗迹竞速", "泰拉遗迹竞速",
            "单人限时击破遗迹目标，个人最佳成绩进入本期排行榜。", "", "", null, null), SupportsNewSeason: true)
    {
        Deployment = new("TerraRace") { SwitchedSurfaces = [ManagedEventSurface.TownNpc] },
    };

    public async ValueTask<IReadOnlyList<TownNpcPlacement>> ReadTownNpcsAsync(byte townId, byte areaId, CancellationToken ct) =>
        await town.ReadPlacementAsync(townId, areaId, ct).ConfigureAwait(false) is { } gate ? [gate] : [];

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

internal sealed class TerraRaceDomainService(TerraRaceRuleService rules, IEventManagementDomainService activities,
    IEventPersistence configurations, ITerraRaceDomainStore standings, IDungeonAdmissionDomainService admission, IDungeonVisitDomainService visits,
    IItemDeliveryDomainService delivery, IDailyDungeonEntryLedger entries, IDailyResetRuleService days, TimeProvider clock) : ITerraRaceDomainService
{
    public ValueTask<bool> IsOpenAsync(DateTimeOffset at, CancellationToken ct) =>
        activities.IsOpenAsync<TerraRaceEvent>(at, ct);

    public async ValueTask<byte> ReadRemainingEntriesAsync(AccountId account, DateTimeOffset at, CancellationToken ct) =>
        await IsOpenAsync(at, ct).ConfigureAwait(false)
            ? (byte)Math.Max(0, rules.DailyEntries - await entries.ReadConsumedAsync(ITerraRaceDomainService.DungeonId, account, days.PeriodDay(at), ct).ConfigureAwait(false))
            : (byte)0;

    private async ValueTask<EventConfiguration?> OpenConfigurationAsync(DateTimeOffset at, CancellationToken ct) =>
        await IsOpenAsync(at, ct).ConfigureAwait(false)
            ? await configurations.ConfigurationAsync(TerraRaceEvent.Definition.EventId, ct).ConfigureAwait(false)
            : null;

    public async ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct)
    {
        if (!rules.SupportsEntry(context))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);
        var now = clock.GetUtcNow();
        if (await OpenConfigurationAsync(now, ct).ConfigureAwait(false) is not { } period)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.OutsideOpeningHours);

        var account = context.Participants[0].AccountId;
        var day = days.PeriodDay(now);
        if (await entries.ReadConsumedAsync(ITerraRaceDomainService.DungeonId, account, day, ct).ConfigureAwait(false) >= rules.DailyEntries)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.DailyEntryLimitReached);

        var facts = context.Facts with { Difficulty = DungeonDifficulty.Normal };
        DungeonLayout layout;
        try
        {
            layout = await rules.PrepareArenaAsync(period.SeasonId, facts, Random.Shared.Next(), ct).ConfigureAwait(false);
        }
        catch (InvalidDataException error)
        {
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.ConfigurationInvalid, error.Message);
        }

        return await admission.ExecuteAsync(context with { Facts = facts }, rules.AdmissionRules,
            async (receipt, token) =>
            {
                var attempt = await visits.EnterGrantedPartyAsync(context.Participants, layout, facts, receipt, token)
                    .ConfigureAwait(false);
                if (attempt.Entry?.Change is not { } change)
                    return attempt;
                return await entries.TryConsumeAsync(ITerraRaceDomainService.DungeonId, account, day, change.Run.RunId,
                    rules.DailyEntries, token).ConfigureAwait(false)
                    ? attempt
                    : DungeonEntryAttempt.Refused(DungeonEntryFailure.DailyEntryLimitReached);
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
        services.TryAddSingleton<TerraRaceRuleService>();
        services.TryAddSingleton<ITerraRaceDomainService, TerraRaceDomainService>();
        services.TryAddSingleton<TerraRaceTownRuleService>();
        services.AddScoped<DailyDungeonEntryRefresh<TerraRaceEvent>>();
        services.AddScheduledTaskFactory(sp => new("terra-race.daily-refresh",
            new DailyResetTaskSchedule(sp.GetRequiredService<IDailyResetRuleService>()), typeof(DailyDungeonEntryRefresh<TerraRaceEvent>)));
    }
}
