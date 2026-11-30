using Dfo.Server.Abstractions.Content;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.Characters;

public interface ICharacterSkillRule
{
    byte Job { get; }
    int SkillId { get; }
    string Name { get; }
    string Description { get; }
    bool CanCustomizeCommand { get; }
    bool ConsumesColorlessCube { get; }
    IReadOnlyList<SkillPrerequisite> Prerequisites { get; }
    int? GetMaxLevel(CharacterCareer career, int characterLevel);
    bool CanLearn(CharacterCareer career, int characterLevel, int targetLevel,
        IReadOnlyDictionary<int, int>? learnedSkills = null);
    long GetSP(int skillLevel);
    long GetTP(int skillLevel);
    int GetFreeLevel(CharacterCareer career, int characterLevel);
    short? FindAvailableSlot(IReadOnlySet<int> occupied);
}

public interface ICharacterSkillRuleService
{
    ICharacterSkillRule? Get(byte job, int skillId);
    IReadOnlyList<ICharacterSkillRule> GetAll(byte job);
    bool IsHotkeySlot(int slot);
    bool IsSkillSwapSlot(int slot);
    bool IsValidCommandSequence(IReadOnlyList<byte> keys);
    bool CanEditDarkKnightCombos(byte job);
    bool AreDarkKnightComboChangesValid(
        IReadOnlyList<DarkKnightComboSequence> changes, IReadOnlyList<CharacterSkillState> learned);
    IReadOnlyDictionary<short, short>? PlanDarkKnightExtensionReset(IReadOnlyList<CharacterSkillState> page);
    CharacterSkillPointBudget GetTotalPoints(byte job, int characterLevel);
    CharacterSkillPointBudget GetTotalPoints(byte job, int characterLevel, CharacterSkillPointBasisState basis);
    CharacterSkillPointLedger GetLedger(CharacterCareer career, int characterLevel,
        IReadOnlyList<CharacterSkillPageState> pages, CharacterSkillPointBasisState basis);
}
