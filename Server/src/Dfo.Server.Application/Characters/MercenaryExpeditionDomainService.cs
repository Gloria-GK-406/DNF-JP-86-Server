using Dfo.Server.Abstractions.Administration;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Administration;
using Dfo.Server.Data.Characters;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Application.Characters;

internal sealed class MercenaryExpeditionDomainService(ICharacterTable rosterTable, ICharacterDomainService characters,
    IMercenaryExpeditionDomainStore store, MercenaryExpeditionRuleService rules, IGmMailRuleService mailRules,
    IItemDeliveryDomainService delivery, TimeProvider clock, ILogger<MercenaryExpeditionDomainService> logger)
    : IMercenaryExpeditionDomainService
{
    public async ValueTask<IReadOnlyList<MercenaryRosterEntry>> ReadAsync(AccountId account, CancellationToken ct)
    {
        var minimum = rules.MinimumLevel;
        if (minimum == int.MaxValue)
            return [];
        var roster = await rosterTable.ReadSummariesByAccountAsync(account, ct).ConfigureAwait(false);
        var assignments = (await store.ReadAsync(account, ct).ConfigureAwait(false)).ToDictionary(x => x.CharacterId);
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        var entries = new List<MercenaryRosterEntry>(Math.Min(roster.Count, byte.MaxValue));
        foreach (var row in roster)
        {
            if (assignments.TryGetValue(row.CharacterId, out var current))
                entries.Add(new(row.CharacterId, row.Name, current.EndsAt > now ? (byte)1 : (byte)2,
                    checked((int)Math.Clamp(current.EndsAt - now, 0, int.MaxValue)), current.Area, current.Period));
            else if (await characters.Get(new(row.CharacterId)).ProgressAsync(ct).ConfigureAwait(false)
                is { Level: var level } && level >= minimum)
                entries.Add(new(row.CharacterId, row.Name, 0, 0, 0, byte.MaxValue));

            if (entries.Count == byte.MaxValue)
                break;
        }
        return entries;
    }

    public async ValueTask<bool> DispatchAsync(AccountId account, CharacterId character, byte area, byte period,
        CancellationToken ct)
    {
        if (rules.ResolveDispatch(area, period) is not { } duration)
            return false;

        if (await rosterTable.FindOwnerAsync(character, ct).ConfigureAwait(false) != account
            || await characters.Get(character).ProgressAsync(ct).ConfigureAwait(false) is not { } progress
            || progress.Level < duration.MinimumLevel)
            return false;

        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        return await store.TryInsertAsync(account, new(character.Value, progress.Level, area, period,
            now, now + (long)duration.Hours * duration.BaseSeconds, duration.BaseSeconds, duration.Multiplier), ct)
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

        var (gold, item) = rules.CalculateReward(assignment, nowSeconds);
        if (gold == 0 && item is null)
            return new(2, 0, false);

        var input = new GmMailInput(string.Empty, "已获得佣兵出战奖励。", [recipient.Value],
            item is { } itemId ? [new(itemId, 1)] : [], gold);
        IReadOnlyList<GmMailPreparedItem> grants;
        try
        {
            grants = await mailRules.PrepareItemsAsync(input, now, ct).ConfigureAwait(false);
        }
        catch (GmMailException error) when (item is not null && error.Reason == GmMailRefusal.Invalid)
        {
            // A regional/removed item definition must not strand the expedition's gold.
            logger.LogWarning("Mercenary area {Area} reward item {ItemId} cannot be mailed: {Reason}",
                assignment.Area, item, error.Message);
            item = null;
            grants = [];
        }
        if (gold > 0 || item is not null)
            await delivery.GrantByMailAsync(account, recipient,
                grants.Select(grant => new ItemDeliveryGrant(grant.Requested.ItemId, grant.Requested.Count, grant.Snapshot)).ToArray(),
                input.Title, ct, new() { MailBody = input.Body, MailGold = gold, MailExpiresAt = now.AddDays(30) })
                .ConfigureAwait(false);
        return new(2, item ?? 0, gold > 0 || item is not null);
    }
}
