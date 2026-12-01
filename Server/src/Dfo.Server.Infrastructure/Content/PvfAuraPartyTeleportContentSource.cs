using Dfo.Pvf.Schema;
using Dfo.Pvf.Tokens;
using Dfo.Server.Abstractions.Content;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfAuraPartyTeleportContentSource(PvfArchiveProvider provider) : IAuraPartyTeleportContentSource
{
    public TimeSpan? CooldownOf(int itemId)
    {
        var archive = provider.Archive;
        var paths = PvfListFile.Paths(archive, "equipment/equipment.lst", prefix: "equipment/");
        if (!paths.TryGetValue(itemId, out var path))
            return null;

        var declarations = PvfDocument.TryOpen(archive, path, PvfPreamble.Ignore)?.AtRoot().Sections
            .Where(section => section.Name == "[aura ability]").Take(2).ToArray();
        if (declarations is not [{ Values: [var ability, var duration] }] || !ability.IsString
            || archive.ResolveString(ability.Value) != "[party teleport]"
            || duration.Kind != PvfTokenKind.Int32 || duration.Value <= 0)
            return null;

        return TimeSpan.FromSeconds(duration.Value);
    }
}
