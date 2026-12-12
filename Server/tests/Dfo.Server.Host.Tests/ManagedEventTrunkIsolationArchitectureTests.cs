using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Dfo.Server.Host.Tests;

/// <summary>
/// Trunk code must not name a concrete activity, and every managed event declaration lives in its activity home
/// (Document/ManagedEvents.md). Activities reach trunk mechanisms through the registration points those provide.
/// </summary>
[Trait("Category", "Unit")]
public sealed class ManagedEventTrunkIsolationArchitectureTests
{
    private const string DeclarationHome = "Dfo.Server.Application/Events/Features/";

    private static readonly string[] ActivityHomePrefixes =
    [
        DeclarationHome,
        "Dfo.Server.Abstractions/Events/Features/",
        "Dfo.Server.Persistence/Events/Features/",
        "Dfo.Server.GmWeb/ManagedEvents/Features/",
    ];

    [Fact]
    public void Trunk_code_names_no_concrete_activity()
    {
        var references = Scan(SourceRoot());
        Assert.True(references.Count == 0,
            "Trunk code names concrete activities. Register through an extension point instead:" + Environment.NewLine
            + string.Join(Environment.NewLine, references.Select(entry => $"{entry.Key}: {string.Join(", ", entry.Value)}")));
    }

    [Fact]
    public void Managed_event_declarations_live_in_activity_homes()
    {
        var misplaced = MisplacedDeclarations(SourceRoot());
        Assert.True(misplaced.Length == 0,
            $"Managed event declarations belong under {DeclarationHome}<activity>/:" + Environment.NewLine
            + string.Join(Environment.NewLine, misplaced));
    }

    [Fact]
    public void Every_activity_composes_through_its_own_registration_entry()
    {
        var missing = MissingRegistrations(SourceRoot());
        Assert.True(missing.Length == 0,
            $"Each {DeclarationHome}<activity>/ needs <activity>Registration.cs declaring Add<activity>(this IServiceCollection):"
            + Environment.NewLine + string.Join(Environment.NewLine, missing));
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
            Write(root, "Dfo.Server.Application/Events/Features/Bingo/BingoRegistration.cs",
                "static class BingoRegistration { static IServiceCollection AddBingo(this IServiceCollection services) => services; }");
            Write(root, "Dfo.Server.Application/Events/Features/Farm/FarmEvent.cs",
                "sealed class FarmEvent : IManagedEventDeclaration { static void Add(IServiceCollection services) { } }");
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
            Assert.Equal(["Dfo.Server.Application/World/KronosEntranceEvent.cs: KronosEntranceEvent"], MisplacedDeclarations(root.FullName));
            Assert.Equal(["Farm"], MissingRegistrations(root.FullName));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    private static (string Path, SyntaxNode Tree)[] SourceFiles(string source) =>
        Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories)
            .Select(file => (Path: Relative(source, file), Tree: CSharpSyntaxTree.ParseText(File.ReadAllText(file)).GetRoot()))
            .Where(file => !file.Path.Contains("/bin/", StringComparison.Ordinal) && !file.Path.Contains("/obj/", StringComparison.Ordinal))
            .ToArray();

    private static string[] MisplacedDeclarations(string source) =>
        SourceFiles(source).Where(file => !file.Path.StartsWith(DeclarationHome, StringComparison.Ordinal))
            .SelectMany(file => Declarations(file.Tree).Select(name => $"{file.Path}: {name}"))
            .Order(StringComparer.Ordinal).ToArray();

    private static string[] MissingRegistrations(string source) =>
        Directory.EnumerateDirectories(Path.Combine(source, DeclarationHome))
            .Select(Path.GetFileName).OfType<string>()
            .Where(activity => !HasRegistrationEntry(Path.Combine(source, DeclarationHome, activity, $"{activity}Registration.cs"), activity))
            .Order(StringComparer.Ordinal).ToArray();

    private static bool HasRegistrationEntry(string file, string activity) =>
        File.Exists(file) && CSharpSyntaxTree.ParseText(File.ReadAllText(file)).GetRoot()
            .DescendantNodes().OfType<MethodDeclarationSyntax>()
            .Any(method => method.Identifier.ValueText == $"Add{activity}"
                && method.ParameterList.Parameters.FirstOrDefault()?.Modifiers.Any(SyntaxKind.ThisKeyword) == true);

    private static IEnumerable<string> Declarations(SyntaxNode tree) => TopLevelTypes(tree)
        .Where(type => type.BaseList?.Types.Any(baseType =>
            baseType.Type.GetLastToken().ValueText == "IManagedEventDeclaration") == true)
        .Select(type => type.Identifier.ValueText);

    private static SortedDictionary<string, SortedSet<string>> Scan(string source)
    {
        var files = SourceFiles(source);
        var featureNames = files
            .Where(file => file.Path.StartsWith(ActivityHomePrefixes[0], StringComparison.Ordinal))
            .Select(file => file.Path[ActivityHomePrefixes[0].Length..].Split('/')[0])
            .ToHashSet(StringComparer.Ordinal);

        bool IsHome(string path) =>
            ActivityHomePrefixes.Any(prefix => path.StartsWith(prefix, StringComparison.Ordinal))
            || featureNames.Any(name => path.StartsWith($"Dfo.Server.Protocol/Game/{name}/", StringComparison.Ordinal)
                || path.StartsWith($"Dfo.Server.Infrastructure/Content/Pvf{name}", StringComparison.Ordinal));

        bool IsComposition(string path) =>
            path.StartsWith("Dfo.Server.Host/", StringComparison.Ordinal)
            || path.EndsWith("Registration.cs", StringComparison.Ordinal)
            || path.EndsWith("Module.cs", StringComparison.Ordinal);

        var declarations = files.SelectMany(file => Declarations(file.Tree)).ToHashSet(StringComparer.Ordinal);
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
