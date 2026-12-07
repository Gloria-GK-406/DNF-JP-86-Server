using System.Reflection;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.Events;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Host.Tests;

[Trait("Category", "Unit")]
public sealed class ManagedEventFrameworkArchitectureTests
{
    private const string FeatureDirectory = "Features";

    private static readonly string[] FrameworkDirectories =
    [
        "Dfo.Server.Abstractions/Events",
        "Dfo.Server.Application/Events",
        "Dfo.Server.Data/Events",
        "Dfo.Server.Persistence/Events",
        "Dfo.Server.GmWeb/ManagedEvents",
        "Dfo.Server.Protocol/Game/ManagedEvents",
    ];

    // These entry points belong to their calling slices and participate in the same dependency check.
    private static readonly string[] ProjectionEntryPoints =
    [
        "Dfo.Server.Protocol/Game/SelectCharacter/SelectedCharacterEntryBody.cs",
        "Dfo.Server.Protocol/Game/SelectCharacter/SelectedCharacterStateMessageFactory.cs",
        "Dfo.Server.Protocol/Game/TownProjection/TownReturnProjection.cs",
        "Dfo.Server.Protocol/Game/DungeonTownReturnProjection.cs",
    ];

    [Fact]
    public void Shared_framework_does_not_route_by_concrete_event()
    {
        using var host = ProductionComposition.Build();
        var registrations = host.Provider.GetServices<RegisteredManagedEvent>().ToArray();
        Assert.NotEmpty(registrations);
        var participants = host.Provider.GetServices<ManagedEventClientRegistration>().Select(x => x.ParticipantType).ToArray();
        Assert.NotEmpty(participants);

        var source = SourceRoot();
        var directories = FrameworkDirectories.Select(directory => Path.GetFullPath(directory, source)).ToArray();
        var concreteTypes = registrations.Select(x => x.DeclarationType.Name)
            .Concat(participants.SelectMany(participant => participant.Assembly.GetTypes()
                .Where(type => type.Namespace == participant.Namespace).Select(type => type.Name)))
            .Concat(directories.Select(directory => Path.Combine(directory, FeatureDirectory))
                .Where(Directory.Exists)
                .SelectMany(directory => Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories))
                .SelectMany(file => Parse(File.ReadAllText(file)).DescendantNodes().OfType<BaseTypeDeclarationSyntax>()
                    .Where(type => type.Parent is BaseNamespaceDeclarationSyntax or CompilationUnitSyntax)
                    .Select(type => type.Identifier.ValueText)))
            .ToHashSet(StringComparer.Ordinal);
        var typeKeys = registrations.Select(x => x.Definition.TypeKey).ToHashSet(StringComparer.Ordinal);
        var ids = registrations.Select(x => x.Definition.EventId).ToHashSet();

