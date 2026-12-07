using Dfo.Pvf.Schema;
using Dfo.Pvf.Tokens;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfPhantomAnvilContentSource(PvfArchiveProvider provider) : IPhantomAnvilContentSource
{
    private readonly Lock gate = new();
    private PhantomAnvilCatalog? catalog;

    public PhantomAnvilCatalog Load()
    {
        lock (gate) return catalog ??= Read();
    }

    private PhantomAnvilCatalog Read()
    {
        var archive = provider.Archive;
        var rental = PvfDocument.TryOpen(archive, "etc/illusion_upgrade_rental.etc", PvfPreamble.Ignore)
            ?? throw Invalid("missing rental");
        var weapons = new Dictionary<QuestJobRequirement, IReadOnlyList<int>>();
        var job = QuestJobRequirement.Unrecognized;
        foreach (var section in rental.Sections)
        {
            if (section.Name == "[group]")
                job = section.Values.Count == 2 && section.Values[0].IsString
                    ? ArchiveJobFamilyTokens.Resolve(archive.ResolveString(section.Values[0].Value))
                    : throw Invalid("weapon group");
            if (section.Name == "[/group]") job = QuestJobRequirement.Unrecognized;
            if (section.Name != "[package selection]" || job == QuestJobRequirement.Unrecognized) continue;
            var values = Integers(section.Values);
            if (values.Length == 0 || values.Length % 4 != 0 || !weapons.TryAdd(job,
                Array.AsReadOnly(values.Chunk(4).Select(row => row[0] > 0 ? row[0] : throw Invalid("weapon ID")).ToArray())))
                throw Invalid("weapon selection");
        }
        if (weapons.Count == 0) throw Invalid("no weapon groups");

        var upgrade = PvfDocument.TryOpen(archive, "etc/upgrade.etc", PvfPreamble.Ignore) ?? throw Invalid("missing upgrade");
        var table = upgrade.Sections.Single(section =>
            section.Name == "[table type]" && section.Values.Count > 0 && section.Values[0].IsString
            && archive.ResolveString(section.Values[0].Value) == "illusion_upgrade_event");
        const int columns = 19;
        const int levels = 20;
        if (table.Values.Count != 1 + columns * levels) throw Invalid("upgrade rows");
        var rewards = PvfDocument.TryOpen(archive, "event/illusionupgradeevent.evt", PvfPreamble.Ignore)
            ?? throw Invalid("missing rewards");
        var success = Integers(rewards.Sections.Single(section => section.Name == "[reward]").Values);
        var failure = Integers(rewards.Sections.Single(section => section.Name == "[fail reward]").Values);
        if (success.Length != levels * 3 || failure.Length != levels * 3) throw Invalid("reward rows");

        var tiers = new PhantomAnvilTier[levels];
        for (var index = 0; index < levels; index++)
        {
            var failureWeight = Integer(table.Values[1 + index * columns + 7]);
            var hammerCost = Integer(table.Values[1 + index * columns + 11]);
            var reward = index * 3;
            if (hammerCost <= 0 || failureWeight is < 0 or > 100_000
                || success[reward] != index + 1 || success[reward + 1] <= 0 || success[reward + 2] <= 0
                || failure[reward] != index + 1 || failure[reward + 1] != 490000660
                || failure[reward + 2] < 0 || failure[reward + 2] >= hammerCost)
                throw Invalid("upgrade tier");
            tiers[index] = new(hammerCost, failureWeight, new(success[reward + 1], success[reward + 2]),
                failure[reward + 2]);
        }
        var hasNpc = PvfListFile.Paths(archive, "npc/npc.lst", prefix: "npc/").TryGetValue(367, out var npcPath)
            && archive.FindFile(npcPath) >= 0;
        return new(weapons, Array.AsReadOnly(tiers), hasNpc);
    }

    private static int[] Integers(IReadOnlyList<PvfToken> tokens) => tokens.Select(Integer).ToArray();
    private static int Integer(PvfToken token) =>
        token.Kind == PvfTokenKind.Int32 ? token.Value : throw Invalid("non-integer");

    private static InvalidDataException Invalid(string field) => new($"Invalid phantom anvil PVF declaration: {field}.");
}
