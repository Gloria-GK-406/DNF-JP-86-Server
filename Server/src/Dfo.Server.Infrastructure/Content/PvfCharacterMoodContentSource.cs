using System.Collections.Frozen;
using Dfo.Pvf;
using Dfo.Pvf.Schema;
using Dfo.Pvf.Tokens;
using Dfo.Server.Abstractions.Content;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfCharacterMoodContentSource(PvfArchiveProvider provider) : ICharacterMoodContentSource
{
    private const string ScriptPath = "etc/emotionexpressiondata.etc";
    private static readonly PvfField<IReadOnlyList<PvfToken>> Ordinary = PvfField.Tokens("[EMOTION INFO]");
    private static readonly PvfField<IReadOnlyList<PvfToken>> Special = PvfField.Tokens("[SPECIAL EMOTION INFO]", optional: true);
    private readonly Lazy<FrozenDictionary<ushort, CharacterMoodDefinition>> definitions = new(() => Read(provider.Archive));

    public IReadOnlyDictionary<ushort, CharacterMoodDefinition> Definitions => definitions.Value;

    private static FrozenDictionary<ushort, CharacterMoodDefinition> Read(PvfArchive archive)
    {
        var script = PvfDocument.Open(archive, ScriptPath);
        var result = new Dictionary<ushort, CharacterMoodDefinition>();
        ReadSection(archive, script.Read(Ordinary), Ordinary.Name, special: false, result);
        if (script.TryRead(Special, out var special))
            ReadSection(archive, special, Special.Name, special: true, result);
        return result.ToFrozenDictionary();
    }

    private static void ReadSection(PvfArchive archive, IReadOnlyList<PvfToken> tokens, string section,
        bool special, Dictionary<ushort, CharacterMoodDefinition> definitions)
    {
        var start = 0;
        for (var i = 0; i < tokens.Count; i++)
        {
            if (tokens[i].Kind != PvfTokenKind.QuotedString || archive.ResolveString(tokens[i].Value) != "$END")
                continue;

            PvfField.Require(i - start >= 2 && tokens[start].Kind == PvfTokenKind.Int32
                && tokens[start + 1].Kind == PvfTokenKind.Int32, ScriptPath, section, "expected a mood ID and type");
            var id = tokens[start].Value;
            PvfField.Require(id >= (special ? 1000 : 0) && id <= (special ? short.MaxValue : 999),
                ScriptPath, section, "mood ID is outside its A21 section range");
            PvfField.Require(definitions.TryAdd((ushort)id, new(tokens[start + 1].Value, special)),
                ScriptPath, section, "duplicate mood ID");
            start = i + 1;
        }
        PvfField.Require(start == tokens.Count, ScriptPath, section, "unterminated mood record");
    }
}
