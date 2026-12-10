using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Characters;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Guilds;

namespace Dfo.Server.Application.Guilds;

internal sealed class GuildVolunteerRuleService(IGuildEconomySource economy, IAccountStrikerDefinitionSource definitions,
    CharacterSkillRuleService skillRules)
{
    public GuildVolunteerRules? ReadRecruitment() => economy.ReadContentCatalog()?.Volunteers;

    public VolunteerAppearance? FindAppearance(GuildRosterEntry member)
    {
        var definition = definitions.Load();
        var career = CharacterCareer.FromPacked(checked((byte)member.Job), member.GrowType);
        if (member.Level < definition.MinimumLevel || career.Awakening == 0)
            return null;

        var available = definition.SkillScripts.Keys
            .Where(key => key.Job == career.Job && key.GrowType == career.GrowType
                && skillRules.MeetsBaseLevel(career.Job, key.Skill, member.Level))
            .Select(key => checked((ushort)key.Skill)).Order().ToArray();
        return new(available, definition.DefaultAvatars.GetValueOrDefault((career.Job, career.GrowType)) ?? []);
    }

    public static bool AllowsUse(DungeonRunState current, DungeonRunState expected, CharacterId buyer, GuildVolunteerRules rules) =>
        current.RunId == expected.RunId && current.RoomVersion == expected.RoomVersion
        && current.Layout.Mode.Kind is (DungeonRunKind.Ordinary or DungeonRunKind.AncientGate or DungeonRunKind.SeaChase) && !current.Layout.IsPractice
        && !current.IsSettled && !current.DeadParticipants.Contains(buyer)
        && current.ReadyParticipants.Contains(buyer)
        && !rules.ForbiddenDungeons.Contains(current.Layout.DungeonId)
        && !rules.ForbiddenMaps.Contains(current.CurrentRoomMapId);

    internal sealed record VolunteerAppearance(IReadOnlyList<ushort> AvailableSkills, IReadOnlyList<int> DefaultAvatars);
}
