using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Dfo.Server.Host.Tests;

/// <summary>
/// Ratchet for the managed events refactoring (Document/ManagedEventsRefactoringPlan.md, W0):
/// trunk code must not name a concrete activity. Existing references are listed in the allowlist
/// and may only disappear; the list is empty when the refactoring is complete.
/// </summary>
[Trait("Category", "Unit")]
public sealed class ManagedEventTrunkIsolationArchitectureTests
{
    private const string AllowlistName = "ManagedEventTrunkReferences.allowlist.txt";
    private const string UpdateVariable = "UPDATE_MANAGED_EVENT_TRUNK_ALLOWLIST";

    private static readonly string[] ActivityHomePrefixes =
    [
        "Dfo.Server.Application/Events/Features/",
        "Dfo.Server.Abstractions/Events/Features/",
        "Dfo.Server.Persistence/Events/Features/",
        "Dfo.Server.GmWeb/ManagedEvents/Features/",
    ];

    // Activity contracts and stores that still sit in a framework root; W10 moves them under Features.
    private static readonly string[] MisplacedActivityFiles =
    [
        "Dfo.Server.Abstractions/Events/Fishing.cs",
        "Dfo.Server.Abstractions/Events/HotDealContracts.cs",
        "Dfo.Server.Abstractions/Events/PhantomAnvil.cs",
        "Dfo.Server.Persistence/Events/SqliteHotDealPurchaseStore.cs",
        "Dfo.Server.Persistence/Events/SqlitePhantomAnvilProgress.cs",
        "Dfo.Server.Protocol/Game/BeanstalkFeedProjection.cs",
        "Dfo.Server.Protocol/Game/HotDealPurchaseExecution.cs",
        "Dfo.Server.Protocol/Game/LuckyBalloonPlayerProjection.cs",
        "Dfo.Server.Protocol/Game/SeriaDecorationProjection.cs",
    ];

    [Fact]
    public void Trunk_references_to_concrete_activities_only_shrink()
    {
        var source = SourceRoot();
        var allowlistPath = Path.Combine(source, "..", "tests", "Dfo.Server.Host.Tests", AllowlistName);
        var current = Scan(source);
        var update = Environment.GetEnvironmentVariable(UpdateVariable) == "1";
        if (!File.Exists(allowlistPath) && update)
        {
            File.WriteAllText(allowlistPath, Format(current));
            return;
        }

        var allowed = Parse(File.ReadAllLines(allowlistPath));
        var added = Pairs(current).Except(Pairs(allowed)).ToArray();
        Assert.True(added.Length == 0,
            "Trunk code gained references to concrete activities. Register through an extension point instead:"
            + Environment.NewLine + string.Join(Environment.NewLine, added));

        var stale = Pairs(allowed).Except(Pairs(current)).ToArray();
        if (stale.Length > 0 && update)
        {
            File.WriteAllText(allowlistPath, Format(current));
            return;
        }
        Assert.True(stale.Length == 0,
            $"Allowlist entries no longer occur; remove them (or rerun with {UpdateVariable}=1):"
            + Environment.NewLine + string.Join(Environment.NewLine, stale));
    }

    [Fact]
    public void A_trunk_reference_is_reported_and_activity_homes_are_not()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            Write(root, "Dfo.Server.Application/Events/Features/Bingo/BingoEvent.cs",
                "sealed class BingoEvent : IManagedEventDeclaration { } interface IBingoDomainService { } sealed class Settings { }");
            Write(root, "Dfo.Server.Application/Events/Features/Bingo/BingoDomainService.cs",
                "sealed class BingoDomainService(IBingoDomainService self) { }");
            Write(root, "Dfo.Server.Protocol/Game/Bingo/BingoSlice.cs", "sealed class BingoSlice(IBingoDomainService bingo) { }");
            Write(root, "Dfo.Server.Application/World/KronosEntranceEvent.cs",
                "sealed class KronosEntranceEvent : IManagedEventDeclaration { } sealed class KronosRules { }");
            Write(root, "Dfo.Server.Application/World/DungeonClear.cs",
                "sealed class DungeonClear(IBingoDomainService bingo, Settings settings) { bool Open => events.IsOpen<KronosEntranceEvent>(); }");
            Write(root, "Dfo.Server.Application/World/Settings.cs", "sealed class Settings { }");
            Write(root, "Dfo.Server.Application/World/WorldRegistration.cs", "static class R { static void Add() => Add<IBingoDomainService>(); }");

