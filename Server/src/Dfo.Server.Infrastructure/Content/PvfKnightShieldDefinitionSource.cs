using System.Collections.Frozen;
using Dfo.Pvf;
using Dfo.Pvf.Schema;
using Dfo.Server.Abstractions.Content;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfKnightShieldDefinitionSource(PvfArchiveProvider provider) : IKnightShieldDefinitionSource
{
    private const string Path = "etc/character/knight/shieldwindownewdata.etc";
    private static readonly PvfField<int> Item = PvfField.Int32("[item index]", minimum: 1);
    private static readonly PvfField<int> Grow = PvfField.Int32("[grow type]", minimum: 0, maximum: 15);
    private static readonly PvfField<string> Condition = PvfField.String("[get condition]");
    private static readonly PvfField<int> Level = PvfField.Int32("[get shield level]", minimum: 1);
    private static readonly PvfField<int> ClearQuest = PvfField.Int32("[clear quest index]", minimum: 1);

    private readonly Lock gate = new();
    private IReadOnlyDictionary<int, KnightShieldDefinition>? definitions;

    public ValueTask<IReadOnlyDictionary<int, KnightShieldDefinition>> GetAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (gate)
            return ValueTask.FromResult(definitions ??= Read(provider.Archive));
    }

    private static FrozenDictionary<int, KnightShieldDefinition> Read(PvfArchive archive)
    {
        var result = new Dictionary<int, KnightShieldDefinition>();
        var document = PvfDocument.TryOpen(archive, Path);
        if (document is null)
            return result.ToFrozenDictionary();

        Dictionary<string, PvfSection>? block = null;
        foreach (var section in document.Sections)
        {
            if (section.Name == "[shield]")
            {
                if (block is not null) throw new InvalidDataException($"{Path}: unclosed shield block.");
                block = new(StringComparer.Ordinal);
            }
            else if (section.Name == "[/shield]")
            {
                // The A21 script includes an extra closing marker after a complete entry.
                if (block is null) continue;
                var definition = ReadShield(archive, block);
                if (!result.TryAdd(definition.ItemId, definition))
                    throw new InvalidDataException($"{Path}: duplicate shield {definition.ItemId}.");
                block = null;
            }
            else if (block is not null && !block.TryAdd(section.Name, section))
            {
                throw new InvalidDataException($"{Path}: duplicate shield field {section.Name}.");
            }
        }
        if (block is not null) throw new InvalidDataException($"{Path}: unclosed shield block.");
        return result.ToFrozenDictionary();
    }

    private static KnightShieldDefinition ReadShield(PvfArchive archive, Dictionary<string, PvfSection> block)
    {
        var item = Read(Item);
        var grow = Read(Grow);
        return Read(Condition) switch
        {
            "level" => new(item, grow, Read(Level), 0),
            "quest" => new(item, grow, 0, Read(ClearQuest)),
            var condition => throw new InvalidDataException($"{Path}: unknown shield condition {condition}.")
        };

        T Read<T>(PvfField<T> field) => block.TryGetValue(field.Name, out var section)
            ? field.Decode(archive, section.Values, Path)
            : throw new InvalidDataException($"{Path}: shield field {field.Name} is missing.");
    }
}
