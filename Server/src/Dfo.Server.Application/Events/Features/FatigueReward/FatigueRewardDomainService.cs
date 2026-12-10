using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class FatigueRewardDomainService(IEventPersistence configurations, IFatigueRewardPersistence progress,
    IEventPeriodRuleService periods, IDailyResetRuleService days, ICharacterTable characters,
    IOnlineCharacterRuntimeDomainService runtime, ICharacterActivityAdmission admission, FatigueRewardRuleService rules,
    IItemDeliveryDomainService delivery, TimeProvider clock)
    : IFatigueRewardDomainService, IDomainEventSubscriber<CharacterFatigueSpent>
{
    private static readonly FatigueRewardState Closed = new(false, false, 0, new(0, false));
    private static int EventId => FatigueRewardEvent.Definition.EventId;

    public async ValueTask HandleAsync(DomainEventEnvelope<CharacterFatigueSpent> message, CancellationToken ct)
    {
        var fact = message.Payload;
        var active = await ActiveRewardAsync(fact.At, ct).ConfigureAwait(false);
        if (active is null) return;
        if (await characters.FindOwnerAsync(fact.Character, ct).ConfigureAwait(false) is { } account)
            await progress.AddSpentAsync(account, active.SeasonId, days.PeriodDay(fact.At), fact.Points, ct).ConfigureAwait(false);
    }

    public async ValueTask<FatigueRewardState> ReadAsync(AccountId account, DateTimeOffset at, CancellationToken ct)
    {
        var active = await ActiveRewardAsync(at, ct).ConfigureAwait(false);
        return active is null ? Closed : await ReadActiveAsync(account, active, days.PeriodDay(at), ct).ConfigureAwait(false);
    }

    public async ValueTask<FatigueRewardClaim> ClaimAsync(SelectedSessionIdentity session, bool native, CancellationToken ct)
    {
        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        var now = clock.GetUtcNow();
        var active = await ActiveRewardAsync(now, ct).ConfigureAwait(false);
        if (active is null) return new(FatigueRewardClaimStatus.Closed, Closed);
        var account = session.AccountId;
        var day = days.PeriodDay(now);
        var state = await ReadActiveAsync(account, active, day, ct).ConfigureAwait(false);
        if (native && !state.NativeWindow) return new(FatigueRewardClaimStatus.ChatOnly, state);
        if (runtime.StandingOf(session) is null || admission.Conflict(ActivityAdmission.TownItemAction, session) is not null)
            return new(FatigueRewardClaimStatus.OutsideTown, state);
        if (state.Progress.Claimed) return new(FatigueRewardClaimStatus.AlreadyClaimed, state);
        if (state.Progress.Points < state.Required) return new(FatigueRewardClaimStatus.InsufficientFatigue, state);
        if (!await progress.MarkClaimedAsync(account, active.SeasonId, day, state.Required, session.CharacterId, ct).ConfigureAwait(false))
            return new(FatigueRewardClaimStatus.AlreadyClaimed, await ReadActiveAsync(account, active, day, ct).ConfigureAwait(false));

        var rule = active.Rule;
        var receipt = await delivery.GrantByMailAsync(account, session.CharacterId, [new(rule.ItemId, rule.Count)],
            "消耗疲劳累计领奖", ct, new(MailDeliveryKey: $"fatigue-reward:{active.SeasonId}:{account.Value}:{day.DayNumber}",
                ExpiresAt: null)).ConfigureAwait(false);
        if (receipt.MailIds.Count == 0 || receipt.MailedCount != rule.Count)
            throw new InvalidOperationException("Incomplete fatigue reward delivery.");
        return new(FatigueRewardClaimStatus.Claimed, state with { Progress = state.Progress with { Claimed = true } });
    }

    private async ValueTask<ActiveReward?> ActiveRewardAsync(DateTimeOffset at, CancellationToken ct)
    {
        var configuration = await configurations.ConfigurationAsync(EventId, ct).ConfigureAwait(false);
        if (configuration is null || !periods.IsActive(configuration, at)) return null;
        var (rule, unavailable) = await rules.ReadAvailableAsync(configuration, ct).ConfigureAwait(false);
        return unavailable is null ? new(configuration.SeasonId, rule) : null;
    }

    private async ValueTask<FatigueRewardState> ReadActiveAsync(AccountId account, ActiveReward active, DateOnly day,
        CancellationToken ct)
    {
        var rule = active.Rule;
        var current = await progress.ReadAsync(account, active.SeasonId, day, ct).ConfigureAwait(false);
        // The client loads its displayed threshold and reward directly from the PVF.
        return new(true, rule.MatchesNativeContent, rule.RequiredFatigue, current ?? new(0, false));
    }

    private sealed record ActiveReward(string SeasonId, FatigueRewardParameters Rule);
}
