namespace Dfo.Server.Abstractions.Content;

/// <summary>Server-side identity and limits of an action-bearing stackable.</summary>
public sealed record StackableActionDefinition(
    string Action, int MinimumLevel, int MaximumLevel, long ExpiresAtUnixSeconds, bool IsReadable)
{
    public const string AccountEntryAction = "[add account enter limit dungeonincount]";
    public const string DimensionEntryAction = "[add dimension dungeon enter count]";
    public const string PartnerTeleportAction = "[teleport to partner]";
    public const string StoryBookAction = "[story book]";

    public int? StoryBookChapter { get; init; }

    /// <summary>The integer operands after the action name, empty when any operand is not an integer.</summary>
    /// <remarks>Actions the trunk does not interpret are read by their owner, which decides what shape it accepts.</remarks>
    public IReadOnlyList<int> ActionOperands { get; init; } = [];

    public int FatigueRecovery { get; init; }
    public int RandomFatigueDefaultRecovery { get; init; }
    public IReadOnlyList<FatigueRecoveryTier> RandomFatigueRecovery { get; init; } = [];
    public int EntryDungeonId { get; init; }
    public int EntryIncrease { get; init; }
    public int GuildDungeonExtensionCost { get; init; }
    public int LevelIncrease { get; init; } = 1;
    public bool BlockedInHardcore { get; init; }
    public IReadOnlyList<int>? ListedQuestClear { get; init; }
}

public readonly record struct FatigueRecoveryTier(int Amount, int Weight);

public interface IStackableActionDefinitionSource
{
    ValueTask<StackableActionDefinition?> GetAsync(int itemId, CancellationToken cancellationToken);
}
