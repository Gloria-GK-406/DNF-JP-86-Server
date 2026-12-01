using System.Collections.Immutable;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.World;

internal sealed class DimensionDungeonDomainService(IDimensionDungeonRuleService rules, IDungeonStructureRuleService layouts,
    IDungeonVisitDomainService visits, IUsageQuotaDomainService quotas, IDungeonAdmissionDomainService admission,
    IDailyResetRuleService daily, TimeProvider clock, IEventService events) : IDimensionDungeonDomainService
{
    public ValueTask<DimensionQuotaSnapshot> ReadQuotaAsync(CharacterId character, CancellationToken ct) =>
        ReadQuotaAtAsync(character, clock.GetUtcNow(), ct);

    public async ValueTask<DimensionQuotaSnapshot> ReadQuotaAtAsync(CharacterId character, DateTimeOffset at, CancellationToken ct)
    {
        var period = daily.PeriodDay(at);
        var row = await quotas.ReadAsync(character, UsageQuotaKey.Dimension(period), ct).ConfigureAwait(false);
        var bonus = await ReadBonusAsync(character, period, ct).ConfigureAwait(false);
        return rules.Snapshot(period, row?.UsedCount ?? 0, bonus?.UsedCount ?? 0);
    }

    private ValueTask<UsageQuotaValue?> ReadBonusAsync(CharacterId character, DateOnly period, CancellationToken ct) =>
        quotas.ReadAsync(character, UsageQuotaKey.DimensionBonus(period), ct);

    public async ValueTask<bool> TryAddEntriesAsync(CharacterId character, int count, DateTimeOffset at, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        var period = daily.PeriodDay(at);
        var expected = await ReadBonusAsync(character, period, ct).ConfigureAwait(false);
        var initial = rules.Snapshot(period, 0);
        var bonus = (long)(expected?.UsedCount ?? 0) + count;
        if (initial.Remaining + (long)initial.ExtraRemaining + bonus > int.MaxValue) return false;
        await events.DirectAsync(new DimensionBonusRecorded(character, period, expected, (int)bonus), ct).ConfigureAwait(false);
        return true;
    }

    public async ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct)
    {
        if (!rules.IsDimension(context.DungeonId))
            return await visits.TryEnterPartyAsync(context.Participants, context.DungeonId,
                context.Facts with { IsPractice = context.PracticeMode != 0 }, ct).ConfigureAwait(false);
        if (context.RequestMode != 0 || context.PracticeMode != 0 || context.Participants.Count is < 1 or > 4)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);
        var period = daily.PeriodDay(clock.GetUtcNow());
        var initial = rules.Snapshot(period, 0);
        var maximums = ImmutableDictionary.CreateBuilder<CharacterId, int>();
        foreach (var character in context.Participants.Select(member => member.CharacterId).Distinct())
        {
            var bonus = await ReadBonusAsync(character, period, ct).ConfigureAwait(false);
            var allowance = rules.Snapshot(period, 0, bonus?.UsedCount ?? 0);
            maximums.Add(character, checked(allowance.Remaining + allowance.ExtraRemaining));
        }

        return await admission.ExecuteAsync(context, new()
        {
            Quota = new(UsageQuotaFamily.DimensionDungeon, period, checked(initial.Remaining + initial.ExtraRemaining))
                { ParticipantMaximums = maximums.ToImmutable() },
        }, async (receipt, token) =>
        {
            var ordinary = receipt.Permits.Where(member => member.Costs.OfType<DungeonQuotaAdmissionCost>()
                    .Single().Used <= initial.Remaining)
                .Select(member => member.Participant.CharacterId).ToImmutableHashSet();
            return await visits.ResolveAndEnterAsync(layouts, context.Participants, context.DungeonId, context.Facts, receipt,
                layout => layout with { Mode = new DungeonRunMode.Dimension(ordinary) }, token).ConfigureAwait(false);
        }, ct).ConfigureAwait(false);
    }
}
