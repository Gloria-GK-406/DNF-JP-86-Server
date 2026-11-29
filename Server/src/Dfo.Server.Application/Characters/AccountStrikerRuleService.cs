using Dfo.Server.Abstractions.Content;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.Characters;

internal sealed class AccountStrikerRuleService(IAccountStrikerDefinitionSource definitions)
{
    public EligibleStrikerSkill? Resolve(CharacterSummary candidate, int skillId)
    {
        var career = CharacterCareer.FromPacked(candidate.Job, candidate.GrowType);
        var key = (Job: (int)career.Job, Grow: (int)career.GrowType);
        var definition = definitions.Load();
        if (definition.MaximumSelections != 1 || candidate.Level < definition.MinimumLevel
            || (career.Awakening == 0 && career.Job is not (9 or 10))
            || !definition.SkillScripts.TryGetValue((key.Job, key.Grow, skillId), out var scriptId))
            return null;

        return new(scriptId, definition.DefaultAvatars.GetValueOrDefault(key) ?? []);
    }

    internal readonly record struct EligibleStrikerSkill(int ScriptId, IReadOnlyList<int> DefaultAvatars);
}
