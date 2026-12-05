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

internal sealed class ThreeKingdomsDungeonDomainService(ThreeKingdomsDungeonRuleService rules,
    IEventManagementDomainService events, IDailyResetRuleService daily, TimeProvider clock,
    ISelectedSessionDomainService sessions, IDungeonEntryIntentDomainService intents,
    IOnlineCharacterRuntimeDomainService onlineCharacters, ICharacterDomainService characters,
    IGuildMembershipQueryDomainService guilds, IUsageQuotaDomainService quotas, IEventService eventBus,
    IDungeonAdmissionDomainService admission, IDungeonStructureRuleService layouts, IDungeonVisitDomainService visits,
    IDungeonRunCombatDomainService runs, IItemDeliveryDomainService items) : IThreeKingdomsDungeonDomainService
{
    public DungeonRunKind Kind => DungeonRunKind.ThreeKingdoms;
    public bool Supports(int dungeonId) => rules.Supports(dungeonId);

    public async ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct)
    {
        var dungeonId = context.DungeonId;
        var requiresSameGuild = rules.IsGuildVariant(dungeonId) && context.Participants.Count > 1;
        if (!Supports(dungeonId) || context.RequestMode != 0 || context.PracticeMode != 0
            || context.MirrorQuestId is not null
            || context.Facts.Intent.Kind is not (DungeonEntryIntentKind.Interactive or DungeonEntryIntentKind.Directed)
            || context.Participants.Count is < 1 or > 4)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);
        if (context.Facts.Difficulty != DungeonDifficulty.Normal)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.DifficultyNotUnlocked);

        var now = clock.GetUtcNow();
        if (!await events.IsOpenAsync<ThreeKingdomsEntranceEvent>(now, ct).ConfigureAwait(false))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.OutsideOpeningHours);

        var day = daily.PeriodDay(now);
        var prerequisite = rules.Prerequisite(dungeonId);
        var origin = context.Facts.Intent.SelectionOrigin;
        if (!rules.IsEventGate(origin))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);

        byte monsterLevel = 0;
        GuildId? guild = null;
        foreach (var member in context.Participants)
        {
            if (sessions.Find(member.AccountId) is not { } selected || selected.CharacterId != member.CharacterId
                || !sessions.IsInWorld(selected) || onlineCharacters.StandingOf(selected) is not null
                || intents.Find(selected)?.SelectionOrigin != origin)
                return new(null, DungeonEntryFailure.MissingPrerequisite, member.Slot);
            var progress = await characters.Get(member.CharacterId).ProgressAsync(ct).ConfigureAwait(false);
            if (progress is null)
                return new(null, DungeonEntryFailure.LevelTooLow, member.Slot);
            monsterLevel = Math.Max(monsterLevel, progress.Level);

            if (requiresSameGuild)
            {
                var membership = await guilds.FindMembershipAsync(member.CharacterId, ct).ConfigureAwait(false);
                if (membership is null || guild is { } expected && membership.Guild.Id != expected)
                    return new(null, DungeonEntryFailure.MissingPrerequisite, member.Slot);
                guild = membership.Guild.Id;
            }

            if (prerequisite is { } rescue && await quotas.ReadAsync(member.CharacterId,
                    UsageQuotaKey.ThreeKingdomsClear(rescue, day), ct).ConfigureAwait(false) is null)
                return new(null, DungeonEntryFailure.MissingOrdinaryMapOpening, member.Slot);
        }

        return await admission.ExecuteAsync(context, rules.AdmissionFor(dungeonId, day),
            (receipt, token) => visits.ResolveAndEnterAsync(layouts, context.Participants, dungeonId, context.Facts,
            receipt, layout => layout with
            {
                Mode = new DungeonRunMode.Plain(Kind), FixedMonsterLevel = monsterLevel, BasisLevel = monsterLevel,
                ConsumesFatigue = false,
            }, token), ct).ConfigureAwait(false);
    }

    public async ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId, DateTimeOffset at, CancellationToken ct)
    {
        if (!rules.IsActivityShopNpc(npcId))
            return true;
        return onlineCharacters.StandingOf(session) is { Area: var area }
            && await events.IsOpenAsync<ThreeKingdomsEntranceEvent>(at, ct).ConfigureAwait(false)
            && await rules.ShopMatchesAreaAsync(npcId, area, ct).ConfigureAwait(false);
    }

    public async ValueTask CompleteClearAsync(DungeonActorDeathClaim death,
        IReadOnlyList<SelectedSessionIdentity> participants, CancellationToken ct)
    {
        var run = runs.Find(death.CharacterId);
        if (run is null || run.Layout.Mode.Kind != Kind || run.RunId != death.RunId || !run.IsBossRoom
            || !runs.IsActorDeathClaimCurrent(death) || !runs.WillClearMap(death))
            throw new InvalidOperationException("Three Kingdoms requires the current boss room clear.");

        var dungeonId = run.Layout.DungeonId;
        var day = daily.PeriodDay(death.OccurredAt!.Value);
        foreach (var participant in participants)
        {
            if (await quotas.ReadAsync(participant.CharacterId,
                    UsageQuotaKey.ThreeKingdomsClear(dungeonId, day), ct).ConfigureAwait(false) is null)
                await eventBus.DirectAsync(new ThreeKingdomsStageCleared(participant.CharacterId, dungeonId, day), ct)
                    .ConfigureAwait(false);

            await items.DeliverAsync(participant.AccountId, participant.CharacterId,
                [rules.ClearReward(dungeonId)],
                "三国副本通关奖励", ct, ItemDeliveryMode.MailOnly).ConfigureAwait(false);
        }
    }

    public async ValueTask<IReadOnlyList<ThreeKingdomsRemainingEntries>> ReadRemainingAsync(
        CharacterId character, DateTimeOffset at, CancellationToken ct)
    {
        if (!await events.IsOpenAsync<ThreeKingdomsEntranceEvent>(at, ct).ConfigureAwait(false))
            return [];

        var day = daily.PeriodDay(at);
        var remaining = new List<ThreeKingdomsRemainingEntries>();
        foreach (var dungeon in ThreeKingdomsDungeonRuleService.DungeonIds)
        {
            var entries = await quotas.ReadAsync(character, UsageQuotaKey.ThreeKingdoms(dungeon, day), ct).ConfigureAwait(false);
            remaining.Add(rules.RemainingEntries(dungeon, entries?.UsedCount ?? 0));
        }
        return remaining;
    }

    public async ValueTask<ThreeKingdomsProgress?> ReadProgressAsync(CharacterId character, DateTimeOffset at, CancellationToken ct)
    {
        if (!await events.IsOpenAsync<ThreeKingdomsEntranceEvent>(at, ct).ConfigureAwait(false))
            return null;

        var day = daily.PeriodDay(at);
        var cleared = new HashSet<int>();
        foreach (var dungeonId in ThreeKingdomsDungeonRuleService.DungeonIds)
            if (await quotas.ReadAsync(character, UsageQuotaKey.ThreeKingdomsClear(dungeonId, day), ct).ConfigureAwait(false) is not null)
                cleared.Add(dungeonId);
        return rules.Progress(cleared);
    }
}
