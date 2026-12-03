using System.Numerics;
using System.Text.Json;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.Events;

internal sealed class FourDayChallengeDomainService(IEventPersistence events, IEventPeriodRuleService periods,
    IFourDayChallengePersistence persistence, IItemDeliveryDomainService delivery, FourDayChallengeRuleService rules)
    : IFourDayChallengeDomainService
{
    private const uint OrdinaryRewardMask = 0x7F;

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
        if (id is >= 1 and <= 7 && next.Selected == 0 && (next.Claimed & Bit(id)) == 0)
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
        var next = state.Progress;
        if (id is < 1 or > 11 || (next.Claimed & Bit(id)) != 0) return new(next, at);

        var reward = state.Rewards[id - 1];
        var eligible = reward.Kind == FourDayChallengeKind.Cumulative
            ? BitOperations.PopCount(next.Claimed & OrdinaryRewardMask) >= reward.Required
            : next.Selected == id && next.Progress >= reward.Required;
        if (!eligible) return new(next, at);

        next = next with { Claimed = next.Claimed | Bit(id) };
        await persistence.SaveAsync(state.Season, account, next, ct);
        await delivery.DeliverAsync(account, recipient, [new ItemDeliveryGrant(reward.ItemId, reward.Count)],
            "四天一挑战奖励", ct, ItemDeliveryMode.MailOnly);
        return new(next, at);
    }

    public async ValueTask<bool> RecordClearAsync(AccountId account, Guid runId, int dungeonId, int level, DateTimeOffset at, CancellationToken ct)
    {
        var state = await LoadAsync(account, at, ct);
        if (state is null || !CanAdvance(state, FourDayChallengeKind.RecommendedClears)) return false;
        if (runId == Guid.Empty || !await rules.IsRecommendedAsync(dungeonId, level, ct)
            || !await persistence.TryCountClearAsync(FourDayChallengeEvent.Definition.EventId, state.Season, account, runId, ct)) return false;
        await AdvanceAsync(state, account, 1, ct);
        return true;
    }

    public async ValueTask RecordExperienceAsync(AccountId account, uint earned, DateTimeOffset at, CancellationToken ct)
    {
        if (earned == 0) return;
        var state = await LoadAsync(account, at, ct);
        if (state is not null && CanAdvance(state, FourDayChallengeKind.EarnedExperience))
            await AdvanceAsync(state, account, earned, ct);
    }

    private ValueTask AdvanceAsync(ActiveState state, AccountId account, uint amount, CancellationToken ct)
    {
        var required = state.Rewards[state.Progress.Selected - 1].Required;
        var progress = (int)Math.Min((long)state.Progress.Progress + amount, required);
        return persistence.SaveAsync(state.Season, account, state.Progress with { Progress = progress }, ct);
    }

    private static bool CanAdvance(ActiveState state, FourDayChallengeKind kind) =>
        state.Progress.Selected is > 0 and var id && state.Rewards[id - 1] is { } reward
        && reward.Kind == kind && state.Progress.Progress < reward.Required && (state.Progress.Claimed & Bit(id)) == 0;

    private async ValueTask<ActiveState?> LoadAsync(AccountId account, DateTimeOffset at, CancellationToken ct)
    {
        if (account.Value <= 0) return null;
        var configuration = await events.ConfigurationAsync(FourDayChallengeEvent.Definition.EventId, ct);
        if (configuration is not { State: { } frozen, StartsAt: { } startsAt } || !periods.IsActive(configuration, at)) return null;

        var round = (int)((at - startsAt).Ticks / TimeSpan.FromDays(FourDayChallengeEvent.RoundDays).Ticks);
        var saved = await persistence.ReadAsync(configuration.SeasonId, account, ct);
        if (saved is not null && saved.Round > round) return null;
        var current = saved is not null && saved.Round == round ? saved : new(round, 0, 0, saved?.Claimed ?? 0);
        var rewards = frozen.Deserialize<FourDayChallengeReward[]>() ?? throw new InvalidDataException("Missing frozen challenge rules.");
        return new(configuration.SeasonId, current, rewards);
    }

    private static uint Bit(byte id) => 1u << (id - 1);

    private sealed record ActiveState(string Season, FourDayChallengeProgress Progress, FourDayChallengeReward[] Rewards);
}
