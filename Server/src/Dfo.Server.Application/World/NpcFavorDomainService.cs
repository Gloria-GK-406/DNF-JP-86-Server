using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed class NpcFavorDomainService(ISelectedSessionDomainService sessions, ITownAreaDomainService town,
    ICharacterDomainService characters, IBusinessInventorySlotDomainService slots, IMaterialConsumptionDomainService materials,
    NpcFavorRuleService rules, ICharacterNpcFavorTable states, IDailyResetRuleService dailyReset, TimeProvider clock)
    : INpcFavorDomainService
{
    public async ValueTask<NpcGiftResult> GiveAsync(SelectedSessionIdentity session, int npcId, BusinessSlot source, CancellationToken ct)
    {
        if (!sessions.IsInWorld(session) || town.Find(session.CharacterId) is not { } member || member.Session != session
            || source.Space != BusinessInventorySpace.SharedMaterial)
            return new(NpcGiftRefusal.Ineligible);

        var bound = slots.Find(session.CharacterId, source);
        var item = bound is null ? null : await bound.Container.GetAsync(bound.Slot.Index, ct).ConfigureAwait(false);
        var now = clock.GetUtcNow();
        if (item is not { IsPile: true } || item.Snapshot.EquipmentLockId != 0 || item.Snapshot.SortLockFlag != 0
            || item.Snapshot.Lifetime.IsExpired(now))
            return new(NpcGiftRefusal.ItemUnavailable);

        var character = await characters.Get(session.CharacterId).ProgressAsync(ct).ConfigureAwait(false);
        var rule = character is null ? null
            : await rules.FindGiftAsync(member.Area, npcId, character.Level, item.ItemId, ct).ConfigureAwait(false);
        if (rule is null) return new(NpcGiftRefusal.Ineligible);

        var period = dailyReset.PeriodStart(now).UtcTicks;
        var previous = await states.ReadAsync(session.CharacterId, npcId, ct).ConfigureAwait(false);
        var points = previous?.Points ?? 0;
        var used = GiftsUsedInPeriod(previous, period);
        if (used >= rule.DailyLimit) return new(NpcGiftRefusal.DailyLimit);
        if (points >= rule.MaximumPoints) return new(NpcGiftRefusal.PointCap);

        var debit = await materials.ConsumeAsync(session, [new(source, item.ItemId, rule.ItemCount)], ct).ConfigureAwait(false);
        if (!debit.Success) return new(NpcGiftRefusal.ItemUnavailable);

        var increase = rule.RollIncrease(points, Random.Shared.Next());
        var next = new CharacterNpcFavorState(points + increase, (byte)(used + 1), period);
        await states.SaveAsync(session.CharacterId, npcId, next, ct).ConfigureAwait(false);
        return new(NpcGiftRefusal.None, next.Points, increase, next.GiftsUsed, debit.Debits.Single().Remaining);
    }

    public async ValueTask<bool> DyeAsync(SelectedSessionIdentity session, int npcId, IReadOnlyList<NpcDyeColor> colors,
        CancellationToken ct)
    {
        if (!sessions.IsInWorld(session) || town.Find(session.CharacterId) is not { } member || member.Session != session)
            return false;

        var character = await characters.Get(session.CharacterId).ProgressAsync(ct).ConfigureAwait(false);
        var state = await states.ReadAsync(session.CharacterId, npcId, ct).ConfigureAwait(false);
        if (character is null || state is null
            || !await rules.CanDyeAsync(member.Area, npcId, character.Level, state.Points, colors, ct).ConfigureAwait(false))
            return false;

        await states.SaveDyeAsync(session.CharacterId, npcId, colors, ct).ConfigureAwait(false);
        return true;
    }

    public async ValueTask<IReadOnlyList<NpcFavorSnapshotEntry>> GetSnapshotAsync(
        CharacterId character, DateTimeOffset at, CancellationToken ct)
    {
        var period = dailyReset.PeriodStart(at).UtcTicks;
        var records = await states.ReadAllAsync(character, ct).ConfigureAwait(false);
        var snapshot = new List<NpcFavorSnapshotEntry>(records.Count);
        foreach (var record in records)
        {
            var cap = rules.PointCap(record.NpcId);
            if (cap > 0)
                snapshot.Add(new(record.NpcId, Math.Min(record.State.Points, cap), GiftsUsedInPeriod(record.State, period))
                {
                    Colors = record.Colors,
                });
        }
        return snapshot;
    }

    private static byte GiftsUsedInPeriod(CharacterNpcFavorState? state, long period) =>
        state?.PeriodStartUtcTicks == period ? state.GiftsUsed : (byte)0;
}