        var shared = directories.SelectMany(FrameworkFiles)
            .Concat(ProjectionEntryPoints.Select(file => Path.GetFullPath(file, source))).ToArray();
        Assert.Contains(Path.GetFullPath("Dfo.Server.Abstractions/Events/IEventPeriodRuleService.cs", source), shared);
        Assert.Contains(Path.GetFullPath("Dfo.Server.Persistence/Events/SqliteManagedEventActivationPersistence.cs", source), shared);
        var violations = FrameworkViolations(source, shared, concreteTypes, typeKeys, ids);
        Assert.True(violations.Length == 0, string.Join(Environment.NewLine, violations));
        Assert.Empty(ExtraNotificationProperties(typeof(EventsChanged)));
    }

    [Fact]
    public void A_new_framework_file_cannot_reference_a_concrete_event()
    {
        var source = Directory.CreateTempSubdirectory();
        try
        {
            var framework = source.CreateSubdirectory("Events");
            var shared = framework.CreateSubdirectory("Queries");
            var owned = framework.CreateSubdirectory(Path.Combine(FeatureDirectory, "WeeklyAttendance"));
            const string reference = "class NewQuery { int EventId => WeeklyAttendanceEvent.Definition.EventId; }";
            File.WriteAllText(Path.Combine(shared.FullName, "NewQuery.cs"), reference);
            File.WriteAllText(Path.Combine(owned.FullName, "OwnedQuery.cs"), reference);

            var violations = FrameworkViolations(source.FullName, FrameworkFiles(framework.FullName),
                ["WeeklyAttendanceEvent"], [], []);
            Assert.Equal([$"{Path.Combine("Events", "Queries", "NewQuery.cs")}:1: WeeklyAttendanceEvent"], violations);
        }
        finally
        {
            source.Delete(recursive: true);
        }
    }

    private static IEnumerable<string> FrameworkFiles(string directory) =>
        Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories)
            .Where(file => Path.GetRelativePath(directory, file).Split(Path.DirectorySeparatorChar)[0] != FeatureDirectory);

    private static string[] FrameworkViolations(string source, IEnumerable<string> files, HashSet<string> concreteTypes,
        HashSet<string> typeKeys, HashSet<int> ids) =>
        files.SelectMany(file => ConcreteEventReferences(Parse(File.ReadAllText(file)), concreteTypes, typeKeys, ids)
            .Select(token => Location(source, file, token.GetLocation(), token.Text))).ToArray();

    [Fact]
    public void Concrete_declaration_frame_keys_and_IDs_are_rejected_even_when_aliased_or_written_in_hex()
    {
        var source = Parse("""
            using Attendance = WeeklyAttendanceEvent;
            var frame = new WeeklyAttendanceStateMessage(state);
            var route = "/weekly-attendance/settings";
            var key = "weekly-attendance";
            var id = 0x08_A0u;
            var limit = 1;
            if (change.EventId is 1) return;
            var idFromChange = change.EventId;
            if (idFromChange == 1) return;
            await lifecycle.ReconcileAsync(1, now, ct);
            new EventChange(EventId: 1, ExpectedRevision: 0, Action: "enable");
            // These are examples of managed events: WeeklyAttendanceEvent, 2208.
            """);
        Assert.Equal(["WeeklyAttendanceEvent", "WeeklyAttendanceStateMessage", "\"/weekly-attendance/settings\"",
            "\"weekly-attendance\"", "0x08_A0u", "1", "1", "1", "1"],
            ConcreteEventReferences(source, new HashSet<string> { "WeeklyAttendanceEvent", "WeeklyAttendanceStateMessage" },
                new HashSet<string> { "weekly-attendance" }, new HashSet<int> { 2208, 1 }).Select(token => token.Text));
        Assert.Equal(["Attendance"], ExtraNotificationProperties(typeof(EventSpecificNotice)));
    }

    [Fact]
    public void Production_has_one_period_rule_and_one_common_change_validator()
    {
        Assert.Equal([typeof(EventPeriodRuleService)], typeof(EventPeriodRuleService).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && typeof(IEventPeriodRuleService).IsAssignableFrom(type)));

        var root = SourceRoot();
        var violations = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .SelectMany(file =>
            {
                var tree = Parse(File.ReadAllText(file));
                // Exempt the owning types only, not other types in the same file.
                return CommonRuleCopies(tree).Select(node => Location(root, file, node.GetLocation(),
                    node.ToString().Split('\n')[0]));
            }).ToArray();
        Assert.True(violations.Length == 0, string.Join(Environment.NewLine, violations));
    }

    [Theory]
    [InlineData("bool Open(EventConfiguration c, DateTimeOffset now) => c.StartsAt <= now && c.EndsAt > now;")]
    [InlineData("bool Open(EventConfiguration c, DateTimeOffset now) { if (c is not { StartsAt: { } start, EndsAt: { } end }) return false; if (now < start) return false; return now.CompareTo(end) < 0; }")]
    [InlineData("void Check(EventChange change) { var title = change.Title.Trim(); if (title.Length > 80) throw new ArgumentException(); }")]
    [InlineData("void Check(EventConfiguration c) { if (c is { ShortName.Length: > 40 }) throw new ArgumentException(); }")]
    [InlineData("void Check(EventChange change) { ValidateText(change.StartNotice, 0, 200); }")]
    [InlineData("void Check(EventChange change) { if (change.StartsAt >= change.EndsAt) throw new ArgumentException(); }")]
    public void Common_rule_copies_are_rejected(string member) =>
        Assert.NotEmpty(CommonRuleCopies(Parse("class StandIn { " + member + " }")));

    [Fact]
    public void Domain_constraints_and_unrelated_display_rules_are_accepted()
    {
        Assert.Empty(CommonRuleCopies(Parse("""
            class StandIn
            {
                bool Changed(EventConfiguration c, DateTimeOffset start, DateTimeOffset end) =>
                    c.StartsAt != start || c.EndsAt != end;
                bool RoundEnded(JoustRound r, DateTimeOffset now) => now >= r.EndsAt;
                bool RoundFits(EventConfiguration c, JoustRound prior, DateTimeOffset start) =>
                    start < c.EndsAt && prior.StartsAt < start;
                bool MailTitleFits(MailInput input) => input.Title.Length <= 40;
            }
            """)));
    }

    private static IEnumerable<SyntaxToken> ConcreteEventReferences(SyntaxNode source, HashSet<string> concreteTypes,
        HashSet<string> typeKeys, HashSet<int> ids)
    {
        var eventIdAliases = AliasesOf(source, ["EventId", "eventId"]);
        foreach (var token in source.DescendantTokens())
        {
            if (token.IsKind(SyntaxKind.IdentifierToken) && concreteTypes.Contains(token.ValueText))
                yield return token;
            if (token.Parent is LiteralExpressionSyntax && token.Value is string literal
                && (typeKeys.Contains(literal) || literal.Split('/').Any(typeKeys.Contains)))
                yield return token;
            if (token.IsKind(SyntaxKind.NumericLiteralToken) && int.TryParse(token.Value?.ToString(), out var id)
                && ids.Contains(id) && (id > 7 || InEventIdPosition(token, eventIdAliases)))
                yield return token;
        }
    }

    // Protocol flags, revision increments and collection positions can share the smallest event IDs.
    private static bool InEventIdPosition(SyntaxToken token, HashSet<string> eventIdAliases)
    {
        foreach (var node in token.Parent!.Ancestors())
        {
            if (node is ArgumentSyntax { Parent: ArgumentListSyntax args } argument)
            {
                if (argument.NameColon?.Name.Identifier.ValueText.EndsWith("EventId", StringComparison.OrdinalIgnoreCase) == true)
                    return true;
                if (args.Arguments[0] != argument) return false;
                return args.Parent switch
                {
                    InvocationExpressionSyntax call => call.Expression.GetLastToken().ValueText is "Find" or "IsOpenAsync"
                        or "ReadConfigurationAsync" or "ReconcileAsync" or "AppliedAsync" or "ConfigurationAsync",
                    ObjectCreationExpressionSyntax create => create.Type.GetLastToken().ValueText is "EventChange" or "EventInfo"
                        or "ManagedEventEntry" or "ManagedEventDefinition" or "ManagedEventActivationChanged"
                        or "ManagedEventConfigurationChanged" or "ConfigurationChanged" or "ActivationChanged" or "EventSignal",
                    _ => false,
                };
            }

            if (node is StatementSyntax && node is not SwitchStatementSyntax) break;
            if (node is BinaryExpressionSyntax or IsPatternExpressionSyntax or SubpatternSyntax
                or SwitchExpressionSyntax or SwitchStatementSyntax or VariableDeclaratorSyntax or AssignmentExpressionSyntax
                && Identifiers(node).Any(name => eventIdAliases.Contains(name) || name.EndsWith("EventId", StringComparison.OrdinalIgnoreCase)))
                return true;
        }

        return false;
    }

    private static IEnumerable<SyntaxNode> CommonRuleCopies(SyntaxNode tree)
    {
        foreach (var member in tree.DescendantNodes().Where(node => node is BaseMethodDeclarationSyntax
            or LocalFunctionStatementSyntax or PropertyDeclarationSyntax or AccessorDeclarationSyntax or AnonymousFunctionExpressionSyntax))
        {
            var owner = member.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault()?.Identifier.ValueText;
            var startNames = AliasesOf(member, ["StartsAt"]);
            var endNames = AliasesOf(member, ["EndsAt"]);
            var comparisons = member.DescendantNodes().OfType<BinaryExpressionSyntax>().Where(comparison =>
                comparison.Kind() is SyntaxKind.LessThanExpression or SyntaxKind.LessThanOrEqualExpression
                    or SyntaxKind.GreaterThanExpression or SyntaxKind.GreaterThanOrEqualExpression).ToArray();
            // Benefit bounds and individual Hot Deal offers are independent of the managed event period.
            if (owner is not (nameof(EventPeriodRuleService) or nameof(ManagedEventConfigurationDomainService)
                or "GameplayBenefit" or "GameplayBenefitBatch" or "HotDealOffer") && ChecksBothBounds(comparisons, startNames, endNames))
                yield return member;

            if (owner == nameof(ManagedEventConfigurationDomainService)) continue;
            var names = Identifiers(member).ToHashSet(StringComparer.Ordinal);
            if (!names.Overlaps(["EventConfiguration", "EventChange", "ShortName", "StartNotice", "EndNotice"])) continue;
            var displayNames = AliasesOf(member, ["Title", "ShortName", "Description", "StartNotice", "EndNotice"]);
            if (member.DescendantNodes().Any(node => node switch
            {
                MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText == "Length"
                    && Identifiers(access.Expression).Any(displayNames.Contains),
                SubpatternSyntax pattern => Identifiers(pattern).Contains("Length") && Identifiers(pattern).Any(displayNames.Contains),
                InvocationExpressionSyntax call => Identifiers(call.ArgumentList).Any(displayNames.Contains)
                    && (call.Expression.GetLastToken().ValueText is "GetByteCount" or "Text"
                        || call.Expression.GetLastToken().ValueText.Contains("Validat", StringComparison.Ordinal)),
                _ => false,
            }))
                yield return member;
        }
    }

    private static bool ChecksBothBounds(BinaryExpressionSyntax[] comparisons, HashSet<string> startNames,
        HashSet<string> endNames)
    {
        var starts = ComparedBounds(comparisons, startNames, "StartsAt");
        var ends = ComparedBounds(comparisons, endNames, "EndsAt");
        // Starting a joust round before the activity ends and comparing it with a prior round's
        // start are two separate decisions, with different owners of the compared bounds.
        return starts.Count > 0 && ends.Count > 0
            && (starts.Contains("") || ends.Contains("") || starts.Overlaps(ends));
    }

    private static HashSet<string> ComparedBounds(BinaryExpressionSyntax[] comparisons, HashSet<string> names, string property)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in comparisons.SelectMany(comparison => comparison.DescendantNodes()).OfType<IdentifierNameSyntax>())
        {
            if (!names.Contains(node.Identifier.ValueText)) continue;
            found.Add(node.Parent is MemberAccessExpressionSyntax access && access.Name == node
                && node.Identifier.ValueText == property ? access.Expression.WithoutTrivia().ToString() : "");
        }
        return found;
    }

    private static HashSet<string> AliasesOf(SyntaxNode scope, string[] properties)
    {
        var names = properties.ToHashSet(StringComparer.Ordinal);
        foreach (var node in scope.DescendantNodes())
        {
            if (node is VariableDeclaratorSyntax { Initializer: { Value: var value } } variable
                && Identifiers(value).Any(names.Contains))
                names.Add(variable.Identifier.ValueText);
            if (node is SubpatternSyntax pattern && pattern.NameColon is { } name && names.Contains(name.Name.Identifier.ValueText))
                names.UnionWith(pattern.Pattern.DescendantNodes().OfType<SingleVariableDesignationSyntax>()
                    .Select(variable => variable.Identifier.ValueText));
        }
        return names;
    }

    private static IEnumerable<string> Identifiers(SyntaxNode node) =>
        node.DescendantTokens().Where(token => token.IsKind(SyntaxKind.IdentifierToken)).Select(token => token.ValueText);

    private static IEnumerable<string> ExtraNotificationProperties(Type notification) =>
        notification.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(member => member.MemberType is MemberTypes.Property or MemberTypes.Field
                && member.Name != nameof(EventsChanged.Reason))
            .Select(member => member.Name);

    private static SyntaxNode Parse(string source) => CSharpSyntaxTree.ParseText(source).GetRoot();

    private static string Location(string root, string file, Location location, string text) =>
        $"{Path.GetRelativePath(root, file)}:{location.GetLineSpan().StartLinePosition.Line + 1}: {text}";

    private static string SourceRoot()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "86JP.Server.slnx"))) root = root.Parent;
        Assert.NotNull(root);
        return Path.Combine(root.FullName, "src");
    }

    private sealed record EventSpecificNotice(EventRefreshReason Reason, bool Attendance);
}
