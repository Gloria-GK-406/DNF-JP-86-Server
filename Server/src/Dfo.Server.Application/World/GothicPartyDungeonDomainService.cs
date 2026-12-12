using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed class GothicPartyDungeonDomainService(
    IContentGate gate, TimeProvider clock, IUsageQuotaDomainService quotas,
    GothicPartyRuleService rules, ISelectedSessionDomainService sessions, IOnlineCharacterRuntimeDomainService online,
    ICharacterDomainService characters, IDungeonAdmissionDomainService admission, IDungeonStructureRuleService layouts,
    IDungeonVisitDomainService visits, IItemDeliveryDomainService items)
    : IGothicPartyDungeonDomainService, IDungeonBossClearHook
{
    public DungeonRunKind Kind => DungeonRunKind.GothicParty;

    public async ValueTask<GothicPartyQuotaSnapshot> ReadQuotaAtAsync(CharacterId character, DateTimeOffset at, CancellationToken ct)
    {
        var quota = await quotas.ReadAsync(character, rules.EntryQuotaKey(at), ct).ConfigureAwait(false);
        return GothicPartyRuleService.QuotaSnapshot(quota);
    }

    public async ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct)
    {
        if (!GothicPartyRuleService.AcceptsEntryRequest(context))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);

        var now = clock.GetUtcNow();
        if (!rules.IsInOpeningWindow(now)
            || !await gate.IsAvailableAsync(GatedContent.Dungeon(GothicPartyRuleService.DungeonId), now, ct).ConfigureAwait(false))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.OutsideOpeningHours);
        if (!GothicPartyRuleService.AcceptsDifficulty(context.Facts.Difficulty))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.DifficultyNotUnlocked);

        foreach (var member in context.Participants)
        {
            if (!sessions.TryGetInWorld(member.CharacterId, out var selected) || selected.AccountId != member.AccountId
                || !GothicPartyRuleService.IsHall(online.PositionOf(selected)))
                return new(null, DungeonEntryFailure.MissingPrerequisite, member.Slot);
        }

        if (!await rules.IsCandidateAvailableAsync(ct).ConfigureAwait(false))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.ConfigurationInvalid, "Gothic Party requires the candidate PVF.");

        return await admission.ExecuteAsync(context, rules.Admission(now), async (receipt, token) =>
        {
            List<byte> memberLevels = [];
            foreach (var permit in receipt.Permits)
            {
                var member = permit.Participant;
                var progress = await characters.Get(member.CharacterId).ProgressAsync(token).ConfigureAwait(false);
                if (progress is null) return new(null, DungeonEntryFailure.LevelTooLow, member.Slot);
                memberLevels.Add(progress.Level);
            }

            return await visits.ResolveAndEnterAsync(layouts, context.Participants, context.DungeonId, context.Facts, receipt,
                layout => rules.PrepareLayout(layout, memberLevels), token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
    }

    public bool IsSelectionArea(SelectedSessionIdentity session) => GothicPartyRuleService.IsHall(online.PositionOf(session));

    public async ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId, int shopId,
        DateTimeOffset at, CancellationToken ct)
    {
        if (!GothicPartyRuleService.UsesActivityShop(npcId, shopId))
            return true;

        return GothicPartyRuleService.MatchesShop(npcId, shopId, online.StandingOf(session)?.Position)
            && await rules.IsCandidateAvailableAsync(ct).ConfigureAwait(false)
            && await gate.IsAvailableAsync(GatedContent.Dungeon(GothicPartyRuleService.DungeonId), at, ct).ConfigureAwait(false);
    }

    public async ValueTask CompleteClearAsync(DungeonActorDeathClaim death,
        IReadOnlyList<SelectedSessionIdentity> participants, CancellationToken ct)
    {
        var grant = GothicPartyRuleService.ClearReward(death.Run.Layout.Mode);
        foreach (var player in participants)
            await items.GrantByMailAsync(player.AccountId, player.CharacterId, [grant],
                "哥特萝莉派对通关奖励", ct).ConfigureAwait(false);
    }
}
