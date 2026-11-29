namespace Dfo.Server.Abstractions.Content;

public sealed record AccountStrikerDefinition(
    int MinimumLevel,
    int MaximumSelections,
    IReadOnlyDictionary<(int Job, int GrowType, int Skill), int> SkillScripts,
    IReadOnlyDictionary<(int Job, int GrowType), IReadOnlyList<int>> DefaultAvatars);

public interface IAccountStrikerDefinitionSource
{
    AccountStrikerDefinition Load();
}
