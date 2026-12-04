using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.Events;

internal sealed class FourDayChallengeDomainService(IEventPersistence events, IEventPeriodRuleService periods,
    IFourDayChallengePersistence persistence, IItemDeliveryDomainService delivery, FourDayChallengeRuleService rules)
    : IFourDayChallengeDomainService
{
    public async ValueTask<FourDayChallengeSnapshot?> StateAsync(AccountId account, DateTimeOffset at, CancellationToken ct)
    {
        var state = await LoadAsync(account, at, ct);
        return state is null ? null : new(state.Progress, at);
    }

    public async ValueTask<FourDayChallengeSnapshot?> SelectAsync(AccountId account, byte id, DateTimeOffset at, CancellationToken ct)
    {
        await events.AcquireWriteAsync(ct);
        var state = await LoadAsync(account, at, ct);
        if (state is null) return null;
        var next = state.Progress;
        if (state.Rule.CanSelect(next, id))
        {
            next = next with { Selected = id };
            await persistence.SaveAsync(state.Season, account, next, ct);
        }
        return new(next, at);
    }

    public async ValueTask<FourDayChallengeSnapshot?> ClaimAsync(AccountId account, CharacterId recipient, byte id,
        DateTimeOffset at, CancellationToken ct)
    {
        await events.AcquireWriteAsync(ct);
        var state = await LoadAsync(account, at, ct);
        if (state is null) return null;
        if (state.Rule.DecideClaim(state.Progress, id) is not { } claim) return new(state.Progress, at);

        await persistence.SaveAsync(state.Season, account, claim.Progress, ct);
        await delivery.DeliverAsync(account, recipient, [claim.Grant],
            "四天一挑战奖励", ct, ItemDeliveryMode.MailOnly);
        return new(claim.Progress, at);
    }

    public async ValueTask<bool> RecordClearAsync(AccountId account, Guid runId, int dungeonId, int level, DateTimeOffset at, CancellationToken ct)
    {
        var state = await LoadAsync(account, at, ct);
        if (state is null || state.Rule.Advance(state.Progress, FourDayChallengeKind.RecommendedClears, 1) is not { } next) return false;
        if (runId == Guid.Empty || !await rules.IsRecommendedAsync(dungeonId, level, ct)
            || !await persistence.TryCountClearAsync(FourDayChallengeEvent.Definition.EventId, state.Season, account, runId, ct)) return false;
        await persistence.SaveAsync(state.Season, account, next, ct);
        return true;
    }

    public async ValueTask RecordExperienceAsync(AccountId account, uint earned, DateTimeOffset at, CancellationToken ct)
    {
        if (earned == 0) return;
        var state = await LoadAsync(account, at, ct);
        if (state is not null && state.Rule.Advance(state.Progress, FourDayChallengeKind.EarnedExperience, earned) is { } next)
            await persistence.SaveAsync(state.Season, account, next, ct);
    }

    private async ValueTask<ActiveState?> LoadAsync(AccountId account, DateTimeOffset at, CancellationToken ct)
    {
        if (account.Value <= 0) return null;
        var configuration = await events.ConfigurationAsync(FourDayChallengeEvent.Definition.EventId, ct);
        if (configuration is not { State: { } frozen, StartsAt: { } startsAt } || !periods.IsActive(configuration, at)) return null;

        var round = FourDayChallengeRule.RoundAt(startsAt, at);
        var saved = await persistence.ReadAsync(configuration.SeasonId, account, ct);
        if (saved is not null && saved.Round > round) return null;
        var current = saved is not null && saved.Round == round ? saved : new(round, 0, 0, saved?.Claimed ?? 0);
        return new(configuration.SeasonId, current, rules.ReadFrozen(frozen));
    }

    private sealed record ActiveState(string Season, FourDayChallengeProgress Progress, FourDayChallengeRule Rule);
}
