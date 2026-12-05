using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed class KronosDungeonDomainService(KronosDungeonRuleService rules, IEventManagementDomainService events,
    TimeProvider clock, ISelectedSessionDomainService sessions, IOnlineCharacterRuntimeDomainService online,
    IGuildDomainStore guilds, ICharacterDomainService characters, IDungeonAdmissionDomainService admission,
    IDungeonStructureRuleService layouts, IDungeonVisitDomainService visits, IDungeonRunCombatDomainService runs,
    IItemDeliveryDomainService items) : IKronosDungeonDomainService
{
    public DungeonRunKind Kind => DungeonRunKind.Kronos;
    public bool Supports(int dungeonId) => KronosDungeonRuleService.Supports(dungeonId);

    public async ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct)
    {
        if (!Supports(context.DungeonId) || context.RequestMode != 0 || context.PracticeMode != 0
            || context.MirrorQuestId is not null || context.Facts.Intent.Kind != DungeonEntryIntentKind.Interactive)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);
        if (!await events.IsOpenAsync<KronosEntranceEvent>(clock.GetUtcNow(), ct).ConfigureAwait(false))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.OutsideOpeningHours);
        if (context.Facts.Difficulty != KronosDungeonRuleService.Difficulty(context.DungeonId))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.DifficultyNotUnlocked);

        if (context.Participants.Count == 0)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);
        if (!await rules.HasEntranceAsync(ct).ConfigureAwait(false))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.ConfigurationInvalid, "Kronos town and world map must be registered in the PVF.");

        var requiresSameGuild = context.DungeonId == KronosDungeonRuleService.GuildDungeonId && context.Participants.Count > 1;
        GuildId? partyGuild = null;
        foreach (var member in context.Participants)
        {
            if (runs.Find(member.CharacterId) is not null)
                return new(null, DungeonEntryFailure.AlreadyInDungeon, member.Slot);
            if (!sessions.TryGetInWorld(member.CharacterId, out var selected) || selected.AccountId != member.AccountId
                || online.PositionOf(selected) is not { TownId: KronosDungeonRuleService.TownId, AreaId: KronosDungeonRuleService.GateAreaId })
                return new(null, DungeonEntryFailure.MissingPrerequisite, member.Slot);
            if (!requiresSameGuild) continue;
            var membership = await guilds.FindMembershipAsync(member.CharacterId, ct).ConfigureAwait(false);
            if (membership is null || partyGuild is { } id && membership.Guild.Id != id)
                return new(null, DungeonEntryFailure.MissingPrerequisite, member.Slot);
            partyGuild = membership.Guild.Id;
        }

        return await admission.ExecuteAsync(context, new()
        {
            RequireMinimumLevel = true,
            EnforceOrdinaryDifficulty = false,
            ConsumesFatigue = false,
            RequiredItemsOverride = [KronosDungeonRuleService.Ticket(context.DungeonId)],
        }, async (receipt, token) =>
        {
            byte monsterLevel = 0;
            foreach (var member in receipt.Permits)
            {
                var progress = await characters.Get(member.Participant.CharacterId).ProgressAsync(token).ConfigureAwait(false);
                if (progress is null)
                    return new(null, DungeonEntryFailure.LevelTooLow, member.Participant.Slot);
                monsterLevel = Math.Max(monsterLevel, progress.Level);
            }
            return await visits.ResolveAndEnterAsync(layouts, context.Participants, context.DungeonId,
                context.Facts, receipt, layout => layout with
                {
                    Mode = new DungeonRunMode.Kronos(rules.Reward(context.DungeonId)),
                    BasisLevel = monsterLevel,
                    FixedMonsterLevel = monsterLevel,
                    ConsumesFatigue = false,
                }, token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
    }

    public async ValueTask CompleteClearAsync(DungeonActorDeathClaim death,
        IReadOnlyList<SelectedSessionIdentity> participants, CancellationToken ct)
    {
        // The shared death settlement owns this claim and commits it with the mail writes.
        if (runs.Find(death.CharacterId) is not { Layout.Mode: DungeonRunMode.Kronos plan, IsBossRoom: true } run
            || run.RunId != death.RunId || !runs.IsActorDeathClaimCurrent(death) || !runs.WillClearMap(death)
            || participants.Count != run.Participants.Count
            || participants.Select(x => x.CharacterId).Distinct().Count() != participants.Count
            || participants.Any(x => !run.Participants.Any(p => p.CharacterId == x.CharacterId && p.AccountId == x.AccountId)))
            throw new InvalidOperationException("Kronos rewards require the current boss clear and its participants.");

        foreach (var player in participants)
            await items.DeliverAsync(player.AccountId, player.CharacterId, [plan.Reward],
                "众神之墓通关奖励", ct, ItemDeliveryMode.MailOnly).ConfigureAwait(false);
    }
}
