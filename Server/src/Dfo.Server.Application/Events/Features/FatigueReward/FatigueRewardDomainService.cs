using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class FatigueRewardDomainService(IEventPersistence configurations, IFatigueRewardPersistence progress,
    IEventPeriodRuleService periods, IDailyResetRuleService days, ICharacterTable characters,
    IOnlineCharacterRuntimeDomainService runtime, ICharacterActivityAdmission admission, FatigueRewardEvent declaration,
    IItemDeliveryDomainService delivery, TimeProvider clock)
    : IFatigueRewardDomainService, IDomainEventSubscriber<CharacterFatigueSpent>
{
    private static readonly FatigueRewardState Closed = new(false, false, 0, new(0, false));
    private static int EventId => FatigueRewardEvent.Definition.EventId;

    public async ValueTask HandleAsync(DomainEventEnvelope<CharacterFatigueSpent> message, CancellationToken ct)
    {
        var fact = message.Payload;
        var configuration = await ActiveConfigurationAsync(fact.At, ct).ConfigureAwait(false);
        if (configuration is null) return;
        if (await characters.FindOwnerAsync(fact.Character, ct).ConfigureAwait(false) is { } account)
            await progress.AddSpentAsync(account, configuration.SeasonId, days.PeriodDay(fact.At), fact.Points, ct).ConfigureAwait(false);
    }

    public async ValueTask<FatigueRewardState> ReadAsync(AccountId account, DateTimeOffset at, CancellationToken ct)
    {
        var configuration = await ActiveConfigurationAsync(at, ct).ConfigureAwait(false);
        return configuration is null ? Closed : await ReadActiveAsync(account, configuration, days.PeriodDay(at), ct).ConfigureAwait(false);
    }

    public async ValueTask<FatigueRewardClaim> ClaimAsync(SelectedSessionIdentity session, bool native, CancellationToken ct)
    {
        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        var now = clock.GetUtcNow();
        var configuration = await ActiveConfigurationAsync(now, ct).ConfigureAwait(false);
        if (configuration is null) return new(FatigueRewardClaimStatus.Closed, Closed);
        var account = session.AccountId;
        var day = days.PeriodDay(now);
        var state = await ReadActiveAsync(account, configuration, day, ct).ConfigureAwait(false);
        if (native && !state.NativeWindow) return new(FatigueRewardClaimStatus.ChatOnly, state);
        if (runtime.StandingOf(session) is null || admission.Conflict(ActivityAdmission.TownItemAction, session) is not null)
            return new(FatigueRewardClaimStatus.OutsideTown, state);
        if (state.Progress.Claimed) return new(FatigueRewardClaimStatus.AlreadyClaimed, state);
        if (state.Progress.Points < state.Required) return new(FatigueRewardClaimStatus.InsufficientFatigue, state);
        if (!await progress.MarkClaimedAsync(account, configuration.SeasonId, day, state.Required, session.CharacterId, ct).ConfigureAwait(false))
            return new(FatigueRewardClaimStatus.AlreadyClaimed, await ReadActiveAsync(account, configuration, day, ct).ConfigureAwait(false));

        var rules = FatigueRewardParameters.Read(configuration.Parameters);
        var receipt = await delivery.GrantByMailAsync(account, session.CharacterId, [new(rules.ItemId, rules.Count)],
            "消耗疲劳累计领奖", ct, new(MailDeliveryKey: $"fatigue-reward:{configuration.SeasonId}:{account.Value}:{day.DayNumber}",
                ExpiresAt: null)).ConfigureAwait(false);
        if (receipt.MailIds.Count == 0 || receipt.MailedCount != rules.Count)
            throw new InvalidOperationException("Incomplete fatigue reward delivery.");
        return new(FatigueRewardClaimStatus.Claimed, state with { Progress = state.Progress with { Claimed = true } });
    }

    private async ValueTask<EventConfiguration?> ActiveConfigurationAsync(DateTimeOffset at, CancellationToken ct)
    {
        var configuration = await configurations.ConfigurationAsync(EventId, ct).ConfigureAwait(false);
        if (configuration is null || !periods.IsActive(configuration, at)) return null;
        var availability = await declaration.CheckAvailabilityAsync(configuration, false, ct).ConfigureAwait(false);
        return availability.UnavailableReason is null ? configuration : null;
    }

    private async ValueTask<FatigueRewardState> ReadActiveAsync(AccountId account, EventConfiguration configuration, DateOnly day,
        CancellationToken ct)
    {
        var rules = FatigueRewardParameters.Read(configuration.Parameters);
        var current = await progress.ReadAsync(account, configuration.SeasonId, day, ct).ConfigureAwait(false);
        // The client loads its displayed threshold and reward directly from the PVF.
        return new(true, rules == FatigueRewardParameters.Default, rules.RequiredFatigue, current ?? new(0, false));
    }
}
