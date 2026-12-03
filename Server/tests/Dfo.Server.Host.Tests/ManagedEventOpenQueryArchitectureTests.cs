using System.Text.RegularExpressions;

namespace Dfo.Server.Host.Tests;

[Trait("Category", "Unit")]
public sealed partial class ManagedEventOpenQueryArchitectureTests
{
    [Fact]
    public void Production_open_queries_do_not_take_an_event_id()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "86JP.Server.slnx")))
            root = root.Parent;
        Assert.NotNull(root);
        var source = Path.Combine(root.FullName, "src");
        var violations = Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .SelectMany(file => UntypedOpenQueries(File.ReadAllText(file))
                .Select(query => $"{Path.GetRelativePath(source, file)}: {query}"))
            .ToArray();
        Assert.True(violations.Length == 0, string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void The_rule_refuses_literal_and_member_ids_and_accepts_declaration_types()
    {
        const string source = """
            activities.IsOpenAsync(2330, clock.GetUtcNow(), ct);
            activities.IsOpenAsync(
                eventId: rules.EventId, now: clock.GetUtcNow(), ct: ct);
            activities.IsOpenAsync<SouthernDaleEntranceEvent>(clock.GetUtcNow(), ct);
            portal.IsOpenAsync(ct);
            configurations.IsOpenAsync(activity, Read(activity, ct), now, ct);
            """;
        Assert.Equal([
            "IsOpenAsync(2330, clock.GetUtcNow(), ct)",
            "IsOpenAsync(\n    eventId: rules.EventId, now: clock.GetUtcNow(), ct: ct)",
        ], UntypedOpenQueries(source.ReplaceLineEndings("\n")));
    }

    private static IEnumerable<string> UntypedOpenQueries(string source)
    {
        foreach (Match call in UntypedOpenCall().Matches(source))
        {
            var depth = 0;
            var separators = 0;
            for (var i = call.Index + call.Length; i < source.Length; i++)
            {
                var current = source[i];
                if (current == ')' && depth == 0)
                {
                    // The ID, time and cancellation token made up the old public query.
                    if (separators == 2) yield return source[call.Index..(i + 1)];
                    break;
                }
                if (current is '(' or '[' or '{') depth++;
                if (current is ')' or ']' or '}') depth--;
                if (current == ',' && depth == 0) separators++;
            }
        }
    }

    [GeneratedRegex(@"\bIsOpenAsync\s*\(")]
    private static partial Regex UntypedOpenCall();
}