            var references = Scan(root.FullName);
            Assert.Equal(["Dfo.Server.Application/World/DungeonClear.cs"], references.Keys);
            Assert.Equal(["IBingoDomainService", "KronosEntranceEvent"], references["Dfo.Server.Application/World/DungeonClear.cs"]);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    private static SortedDictionary<string, SortedSet<string>> Scan(string source)
    {
        var files = Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories)
            .Select(file => (Path: Relative(source, file), Tree: CSharpSyntaxTree.ParseText(File.ReadAllText(file)).GetRoot()))
            .Where(file => !file.Path.Contains("/bin/", StringComparison.Ordinal) && !file.Path.Contains("/obj/", StringComparison.Ordinal))
            .ToArray();
        var featureNames = files
            .Where(file => file.Path.StartsWith(ActivityHomePrefixes[0], StringComparison.Ordinal))
            .Select(file => file.Path[ActivityHomePrefixes[0].Length..].Split('/')[0])
            .ToHashSet(StringComparer.Ordinal);

        bool IsHome(string path) =>
            ActivityHomePrefixes.Any(prefix => path.StartsWith(prefix, StringComparison.Ordinal))
            || MisplacedActivityFiles.Contains(path)
            || featureNames.Any(name => path.StartsWith($"Dfo.Server.Protocol/Game/{name}/", StringComparison.Ordinal)
                || path.StartsWith($"Dfo.Server.Infrastructure/Content/Pvf{name}", StringComparison.Ordinal));

        bool IsComposition(string path) =>
            path.StartsWith("Dfo.Server.Host/", StringComparison.Ordinal)
            || path.EndsWith("Registration.cs", StringComparison.Ordinal)
            || path.EndsWith("Module.cs", StringComparison.Ordinal);

        var declarations = files.SelectMany(file => TopLevelTypes(file.Tree)
            .Where(type => type.BaseList?.Types.Any(baseType =>
                baseType.Type.GetLastToken().ValueText == "IManagedEventDeclaration") == true)
            .Select(type => type.Identifier.ValueText)).ToHashSet(StringComparer.Ordinal);
        var outsideHomes = files.Where(file => !IsHome(file.Path))
            .SelectMany(file => TopLevelTypes(file.Tree).Select(type => type.Identifier.ValueText))
            .ToHashSet(StringComparer.Ordinal);
        // A name also declared outside activity homes is ambiguous by name alone and is left out.
        var concrete = files.Where(file => IsHome(file.Path))
            .SelectMany(file => TopLevelTypes(file.Tree).Select(type => type.Identifier.ValueText))
            .Where(name => !outsideHomes.Contains(name))
            .Concat(declarations)
            .ToHashSet(StringComparer.Ordinal);

        var result = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        foreach (var (path, tree) in files.Where(file => !IsHome(file.Path) && !IsComposition(file.Path)))
        {
            var own = TopLevelTypes(tree).Select(type => type.Identifier.ValueText).ToHashSet(StringComparer.Ordinal);
            var names = tree.DescendantTokens()
                .Where(token => token.IsKind(SyntaxKind.IdentifierToken) && token.Parent is not BaseTypeDeclarationSyntax)
                .Select(token => token.ValueText)
                .Where(name => concrete.Contains(name) && !own.Contains(name))
                .ToArray();
            if (names.Length > 0) result[path] = new SortedSet<string>(names, StringComparer.Ordinal);
        }
        return result;
    }

    private static IEnumerable<BaseTypeDeclarationSyntax> TopLevelTypes(SyntaxNode tree) =>
        tree.DescendantNodes(node => node is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax)
            .OfType<BaseTypeDeclarationSyntax>();

    private static IEnumerable<string> Pairs(SortedDictionary<string, SortedSet<string>> references) =>
        references.SelectMany(entry => entry.Value.Select(name => $"{entry.Key}: {name}"));

    private static string Format(SortedDictionary<string, SortedSet<string>> references) =>
        "# 主干文件对具体活动的现存引用。只减不增，重构完成时为空。见 Document/ManagedEventsRefactoringPlan.md W0。\n"
        + string.Concat(references.Select(entry => $"{entry.Key}: {string.Join(", ", entry.Value)}\n"));

    private static SortedDictionary<string, SortedSet<string>> Parse(IEnumerable<string> lines)
    {
        var result = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        foreach (var line in lines.Where(line => line.Length > 0 && !line.StartsWith('#')))
        {
            var separator = line.IndexOf(": ", StringComparison.Ordinal);
            result[line[..separator]] = new SortedSet<string>(
                line[(separator + 2)..].Split(", ", StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal);
        }
        return result;
    }

    private static void Write(DirectoryInfo root, string path, string content)
    {
        var file = Path.Combine(root.FullName, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content);
    }

    private static string Relative(string root, string file) => Path.GetRelativePath(root, file).Replace('\\', '/');

    private static string SourceRoot()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "86JP.Server.slnx"))) root = root.Parent;
        Assert.NotNull(root);
        return Path.Combine(root.FullName, "src");
    }
}
