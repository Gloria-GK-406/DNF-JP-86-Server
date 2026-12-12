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
    private static readonly FatigueRewardState Closed = new(false, 0, new(0, false));
    private static int EventId => FatigueRewardEvent.Definition.EventId;

    public async ValueTask HandleAsync(DomainEventEnvelope<CharacterFatigueSpent> message, CancellationToken ct)
    {
        var fact = message.Payload;
        var season = await ActiveSeasonAsync(fact.At, ct).ConfigureAwait(false);
        if (season is null) return;
        if (await characters.FindOwnerAsync(fact.Character, ct).ConfigureAwait(false) is { } account)
            await progress.AddSpentAsync(account, season, days.PeriodDay(fact.At), fact.Points, ct).ConfigureAwait(false);
    }

    public async ValueTask<FatigueRewardState> ReadAsync(AccountId account, DateTimeOffset at, CancellationToken ct)
    {
        var season = await ActiveSeasonAsync(at, ct).ConfigureAwait(false);
        return season is null ? Closed : await ReadActiveAsync(account, season, days.PeriodDay(at), ct).ConfigureAwait(false);
    }

    public async ValueTask<FatigueRewardClaim> ClaimAsync(SelectedSessionIdentity session, CancellationToken ct)
    {
        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        var now = clock.GetUtcNow();
        var season = await ActiveSeasonAsync(now, ct).ConfigureAwait(false);
        if (season is null) return new(FatigueRewardClaimStatus.Closed, Closed);
        var account = session.AccountId;
        var day = days.PeriodDay(now);
        var state = await ReadActiveAsync(account, season, day, ct).ConfigureAwait(false);
        if (runtime.StandingOf(session) is null || admission.Conflict(ActivityAdmission.TownItemAction, session) is not null)
            return new(FatigueRewardClaimStatus.OutsideTown, state);
        if (state.Progress.Claimed) return new(FatigueRewardClaimStatus.AlreadyClaimed, state);
        if (state.Progress.Points < state.Required) return new(FatigueRewardClaimStatus.InsufficientFatigue, state);
        if (!await progress.MarkClaimedAsync(account, season, day, state.Required, session.CharacterId, ct).ConfigureAwait(false))
            return new(FatigueRewardClaimStatus.AlreadyClaimed, await ReadActiveAsync(account, season, day, ct).ConfigureAwait(false));

        const int count = FatigueRewardRuleService.Count;
        var receipt = await delivery.GrantByMailAsync(account, session.CharacterId, [new(FatigueRewardRuleService.ItemId, count)],
            "消耗疲劳累计领奖", ct, new(MailDeliveryKey: $"fatigue-reward:{season}:{account.Value}:{day.DayNumber}",
                ExpiresAt: null)).ConfigureAwait(false);
        if (receipt.MailIds.Count == 0 || receipt.MailedCount != count)
            throw new InvalidOperationException("Incomplete fatigue reward delivery.");
        return new(FatigueRewardClaimStatus.Claimed, state with { Progress = state.Progress with { Claimed = true } });
    }

    private async ValueTask<string?> ActiveSeasonAsync(DateTimeOffset at, CancellationToken ct)
    {
        var configuration = await configurations.ConfigurationAsync(EventId, ct).ConfigureAwait(false);
        return configuration is not null && periods.IsActive(configuration, at)
            && await rules.CheckAvailabilityAsync(ct).ConfigureAwait(false) is null
            ? configuration.SeasonId : null;
    }

    private async ValueTask<FatigueRewardState> ReadActiveAsync(AccountId account, string season, DateOnly day,
        CancellationToken ct)
    {
        var current = await progress.ReadAsync(account, season, day, ct).ConfigureAwait(false);
        return new(true, FatigueRewardRuleService.RequiredFatigue, current ?? new(0, false));
    }
}
