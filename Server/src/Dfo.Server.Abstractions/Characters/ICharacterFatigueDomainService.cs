using Dfo.Server.Abstractions.Benefits;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.Characters;

/// <summary>The daily allowance, usage and remaining points of one character.</summary>
public readonly record struct CharacterFatigueBalance(ushort Total, ushort Used)
{
    public int ConsumedToday { get; init; }
    /// <summary>The client's burn field (<c>0x0024 +8</c>); null while no activity drives it.</summary>
    public ushort? NativeBurnProgress { get; init; }
    public ushort Remaining => Used >= Total ? (ushort)0 : (ushort)(Total - Used);
}

public readonly record struct CharacterFatigueCharge(CharacterId Character, ushort Points, bool RequireFullCharge = false)
{
    /// <summary>Spent by an ordinary, non-practice dungeon run that consumes fatigue.</summary>
    public bool InOrdinaryDungeon { get; init; }
}

/// <summary>
/// An activity's share in fatigue spending, inside the spending transaction. At most one participant drives the
/// client's burn field.
/// </summary>
public interface IFatigueSpendParticipant
{
    /// <summary>Points to give back from a debit that already happened; the participant records its own progress.</summary>
    ValueTask<int> RestoreAsync(CharacterFatigueCharge charge, int spent, DateTimeOffset at, CancellationToken ct);
    ValueTask<ushort?> ReadBurnProgressAsync(CharacterId character, DateTimeOffset at, CancellationToken ct);
}

public sealed record FatigueCostMultiplier(decimal Factor, bool RequireFullCharge = false) : IGameplayBenefitEffect;

/// <summary>Character fatigue; total is configured base plus the account entitlement bonus.</summary>
/// <remarks>Mutations require a domain transaction. Refund restores balance without reducing cumulative daily spending.</remarks>
public interface ICharacterFatigueDomainService
{
    async ValueTask<bool> CanEnterDungeonAsync(CharacterId characterId, CancellationToken token) =>
        (await BalanceOfAsync(characterId, token).ConfigureAwait(false)).Remaining > 0;
    ValueTask<CharacterFatigueBalance> BalanceAtAsync(CharacterId characterId, DateTimeOffset at, CancellationToken token) =>
        ValueTask.FromException<CharacterFatigueBalance>(new NotSupportedException("Explicit-time fatigue read is unavailable."));
    /// <summary>
    /// Fatigue spent on the game day <paramref name="day"/> (named as <c>IDailyResetRuleService.PeriodDay</c> names it);
    /// 0 when the last recorded spending belongs to another day, since only the latest day is kept.
    /// </summary>
    ValueTask<int> ConsumedOnAsync(CharacterId characterId, DateOnly day, CancellationToken token) =>
        ValueTask.FromException<int>(new NotSupportedException("Per-day fatigue read is unavailable."));
    ValueTask<CharacterFatigueBalance> BalanceOfAsync(CharacterId characterId, CancellationToken cancellationToken);
    ValueTask SpendAsync(CharacterId characterId, ushort points, CancellationToken cancellationToken);
    /// <summary>A batch shares one effective consumption decision; each ledger keeps its existing write semantics.</summary>
    async ValueTask SpendBatchAsync(IReadOnlyList<CharacterId> characters, ushort points, CancellationToken cancellationToken)
    {
        foreach (var character in characters)
            await SpendAsync(character, points, cancellationToken).ConfigureAwait(false);
    }
    /// <summary>Applies the prepared amounts, rejecting a required full charge if the balance no longer covers it.</summary>
    async ValueTask SpendBatchAsync(IReadOnlyList<CharacterFatigueCharge> charges, CancellationToken cancellationToken)
    {
        foreach (var charge in charges)
        {
            if (charge.RequireFullCharge &&
                (await BalanceOfAsync(charge.Character, cancellationToken).ConfigureAwait(false)).Remaining < charge.Points)
                throw new InvalidOperationException("Fatigue balance no longer covers the prepared charge.");
            await SpendAsync(charge.Character, charge.Points, cancellationToken).ConfigureAwait(false);
        }
    }
    ValueTask RefundAsync(CharacterId characterId, ushort points, CancellationToken cancellationToken);
}
