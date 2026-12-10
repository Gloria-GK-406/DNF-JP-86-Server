using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed class TreasureCityDomainService(TreasureCityRuleService rules, IDungeonAdmissionDomainService admission,
    IDungeonVisitDomainService visits, IDungeonStructureRuleService layouts, IDungeonRunCombatDomainService runs,
    ISelectedSessionDomainService sessions, IOnlineCharacterRuntimeDomainService runtime,
    ICharacterDomainService characters, IDailyResetRuleService daily, IUsageQuotaDomainService quotas,
    IItemDeliveryDomainService delivery, IEventService events, IEventManagementDomainService management,
    TimeProvider clock) : ITreasureCityDomainService
{
    public DungeonRunKind Kind => DungeonRunKind.TreasureCity;
    public bool Supports(int dungeonId) => dungeonId == TreasureCityRuleService.DungeonId;

    public async ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct)
    {
        var intent = context.Facts.Intent;
        var selectedFromGate = intent.Kind == DungeonEntryIntentKind.Interactive
            || intent.Kind == DungeonEntryIntentKind.Directed && intent.DirectedDungeonId == context.DungeonId;
        if (!Supports(context.DungeonId) || context.RequestMode != 0 || context.PracticeMode != 0 || context.Facts.IsPractice
            || context.MirrorQuestId is not null || !selectedFromGate
            || context.Participants.Count != 1)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);
        var now = clock.GetUtcNow();
        if (!await management.IsOpenAsync<TreasureCityEvent>(now, ct).ConfigureAwait(false))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.OutsideOpeningHours);

        TreasureCityDefinition? content;
        try { content = await rules.DefinitionAsync(ct).ConfigureAwait(false); }
        catch (InvalidDataException error) { return DungeonEntryAttempt.Refused(DungeonEntryFailure.ConfigurationInvalid, error.Message); }
        if (content is null) return DungeonEntryAttempt.Refused(DungeonEntryFailure.DungeonNotFound);

        var player = context.Participants[0];
        if (!sessions.TryGetInWorld(player.CharacterId, out var session) || session.AccountId != player.AccountId
            || runtime.PositionOf(session) is not { TownId: TreasureCityRuleService.TownId } position
            || !content.GateAreas.Contains(position.AreaId))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);

        return await admission.ExecuteAsync(context, new()
        {
            RequireMinimumLevel = true,
            Quota = new(UsageQuotaFamily.TreasureCity, daily.PeriodDay(now), rules.DailyEntries),
        }, async (receipt, token) =>
        {
            var progress = await characters.Get(player.CharacterId).ProgressAsync(token).ConfigureAwait(false);
            if (progress is null) return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);
            return await visits.ResolveAndEnterAsync(layouts, context.Participants, context.DungeonId, context.Facts,
                receipt, layout => layout with
                {
                    Mode = new DungeonRunMode.TreasureCity(content.ClearReward, content.Merchants),
                    FixedMonsterLevel = progress.Level,
                }, token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
    }

    public async ValueTask CompleteClearAsync(DungeonActorDeathClaim death,
        IReadOnlyList<SelectedSessionIdentity> participants, CancellationToken ct)
    {
        if (runs.Find(death.CharacterId) is not { Layout.Mode: DungeonRunMode.TreasureCity mode, IsBossRoom: true } run
            || run.RunId != death.RunId || !runs.IsActorDeathClaimCurrent(death) || !runs.WillClearMap(death)
            || participants.Count != 1 || participants[0] is not { } player || !sessions.IsInWorld(player)
            || player.CharacterId != death.CharacterId || !run.Participants.Any(x => x.AccountId == player.AccountId
                && x.CharacterId == player.CharacterId))
            throw new InvalidOperationException("Treasure City reward requires the current solo boss-room clear.");
        await DeliverAsync(player.AccountId, player.CharacterId, mode.ClearReward, "财宝之城通关奖励", ct).ConfigureAwait(false);
    }

    public async ValueTask RecordRecommendedClearAsync(DungeonRunState run, DungeonClearParticipant player,
        int level, DateTimeOffset clearedAt, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (rules.LastMilestone == 0 || daily.PeriodDay(clearedAt) != daily.PeriodDay(now)
            || !TreasureCityRuleService.CountsClearsOf(run.Layout)
            || !await management.IsOpenAsync<TreasureCityEvent>(now, ct).ConfigureAwait(false))
            return;
        TreasureCityDefinition? content;
        try { content = await rules.DefinitionAsync(ct).ConfigureAwait(false); }
        catch (InvalidDataException) { return; }
        if (content is null || level < content.Dungeon.MinimumRequiredLevel
            || content.Dungeon.RequiredItems is not [var ticket]
            || !await rules.IsRecommendedAsync(run.Layout.DungeonId, level, ct).ConfigureAwait(false))
            return;

        var day = daily.PeriodDay(clearedAt);
        var key = UsageQuotaKey.TreasureCity("recommended-clears", day);
        var before = await quotas.ReadAsync(player.CharacterId, key, ct).ConfigureAwait(false);
        if ((before?.UsedCount ?? 0) >= rules.LastMilestone) return;
        var count = (before?.UsedCount ?? 0) + 1;
        await events.DirectAsync(new TreasureCityQuotaRecorded(player.CharacterId, key, before, count), ct).ConfigureAwait(false);
        if (rules.GrantsTicketAt(count))
            await DeliverAsync(player.AccountId, player.CharacterId, new(ticket.ItemId, 1),
                "财宝之城推荐地下城奖励", ct).ConfigureAwait(false);
    }

    private async ValueTask DeliverAsync(AccountId account, CharacterId character, ItemDeliveryGrant grant,
        string reason, CancellationToken ct)
    {
        var receipt = await delivery.GrantToInventoryAsync(account, character, [grant], reason, ct,
            mailOverflow: true, new ItemDeliveryOptions { NotifyOnline = true }).ConfigureAwait(false);
        if (receipt.Allocations is not [var allocation] || allocation.ItemId != grant.ItemId
            || allocation.Discarded != 0 || allocation.InInventory + allocation.Mailed != grant.Count
            || (allocation.Mailed > 0 && receipt.MailIds.Count == 0))
            throw new InvalidOperationException("Treasure City could not deliver the full reward.");
    }
}
