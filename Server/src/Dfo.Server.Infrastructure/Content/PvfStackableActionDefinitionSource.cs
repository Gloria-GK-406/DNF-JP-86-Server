using Dfo.Pvf.Tokens;
using Dfo.Pvf.Schema;
using System.Globalization;
using Dfo.Pvf;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Data.Guilds;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfStackableActionDefinitionSource(PvfArchiveProvider provider)
    : IStackableActionDefinitionSource, Dfo.Server.Abstractions.Content.IContentWarmup
{
    private static class Fields
    {
        internal static readonly PvfField<IReadOnlyList<PvfToken>> ActionTypeField = PvfField.Tokens("[action type]", optional: true);
        internal static readonly PvfField<IReadOnlyList<int>> RandomFatigueDataField = PvfField.Int32List("[int data]", optional: true);
        internal static readonly PvfField<int> MinimumLevelField = PvfField.Int32("[minimum level]", optional: true);
        internal static readonly PvfField<int> MaximumLevelField = PvfField.Int32("[maximum level]", optional: true);
        internal static readonly PvfField<IReadOnlyList<PvfToken>> ExpirationDateField = PvfField.Tokens("[expiration date]", optional: true);
        internal static readonly PvfField<int> LevelupRangeField = PvfField.Int32("[levelup range]", optional: true);
        internal static readonly PvfField<IReadOnlyList<string>> ImpossibleContentsField = PvfField.Strings("[impossible contents]", optional: true);
    }

    private readonly Lock gate = new();
    private readonly Dictionary<int, StackableActionDefinition?> cache = [];
    private IReadOnlyDictionary<int, string>? paths;

    public string Name => "stackable-action-index";

    public ValueTask<int> WarmAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            var archive = provider.Archive;
            PathsIndex(archive);
            return ValueTask.FromResult(paths.Count);
        }
    }

    [System.Diagnostics.CodeAnalysis.MemberNotNull(nameof(paths))]
    private void PathsIndex(Dfo.Pvf.PvfArchive archive)
    {
        paths ??= PvfListFile.Paths(archive, "stackable/stackable.lst", prefix: "stackable/");
    }

    public ValueTask<StackableActionDefinition?> GetAsync(int itemId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
        {
            if (cache.TryGetValue(itemId, out var found)) return ValueTask.FromResult(found);
            var archive = provider.Archive;
            PathsIndex(archive);
            found = paths.TryGetValue(itemId, out var path) ? Read(archive, path) : null;
            cache[itemId] = found;
            return ValueTask.FromResult(found);
        }
    }

    private static StackableActionDefinition? Read(PvfArchive archive, string path)
    {
        var reader = archive.OpenScript(path);
        var unreadable = false;
        if (!PvfItemUseRuleDefinitionSource.TryReadFirstString(archive, ref reader,
            Fields.ActionTypeField, out var action, ref unreadable)) return null;
        var actionName = archive.ResolveString(action.Value);
        var document = PvfDocument.Open(archive, path).AtRoot();
        if (actionName == "[add fatigue]")
        {
            var operands = document.Read(Fields.ActionTypeField);
            if (operands.Count != 2 || !operands[0].IsString || operands[1].Kind != PvfTokenKind.Int32)
                unreadable = true;
        }
        var recovery = 0;
        var randomDefaultRecovery = 0;
        IReadOnlyList<FatigueRecoveryTier> randomRecovery = [];
        if (actionName == "[random recovery fatigue]")
        {
            var operands = document.Read(Fields.ActionTypeField);
            if (operands.Count == 1 && document.TryRead(Fields.RandomFatigueDataField, out var data))
                (randomDefaultRecovery, randomRecovery) = ReadRandomFatigueRecovery(data);
            if (randomRecovery.Count == 0) unreadable = true;
        }
        var entryDungeon = 0;
        var entryIncrease = 0;
        if (actionName is "[add enter limit dungeonincount]" or StackableActionDefinition.AccountEntryAction)
        {
            var operands = document.Read(Fields.ActionTypeField);
            if (operands.Count != 3 || !operands[0].IsString || operands[1].Kind != PvfTokenKind.Int32
                || operands[2].Kind != PvfTokenKind.Int32 || operands[1].Value <= 0 || operands[2].Value <= 0) unreadable = true;
            else { entryIncrease = operands[1].Value; entryDungeon = operands[2].Value; }
        }
        if (actionName == StackableActionDefinition.DimensionEntryAction)
        {
            var operands = document.Read(Fields.ActionTypeField);
            if (operands is [_, { Kind: PvfTokenKind.Int32, Value: > 0 } count])
                entryIncrease = count.Value;
            else
                unreadable = true;
        }
        int? storyBookChapter = null;
        if (actionName == StackableActionDefinition.StoryBookAction)
        {
            var operands = document.Read(Fields.ActionTypeField);
            if (operands is [_, { Kind: PvfTokenKind.Int32, Value: > 0 and < 30_000 } chapter])
                storyBookChapter = chapter.Value;
            else
                unreadable = true;
        }
        int? guessNumberDigit = null;
        if (actionName == StackableActionDefinition.GuessNumberAction)
        {
            var operands = document.Read(Fields.ActionTypeField);
            if (operands is [_, { Kind: PvfTokenKind.Int32, Value: >= -1 and <= 9 } digit, { Kind: PvfTokenKind.Int32, Value: 1 }])
                guessNumberDigit = digit.Value;
            else
                unreadable = true;
        }
        int? bingoMaximumNumber = null;
        if (actionName == StackableActionDefinition.BingoAction)
        {
            var operands = document.Read(Fields.ActionTypeField);
            if (operands is [_, { Kind: PvfTokenKind.Int32, Value: > 0 and <= 100 } maximum])
                bingoMaximumNumber = maximum.Value;
            else
                unreadable = true;
        }
        var increase = 1;
        var extensionCost = 0;
        if (actionName == GuildDungeonExtensionTicket.Action)
        {
            var operands = document.Read(Fields.ActionTypeField);
            if (operands.Count != 3 || !operands[0].IsString || operands[1].Kind != PvfTokenKind.Int32
                || operands[2].Kind != PvfTokenKind.Int32 || operands[1].Value <= 0 || operands[2].Value != 1)
                unreadable = true;
            else
                extensionCost = operands[1].Value;
        }
        var blockedInHardcore = false;
        if (actionName == StackableActionDefinition.PartnerTeleportAction)
        {
            var operands = document.Read(Fields.ActionTypeField);
            if (operands is not [_, { Kind: PvfTokenKind.Int32, Value: 1 }])
                unreadable = true;
        }
        IReadOnlyList<int>? listedQuestClear = null;
        if (actionName == "[any quest clear]")
        {
            var operands = document.Read(Fields.ActionTypeField);
            if (operands.Count < 2 || !operands[0].IsString
                || operands.Skip(1).Any(token => token.Kind != PvfTokenKind.Int32 || token.Value is <= 0 or >= 30_000))
                unreadable = true;
            else
                listedQuestClear = operands.Skip(1).Select(token => token.Value).Distinct().ToArray();
        }
        if (actionName == "[level up ticket]")
        {
            var operands = document.Read(Fields.ActionTypeField);
            if (operands.Count != 1 || !operands[0].IsString) unreadable = true;
            if (document.TryRead(Fields.LevelupRangeField, out var range)) increase = range;
            if (increase <= 0) unreadable = true;
            if (document.TryRead(Fields.ImpossibleContentsField, out var restrictions))
            {
                blockedInHardcore = restrictions.Contains("hardcore mode", StringComparer.OrdinalIgnoreCase);
                if (restrictions.Any(x => !x.Equals("hardcore mode", StringComparison.OrdinalIgnoreCase))) unreadable = true;
            }
        }
        if (actionName == "[add fatigue]" && !reader.TryReadInt32(out recovery)) unreadable = true;
        var min = PvfItemUseRuleDefinitionSource.FirstInt32(archive, ref reader,
            Fields.MinimumLevelField, ref unreadable);
        var maximumTag = archive.GetTag(Fields.MaximumLevelField);
        reader.Reset();
        var max = maximumTag.IsResolved && reader.TryMovePast(maximumTag)
            ? PvfItemUseRuleDefinitionSource.FirstInt32(archive, ref reader, Fields.MaximumLevelField, ref unreadable)
            : int.MaxValue;
        long expiry = 0;
        if (document.TryRead(Fields.ExpirationDateField, out var dates))
        {
            if (dates.Count != 1) unreadable = true;
            else
            {
                var token = dates[0];
                if (token.IsString && DateTime.TryParseExact(archive.ResolveString(token.Value),
                    "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                    expiry = new DateTimeOffset(date, TimeZoneInfo.Local.GetUtcOffset(date)).ToUnixTimeSeconds();
                else if (token.Kind != PvfTokenKind.Int32 || token.Value != 0) unreadable = true;
            }
        }
        return new(actionName, min, max, expiry,
            !unreadable && min >= 0 && max >= min
                && (actionName != "[add fatigue]" || recovery is > 0 and <= ushort.MaxValue))
        {
            FatigueRecovery = recovery, RandomFatigueDefaultRecovery = randomDefaultRecovery, RandomFatigueRecovery = randomRecovery,
            LevelIncrease = increase, BlockedInHardcore = blockedInHardcore,
            EntryDungeonId = entryDungeon, EntryIncrease = entryIncrease, ListedQuestClear = listedQuestClear,
            GuildDungeonExtensionCost = extensionCost,
            StoryBookChapter = storyBookChapter,
            GuessNumberDigit = guessNumberDigit,
            BingoMaximumNumber = bingoMaximumNumber,
        };
    }

    private static (int DefaultRecovery, IReadOnlyList<FatigueRecoveryTier> WeightedRecovery)
        ReadRandomFatigueRecovery(IReadOnlyList<int> data)
    {
        // The archive gives [0, default amount] followed by [0, weight, amount] rows.
        if (data.Count < 5 || (data.Count - 2) % 3 != 0 || data[0] != 0 || data[1] is <= 0 or > ushort.MaxValue)
            return (0, []);
        var previousAmount = data[1];
        var tiers = new FatigueRecoveryTier[(data.Count - 2) / 3];
        for (var i = 0; i < tiers.Length; i++)
        {
            var at = 2 + i * 3;
            var weight = data[at + 1];
            var amount = data[at + 2];
            if (data[at] != 0 || weight <= 0 || amount <= previousAmount || amount > ushort.MaxValue)
                return (0, []);
            tiers[i] = new(amount, weight);
            previousAmount = amount;
        }
        return (data[1], tiers);
    }
}
