using Dfo.Server.Abstractions.Administration;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Application.Administration;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Administration;
using Dfo.Server.Data.Characters;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Application.Characters;

internal sealed class MercenaryExpeditionDomainService(ICharacterTable characters,
    IMercenaryExpeditionDomainStore store, IMercenaryExpeditionContentSource source, IGmMailRuleService mailRules,
    OfficialMailDelivery mail, TimeProvider clock, ILogger<MercenaryExpeditionDomainService> logger)
    : IMercenaryExpeditionDomainService
{
    public async ValueTask<IReadOnlyList<MercenaryRosterEntry>> ReadAsync(AccountId account, CancellationToken ct)
    {
        var minimum = source.Read().MinimumLevel;
        if (minimum == int.MaxValue)
            return [];
        var roster = await characters.ReadSummariesByAccountAsync(account, ct).ConfigureAwait(false);
        var assignments = (await store.ReadAsync(account, ct).ConfigureAwait(false)).ToDictionary(x => x.CharacterId);
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        return roster.Where(row => row.Level >= minimum || assignments.ContainsKey(row.CharacterId))
            .Take(byte.MaxValue)
            .Select(row => assignments.TryGetValue(row.CharacterId, out var current)
                ? new MercenaryRosterEntry(row.CharacterId, row.Name, current.EndsAt > now ? (byte)1 : (byte)2,
                    checked((int)Math.Clamp(current.EndsAt - now, 0, int.MaxValue)), current.Area, current.Period)
                : new MercenaryRosterEntry(row.CharacterId, row.Name, 0, 0, 0, byte.MaxValue))
            .ToArray();
    }

    public async ValueTask<bool> DispatchAsync(AccountId account, CharacterId character, byte area, byte period,
        CancellationToken ct)
    {
        var rules = source.Read();
        if (area >= rules.Areas.Count || period >= rules.Periods.Count
            || rules.Areas[area] is not { Visible: true, Map: > 0 } destination)
            return false;

        var roster = await characters.ReadByAccountAsync(account, ct).ConfigureAwait(false);
        if (roster.FirstOrDefault(row => row.CharacterId == character.Value) is not { } member
            || member.Level < Math.Max(rules.MinimumLevel, destination.MinimumLevel))
            return false;

        var duration = rules.Periods[period];
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        return await store.TryInsertAsync(account, new(character.Value, member.Level, area, period,
            now, now + (long)duration.Hours * rules.BaseSeconds, rules.BaseSeconds, duration.Multiplier), ct)
            .ConfigureAwait(false);
    }

    // The command's one SQLite work unit owns removal, attachments, mail and MailCreated together.
    // A failed delivery rolls back the removal. A committed retry can no longer find the assignment.
    public async ValueTask<MercenarySettlement?> SettleAsync(AccountId account, CharacterId recipient,
        CharacterId character, bool claim, CancellationToken ct)
    {
        var assignments = await store.ReadAsync(account, ct).ConfigureAwait(false);
        var assignment = assignments.FirstOrDefault(value => value.CharacterId == character.Value);
        var now = clock.GetUtcNow();
        var nowSeconds = now.ToUnixTimeSeconds();
        if (assignment is null || (claim && nowSeconds < assignment.EndsAt)
            || !await store.TryRemoveAsync(account, assignment, ct).ConfigureAwait(false))
            return null;

        var completed = (int)(Math.Clamp(nowSeconds - assignment.StartedAt, 0,
            assignment.EndsAt - assignment.StartedAt) / assignment.BaseSeconds);
        if (completed == 0)
            return new(2, 0, false);

        var rules = source.Read();
        var level = rules.LevelRewards.Last(reward => reward.MinimumLevel <= assignment.Level);
        var gold = checked((int)Math.Floor(level.GoldPerHour * assignment.Multiplier * completed + 0.01));
        var item = assignment.Area < rules.Areas.Count
            && Random.Shared.Next(10_000) < level.ItemChancePerHour * assignment.Multiplier * completed
            ? Pick(Pick(rules.Areas[assignment.Area].Rewards, group => group.Weight)?.Items ?? [], value => value.Weight)
            : null;

        var input = new GmMailInput(string.Empty, "已获得佣兵出战奖励。", [recipient.Value],
            item is null ? [] : [new(item.ItemId, 1)], gold);
        IReadOnlyList<GmMailPreparedItem> grants;
        try
        {
            grants = await mailRules.PrepareItemsAsync(input, now, ct).ConfigureAwait(false);
        }
        catch (GmMailException error) when (item is not null && error.Reason == GmMailRefusal.Invalid)
        {
            // A regional/removed item definition must not strand the expedition's gold.
            logger.LogWarning("Mercenary area {Area} reward item {ItemId} cannot be mailed: {Reason}",
                assignment.Area, item.ItemId, error.Message);
            item = null;
            grants = [];
        }
        if (gold > 0 || item is not null)
            await mail.DeliverAsync(recipient, input.Title, input.Body, grants, gold, now + OfficialMailDelivery.Lifetime, ct)
                .ConfigureAwait(false);
        return new(2, item?.ItemId ?? 0, gold > 0 || item is not null);
    }

    private static T? Pick<T>(IReadOnlyList<T> values, Func<T, int> weight) where T : class
    {
        var total = values.Sum(value => (long)Math.Max(0, weight(value)));
        if (total == 0)
            return null;

        var roll = Random.Shared.NextInt64(total);
        foreach (var value in values)
        {
            roll -= Math.Max(0, weight(value));
            if (roll < 0)
                return value;
        }
        return null;
    }
}
