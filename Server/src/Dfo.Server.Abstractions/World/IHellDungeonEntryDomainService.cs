using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Abstractions.World;

public enum DungeonEntryKind { Normal, ManualHell, RandomHell }

/// <summary>Business facts for one entry, independent of packet/connection identities.</summary>
public sealed record DungeonEntryContext(
    int DungeonId, DungeonEntryFacts Facts, byte RequestMode, byte PracticeMode,
    IReadOnlyList<DungeonRunParticipant> Participants, int? MirrorQuestId = null)
{
    public bool IsRaidChannel { get; init; }
}

public interface IDungeonEntryDecisionDomainService
{
    DungeonEntryKind ResolveEntryKind(DungeonEntryContext context);
}

public sealed record HellTicketAlternative(int ItemId, int Count);
public sealed record HellActorGroup(int Index, byte Difficulty, IReadOnlyList<DungeonRoomActor> Actors);
public sealed record HellGroupCandidate(int GroupIndex, int Weight, ushort Order);
public sealed record HellRoomDefinition(int MapId, MazeCell Cell, IReadOnlyList<HellGroupCandidate> Groups);
public sealed record HellDungeonDefinition(
    bool Enabled, IReadOnlyList<int> RequiredQuestIds,
    IReadOnlyList<HellTicketAlternative> FreePasses, IReadOnlyList<int> TicketIds,
    IReadOnlyDictionary<int, HellRoomDefinition> Rooms);
public sealed record HellDifficultyWeight(byte Difficulty, int Weight)
{
    public int RewardRollCount { get; init; }
}
public sealed record HellPartyDefinition(
    IReadOnlyList<HellDifficultyWeight> ManualDifficulties,
    IReadOnlyList<HellActorGroup> Groups);

public interface IHellDungeonDefinitionSource
{
    ValueTask<HellDungeonDefinition?> GetAsync(int dungeonId, CancellationToken cancellationToken);
    ValueTask<HellPartyDefinition> GetPartyAsync(CancellationToken cancellationToken);
}

public sealed record HellEntryActor(ushort Order, int GroupIndex, DungeonRoomActor Actor);
/// <summary>Chosen once at entry and retained by the shared run through its layout.</summary>
public sealed record HellEntryPlan(byte Difficulty, MazeCell Cell, int MapId, IReadOnlyList<HellEntryActor> Actors)
{
    /// <summary>The offer the party entered under, kept so its source can recognise the run at settlement.</summary>
    public HellEntryOffer? Offer { get; init; }
}

/// <summary>
/// A manual hell entry offer: one more ticket the party may pay with, listed after the free passes, and whether the
/// party pays half the invitations (rounded up).
/// </summary>
public sealed record HellEntryOffer(HellTicketAlternative Alternative, bool HalvesInvitations);

/// <summary>Offers terms on a manual hell entry; the first source that answers sets them.</summary>
public interface IHellEntryOfferSource
{
    ValueTask<HellEntryOffer?> OfferAsync(IReadOnlyList<DungeonRunParticipant> party, DateTimeOffset at, CancellationToken ct);
}

public interface IHellDungeonEntryRuleService
{
    ValueTask<HellDungeonDefinition?> GetRulesAsync(int dungeonId, CancellationToken cancellationToken);
    bool CanConsiderRandomEntry(int dungeonId, byte requestMode, byte practiceMode, int participantCount);
    int RandomEntryChance(decimal interest);
    ValueTask<HellDungeonDefinition?> RollRandomEntryAsync(int dungeonId, DungeonDefinition? definition,
        int chance, int seed, CancellationToken cancellationToken);
    ValueTask<HellEntryPlan?> PrepareAsync(HellDungeonDefinition rules, DungeonLayout layout,
        int seed, CancellationToken cancellationToken);
    IReadOnlyList<HellTicketAlternative> TicketAlternatives(HellDungeonDefinition rules, byte minimumLevel,
        HellEntryOffer? offer);
}

public interface IHellDungeonEntryDomainService
{
    ValueTask<DungeonEntryAttempt> EnterManualAsync(DungeonEntryContext context, CancellationToken cancellationToken);
    ValueTask<DungeonEntryAttempt> EnterRandomAsync(DungeonEntryContext context, CancellationToken cancellationToken);
}

public sealed record DungeonEntryInventoryChange(
    CharacterId CharacterId, BusinessSlot Slot, InventoryItemCoreState? Remaining);
