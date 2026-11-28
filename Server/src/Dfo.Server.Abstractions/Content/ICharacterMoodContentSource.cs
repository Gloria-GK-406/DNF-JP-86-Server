namespace Dfo.Server.Abstractions.Content;

public readonly record struct CharacterMoodDefinition(int Type, bool Special);

public interface ICharacterMoodContentSource
{
    IReadOnlyDictionary<ushort, CharacterMoodDefinition> Definitions { get; }
}
