using System.Collections.Frozen;
using Dfo.Pvf;
using Dfo.Pvf.Schema;
using Dfo.Pvf.Tokens;
using Dfo.Server.Abstractions.Content;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfAccountStrikerDefinitionSource(PvfArchiveProvider provider)
    : IAccountStrikerDefinitionSource
{
    private readonly Lazy<AccountStrikerDefinition> definition = new(() => Read(provider.Archive));
    public AccountStrikerDefinition Load() => definition.Value;

    private static AccountStrikerDefinition Read(PvfArchive archive)
    {
        const string linkPath = "etc/characlinksystem.etc";
        const string strikerPath = "etc/linksystem/striker.etc";
        var linkLevels = PvfDocument.Open(archive, linkPath)
            .Read(PvfField.Int32List("[2nd link character info]"));
        if (linkLevels.Count != 7 || linkLevels[^1] <= 0)
            throw new InvalidDataException($"{linkPath}: invalid striker level configuration.");

        var striker = PvfDocument.Open(archive, strikerPath);
        var maximum = striker.Read(PvfField.Int32("[striker combo]", minimum: 1));
        var tokens = striker.Sections.Single(section => section.Name == "[striker skill]").Values;
        var skills = new Dictionary<(int Job, int GrowType, int Skill), int>();
        for (int index = 0; index < tokens.Count;)
        {
            // Job, advancement, skill, script, restriction, video, then component-skill IDs.
            if (tokens.Count - index < 7 || !tokens[index + 5].IsString)
                throw new InvalidDataException($"{strikerPath}: incomplete striker skill record.");
            var job = ReadInteger(tokens[index]);
            var grow = ReadInteger(tokens[index + 1]);
            var skill = ReadInteger(tokens[index + 2]);
            var script = ReadInteger(tokens[index + 3]);
            var componentCount = ReadInteger(tokens[index + 6]);
            if (job is < 0 or > byte.MaxValue || grow is < 0 or > 15 || skill is <= 0 or > ushort.MaxValue
                || script is < 0 or > ushort.MaxValue || componentCount < 0 || componentCount > tokens.Count - index - 7
                || !skills.TryAdd((job, grow, skill), script))
                throw new InvalidDataException($"{strikerPath}: invalid striker skill record at {index}.");
            index += 7 + componentCount;
        }

        return new(linkLevels[^1], maximum, skills.ToFrozenDictionary(), ReadAvatars(archive));
    }

    private static IReadOnlyDictionary<(int Job, int GrowType), IReadOnlyList<int>> ReadAvatars(PvfArchive archive)
    {
        const string path = "character/chn_1stawaken_defaultavatarinfo.chr";
        var file = archive.FindFile(path);
        if (file < 0) return FrozenDictionary<(int, int), IReadOnlyList<int>>.Empty;

        var values = new List<int>();
        var script = archive.OpenScript(file);
        while (script.Read(out var token))
            if (token.Kind == PvfTokenKind.Int32) values.Add(token.Value);
        if (values.Count < 2 || values[0] <= 0 || values[1] <= 0 || (values.Count - 2) % values[1] != 0)
            throw new InvalidDataException($"{path}: invalid default avatar table.");

        var rowSize = (values.Count - 2) / values[1];
        if (rowSize < 2 + 9)
            throw new InvalidDataException($"{path}: incomplete default avatar table.");

        var avatars = new Dictionary<(int, int), IReadOnlyList<int>>();
        for (var index = 2; index < values.Count; index += rowSize)
            avatars.Add((values[index], values[index + 1]), values.GetRange(index + 2, 9).AsReadOnly());
        return avatars.ToFrozenDictionary();
    }

    private static int ReadInteger(PvfToken token) => token.Kind == PvfTokenKind.Int32
        ? token.Value
        : throw new InvalidDataException("Expected an integer in the striker skill table.");
}
