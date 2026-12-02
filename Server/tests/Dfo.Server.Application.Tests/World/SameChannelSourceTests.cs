using System.Text.RegularExpressions;
using Xunit.Abstractions;

namespace Dfo.Server.Application.Tests.World;

/// <summary>
/// Outside duelling, whether two sessions share a channel is asked of <c>ISameChannelDomainService</c>, never answered by
/// comparing listener ports. Application sources outside <c>Pvp/</c> do not compare a <c>ListenerPort</c>, except
/// the listed files, each pinned to how many lines do and why.
/// </summary>
/// <remarks>
/// The scan reads raw text for the shapes such a comparison takes: the port on the left of <c>==</c>, <c>!=</c>
/// or <c>is</c>, the port on the right of <c>==</c> or <c>!=</c>, and <c>ListenerPort.Equals</c>. Handing the port
/// to channel resolution, keying by it or copying it does not match.
/// </remarks>
[Trait("Category", "Unit")]
public sealed class SameChannelSourceTests(ITestOutputHelper output)
{
    private const string Root = "Dfo.Server.Application/";

    private static readonly (string Name, Regex Pattern)[] Comparisons =
    [
        ("port compared", new Regex(@"\bListenerPort\b\s*(?:==|!=|\bis\b)", RegexOptions.CultureInvariant)),
        ("compared to port", new Regex(@"(?:==|!=)\s*[\w.!?()]*\.ListenerPort\b", RegexOptions.CultureInvariant)),
        ("port equals", new Regex(@"\bListenerPort\.Equals\s*\(", RegexOptions.CultureInvariant)),
    ];

    /// <summary>Each file outside <c>Pvp/</c> that may compare a listener port, how many lines do, and why.</summary>
    private static readonly IReadOnlyDictionary<string, (int Count, string Reason)> Allowed =
        new Dictionary<string, (int Count, string Reason)>(StringComparer.Ordinal)
    {
        [Root + "Sessions/PvpLobbyDomainService.cs"] =
            (1, "the duel lobby is partitioned by listener port (Document/PvpDuel.md); the file lives outside Pvp/"),
    };

    [Fact]
    public void Only_duelling_and_the_listed_files_compare_a_listener_port()
    {
        var files = ApplicationSources();
        output.WriteLine($"scanned source files: {files.Count}");
        Assert.True(files.Count > 100, $"the scan found only {files.Count} files");
        Assert.Contains(Root + "Chat/ChatScopeDomainService.cs", files.Keys);
        Assert.Contains(Root + "Sessions/PvpLobbyDomainService.cs", files.Keys);
        Assert.DoesNotContain(files.Keys, path => path.StartsWith(Root + "Pvp/", StringComparison.Ordinal));

        var violations = Violations(files);

        Assert.True(violations.Count == 0, string.Join("\n", violations));
    }

    [Fact]
    public void Each_comparison_shape_in_any_other_file_is_named()
    {
        var files = Listed();
        files[Root + "Chat/Left.cs"] = "? InWorld(other => other.ListenerPort == session.ListenerPort)";
        files[Root + "Marriage/Right.cs"] = "if (port != live.ListenerPort) return null;";
        files[Root + "Guilds/Pattern.cs"] = "if (session.ListenerPort is 10011) return;";
        files[Root + "Trade/Equals.cs"] = "return left.ListenerPort.Equals(right.ListenerPort);";

        var violations = Violations(files);

        Assert.Equal(4, violations.Count);
        Assert.Contains(violations, violation => violation.StartsWith(Root + "Chat/Left.cs:1 compares a listener port (port compared)", StringComparison.Ordinal));
        Assert.Contains(violations, violation => violation.StartsWith(Root + "Marriage/Right.cs:1 compares a listener port (compared to port)", StringComparison.Ordinal));
        Assert.Contains(violations, violation => violation.StartsWith(Root + "Guilds/Pattern.cs:1 compares a listener port (port compared)", StringComparison.Ordinal));
        Assert.Contains(violations, violation => violation.StartsWith(Root + "Trade/Equals.cs:1 compares a listener port (port equals)", StringComparison.Ordinal));
    }

