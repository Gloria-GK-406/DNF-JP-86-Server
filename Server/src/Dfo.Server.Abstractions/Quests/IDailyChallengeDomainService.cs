using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Quests;

public interface IDailyChallengeDomainService
{
    ValueTask<bool> PrepareAsync(CharacterId character, byte level, DateTimeOffset at, CancellationToken ct);
    ValueTask<bool> IsCurrentAsync(CharacterId character, long period, CancellationToken ct);
    ValueTask<int?> RemainingAsync(CharacterId character, int quest, CancellationToken ct);
    ValueTask<bool> AdvanceReportedClearAsync(AccountId account, CharacterId character, int quest, DungeonRunState run,
        CancellationToken ct);
    ValueTask<bool> CanClaimEntryAsync(CharacterId character, int quest, bool checksHoldings, DateTimeOffset at, CancellationToken ct);
    ValueTask<ItemDeliveryReceipt?> ClaimGroupAsync(AccountId account, CharacterId character, uint index, DateTimeOffset at, CancellationToken ct);
}

public sealed record DailyChallengeChanged(CharacterId Character, long Period, Guid? DungeonClear) : IDomainEvent
{
    public bool QuestVisibilityChanged { get; init; }
}

public sealed record DailyChallengeDungeonSettled(CharacterId Character, Guid RunId, int DungeonId, int Difficulty,
    DateTimeOffset ClearedAt, int ElapsedSeconds, int PartySize, int Score, bool UsedReviveCoin, bool AllRoomsCleared)
    : IDomainEvent
{
    public bool HellPartyDefeated { get; init; }
}

public sealed record EquipmentDisjointedAtMachine(CharacterId Character) : IDomainEvent;
public sealed record ColorlessSkillCostPaid(CharacterId Character) : IDomainEvent;
public sealed record FirstAwakeningUsed(CharacterId Character) : IDomainEvent;

public interface IAwakeningChallengeDomainService
{
    bool CanOffer(CharacterCareer career);
    void RecordPaidCubes(SelectedSessionIdentity session, long ordinal, MaterialDebit debit);
    bool HasPayment(SelectedSessionIdentity session, long castOrdinal);
    ValueTask<bool> RecordCastAsync(SelectedSessionIdentity session, long castOrdinal, int skillId, CancellationToken ct);
}

public sealed record DailyChallengeViewChanged(CharacterId Character, long Period, Guid? DungeonClear)
    : INotification<DailyChallengeViewChanged>
{
    public bool QuestVisibilityChanged { get; init; }
}
