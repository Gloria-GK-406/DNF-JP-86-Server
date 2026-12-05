using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed class RoundTableDungeonDomainService(RoundTableDungeonRuleService rules,
    IEventManagementDomainService events, IDailyResetRuleService daily, TimeProvider clock,
    ISelectedSessionDomainService sessions, IDungeonEntryIntentDomainService intents,
    IOnlineCharacterRuntimeDomainService online, ICharacterDomainService characters,
    ICharacterFatigueDomainService fatigue, IGuildMembershipQueryDomainService guilds,
    IUsageQuotaDomainService quotas, IEventService eventBus, IDungeonAdmissionDomainService admission,
    IDungeonStructureRuleService layouts, IDungeonVisitDomainService visits,
    IDungeonRunCombatDomainService runs, IItemDeliveryDomainService items,
    RoundTableQuestPolicy quests, RoundTableAdmissionOptions options) : IRoundTableDungeonDomainService
{
    public DungeonRunKind Kind => DungeonRunKind.RoundTable;
    public bool QuestPathEnabled => quests.Enabled;
    public bool Supports(int dungeonId) => rules.Supports(dungeonId);

    public async ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct)
    {
        var dungeonId = context.DungeonId;
        var guildMode = rules.RequiresGuild(dungeonId);
        var requiresGuildParty = guildMode && !(options.AllowSoloGuildRoute && context.Participants.Count == 1);
        var origin = context.Facts.Intent.SelectionOrigin;
        if (!Supports(dungeonId) || context.RequestMode != 0 || context.PracticeMode != 0 || context.MirrorQuestId is not null
            || context.Facts.Intent.Kind is not (DungeonEntryIntentKind.Interactive or DungeonEntryIntentKind.Directed)
            || !RoundTableDungeonRuleService.IsEventGate(origin)
            || context.Participants.Count < (requiresGuildParty ? 2 : 1) || context.Participants.Count > 4)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);
        if (context.Facts.Difficulty != DungeonDifficulty.Normal)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.DifficultyNotUnlocked);

        var now = clock.GetUtcNow();
        if (!await events.IsOpenAsync<RoundTableEntranceEvent>(now, ct).ConfigureAwait(false))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.OutsideOpeningHours);

        var day = daily.PeriodDay(now);
        var prerequisite = rules.Prerequisite(dungeonId);
        byte monsterLevel = 0;
        GuildId? guild = null;
        foreach (var member in context.Participants)
        {
            if (sessions.Find(member.AccountId) is not { } selected || selected.CharacterId != member.CharacterId
                || !sessions.IsInWorld(selected) || online.StandingOf(selected) is not null
                || intents.Find(selected)?.SelectionOrigin != origin)
                return new(null, DungeonEntryFailure.MissingPrerequisite, member.Slot);

            var progress = await characters.Get(member.CharacterId).ProgressAsync(ct).ConfigureAwait(false);
            if (progress is null || progress.Level < 50)
                return new(null, DungeonEntryFailure.LevelTooLow, member.Slot);
            if (quests.Enabled && !await quests.HasClearedAsync(selected, RoundTableQuestIds.Introduction, ct).ConfigureAwait(false))
                return new(null, DungeonEntryFailure.MissingPrerequisite, member.Slot);
            monsterLevel = Math.Max(monsterLevel, progress.Level);
            if ((await fatigue.BalanceAtAsync(member.CharacterId, now, ct).ConfigureAwait(false)).Remaining
                < RoundTableDungeonRuleService.EntryFatigue)
                return new(null, DungeonEntryFailure.InsufficientFatigue, member.Slot);

            if (requiresGuildParty)
            {
                var membership = await guilds.FindMembershipAsync(member.CharacterId, ct).ConfigureAwait(false);
                if (membership is null || guild is { } expected && membership.Guild.Id != expected)
                    return new(null, DungeonEntryFailure.MissingPrerequisite, member.Slot);
                guild = membership.Guild.Id;
            }

            if (prerequisite is { } stage && !await HasClearedAsync(member.CharacterId, stage, day, ct).ConfigureAwait(false))
                return new(null, DungeonEntryFailure.MissingOrdinaryMapOpening, member.Slot);
        }

        return await admission.ExecuteAsync(context, new()
        {
            RequireMinimumLevel = true,
            Quota = new(UsageQuotaFamily.RoundTable, day, RoundTableDungeonRuleService.DailyEntries, dungeonId),
        }, (receipt, token) => visits.ResolveAndEnterAsync(layouts, context.Participants, dungeonId, context.Facts,
            receipt, layout => layout with
            {
                Mode = new DungeonRunMode.RoundTable(day), FixedMonsterLevel = monsterLevel, BasisLevel = monsterLevel,
            }, token), ct).ConfigureAwait(false);
    }

    public async ValueTask CompleteClearAsync(DungeonActorDeathClaim death,
        IReadOnlyList<SelectedSessionIdentity> participants, CancellationToken ct)
    {
        var run = runs.Find(death.CharacterId);
        if (run is null || run.Layout.Mode is not DungeonRunMode.RoundTable mode || run.RunId != death.RunId || !run.IsBossRoom
            || !runs.IsActorDeathClaimCurrent(death) || !runs.WillClearMap(death))
            throw new InvalidOperationException("Round Table requires the current boss room clear.");

        var dungeonId = run.Layout.DungeonId;
        var day = mode.EntryDay;
        foreach (var participant in participants.DistinctBy(member => member.CharacterId))
        {
            // A run belongs to the day that reserved its entry, even if the boss falls after reset.
            if (!await HasClearedAsync(participant.CharacterId, dungeonId, day, ct).ConfigureAwait(false))
                await eventBus.DirectAsync(new RoundTableStageCleared(participant.CharacterId, dungeonId, day), ct)
                    .ConfigureAwait(false);
            await items.DeliverAsync(participant.AccountId, participant.CharacterId,
                [new(RoundTableDungeonRuleService.SealItemId, rules.RewardCount(dungeonId))],
                "圆桌骑士通关奖励", ct, ItemDeliveryMode.MailOnly).ConfigureAwait(false);
        }
    }

    public async ValueTask<RoundTableDungeonState?> ReadStateAsync(CharacterId character, DateTimeOffset at, CancellationToken ct)
    {
        if (!await events.IsOpenAsync<RoundTableEntranceEvent>(at, ct).ConfigureAwait(false))
            return null;

        var day = daily.PeriodDay(at);
        var entries = new List<RoundTableRemainingEntries>();
        var cleared = new HashSet<int>();
        foreach (var dungeon in RoundTableDungeonRuleService.NormalRoute.Concat(RoundTableDungeonRuleService.GuildRoute))
        {
            var usage = await quotas.ReadAsync(character, UsageQuotaKey.RoundTable(dungeon, day), ct).ConfigureAwait(false);
            entries.Add(new(dungeon, checked((byte)Math.Max(0, RoundTableDungeonRuleService.DailyEntries - (usage?.UsedCount ?? 0)))));
            if (await HasClearedAsync(character, dungeon, day, ct).ConfigureAwait(false))
                cleared.Add(dungeon);
        }
        return new(entries, (byte)RoundTableDungeonRuleService.NormalRoute.TakeWhile(cleared.Contains).Count(),
            (byte)RoundTableDungeonRuleService.GuildRoute.TakeWhile(cleared.Contains).Count());
    }

    private async ValueTask<bool> HasClearedAsync(CharacterId character, int dungeon, DateOnly day, CancellationToken ct) =>
        await quotas.ReadAsync(character, UsageQuotaKey.RoundTableClear(dungeon, day), ct).ConfigureAwait(false) is not null;
}