    [Fact]
    public void Resolving_keying_and_copying_a_port_and_the_named_judgement_are_not_comparisons()
    {
        var files = Listed();
        files[Root + "World/Resolve.cs"] = "var channel = await channels.ResolveAsync(session.ListenerPort, ct).ConfigureAwait(false);";
        files[Root + "Events/Key.cs"] = "byListener[online.ListenerPort] = channel;";
        files[Root + "Sessions/Copy.cs"] = "var participant = new Participant(session.CharacterId, session.ListenerPort);";
        files[Root + "Chat/Asked.cs"] = "? InWorld(other => channels.AreOnSameChannel(session, other))";

        Assert.Empty(Violations(files));
    }

    [Fact]
    public void A_second_comparison_in_a_listed_file_and_a_listed_file_without_one_are_named()
    {
        var plus = Listed();
        plus[Root + "Sessions/PvpLobbyDomainService.cs"] += "\nif (a.ListenerPort == b.ListenerPort) return;";
        var none = Listed();
        none[Root + "Sessions/PvpLobbyDomainService.cs"] = "class PvpLobbyDomainService { }";

        Assert.Contains(Violations(plus), violation => violation.Contains("PvpLobbyDomainService.cs compares 2 times, pinned 1", StringComparison.Ordinal));
        Assert.Contains(Violations(none), violation => violation.Contains("PvpLobbyDomainService.cs compares 0 times, pinned 1", StringComparison.Ordinal));
    }

    private static IReadOnlyList<(string Path, int Line, string Shape)> Hits(IReadOnlyDictionary<string, string> files)
    {
        var hits = new List<(string, int, string)>();
        foreach (var (path, text) in files.OrderBy(file => file.Key, StringComparer.Ordinal))
        {
            var lines = text.Split('\n');
            for (var index = 0; index < lines.Length; index++)
            {
                var shape = Comparisons.FirstOrDefault(comparison => comparison.Pattern.IsMatch(lines[index]));
                if (shape.Pattern is not null) hits.Add((path, index + 1, shape.Name));
            }
        }
        return hits;
    }

    private static IReadOnlyList<string> Violations(IReadOnlyDictionary<string, string> files)
    {
        var hits = Hits(files);
        return hits.Where(hit => !Allowed.ContainsKey(hit.Path))
            .Select(hit => $"{hit.Path}:{hit.Line} compares a listener port ({hit.Shape}) and is not on the list; ask ISameChannelDomainService")
            .Concat(Allowed.OrderBy(file => file.Key, StringComparer.Ordinal)
                .Select(file => (file.Key, Found: hits.Count(hit => hit.Path == file.Key), Pinned: file.Value.Count))
                .Where(file => file.Found != file.Pinned)
                .Select(file => $"{file.Key} compares {file.Found} times, pinned {file.Pinned}"))
            .ToList();
    }

    /// <summary>Every listed file, holding exactly its pinned number of comparisons.</summary>
    private static Dictionary<string, string> Listed() =>
        Allowed.ToDictionary(file => file.Key,
            file => string.Join("\n", Enumerable.Repeat("if (participant.ListenerPort != listenerPort) continue;", file.Value.Count)),
            StringComparer.Ordinal);

    /// <summary>Application production sources outside <c>Pvp/</c>, keyed relative to <c>Server/src</c>.</summary>
    private static Dictionary<string, string> ApplicationSources()
    {
        var source = Path.Combine(Repository(), "Server", "src");
        var files = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(Path.Combine(source, "Dfo.Server.Application"), "*.cs", SearchOption.AllDirectories))
        {
            var path = Path.GetRelativePath(source, file).Replace('\\', '/');
            if (path.Contains("/bin/", StringComparison.Ordinal) || path.Contains("/obj/", StringComparison.Ordinal)
                || path.StartsWith(Root + "Pvp/", StringComparison.Ordinal))
                continue;
            files[path] = File.ReadAllText(file);
        }
        return files;
    }

    private static string Repository()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (Directory.Exists(Path.Combine(directory.FullName, "Server", "src"))) return directory.FullName;
        throw new DirectoryNotFoundException("The same-channel source test requires the repository checkout.");
    }
}
