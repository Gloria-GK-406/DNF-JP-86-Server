namespace Dfo.Server.Data.Characters;

public sealed record DarkKnightComboSequence(ushort RootSkillId, IReadOnlyList<ushort> ChildSkillIds);
