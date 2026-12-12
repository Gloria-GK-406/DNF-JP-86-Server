using System.Text.Json.Serialization;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.World;

/// <summary>
/// One character's settled dungeon clear, recorded once in the settlement transaction. Observers handle it after
/// commit in their own transaction and use <see cref="RunId"/> to record each run at most once.
/// </summary>
/// <param name="SettledAt">When the settlement was paid; time-boxed observers judge their open period at this instant.</param>
public sealed record DungeonClearSettled(AccountId Account, CharacterId Character, DungeonRunId RunId, int DungeonId,
    DungeonDifficulty Difficulty, DungeonRunKind Kind, int SettlementLevel, DateTimeOffset SettledAt) : IDomainEvent
{
    /// <summary>The run's clear was verified and is still open for settlement.</summary>
    public bool ClearOpen { get; init; }
    /// <summary>When the party's clear was verified, or null when the run recorded none.</summary>
    public DateTimeOffset? ClearedAt { get; init; }
    public bool IsPractice { get; init; }
    public bool ConsumesFatigue { get; init; }
    /// <summary>The character, under this account, is one of the verified clear's participants.</summary>
    public bool Participated { get; init; }
    /// <summary>The settlement awarded experience; false only when the character had nothing to award to.</summary>
    public bool Awarded { get; init; }
    public int PartySize { get; init; }
    public int ElapsedSeconds { get; init; }
    public int ClientRankPoint { get; init; }
    public bool UsedReviveCoin { get; init; }
    public bool AllRoomsCleared { get; init; }
    public bool HellPartyDefeated { get; init; }

    /// <summary>The shared base rule: a verified, non-practice ordinary dungeon clear.</summary>
    [JsonIgnore]
    public bool IsOrdinaryClear => ClearOpen && !IsPractice && Kind == DungeonRunKind.Ordinary;
}

/// <summary>
/// An item a feature hands out on the clear result screen. Runs inside the settlement transaction, after the
/// experience award, in ascending <see cref="Order"/>; a failure rolls the whole settlement back.
/// </summary>
public interface IDungeonClearRewardContribution
{
    int Order { get; }

    /// <summary>The delivered reward, or null when this clear earns none.</summary>
    ValueTask<ItemDeliveryReceipt?> AwardAsync(DungeonRunState run, SelectedSessionIdentity session, int settlementLevel,
        DateTimeOffset settledAt, CancellationToken ct);
}
