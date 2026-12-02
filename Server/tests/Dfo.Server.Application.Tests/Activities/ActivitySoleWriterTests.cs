using System.Reflection;
using System.Text.RegularExpressions;
using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.PrivateStore;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Raids;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Trade;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Application.Activities;
using static Dfo.Server.Abstractions.Activities.CharacterActivity;

namespace Dfo.Server.Application.Tests.Activities;

/// <summary>
/// The activity store is the only answer and each kind has one writer: the activity domain depends on no occupancy
/// owner, and the store's write members are called only by the owner each kind is pinned to, the departure's end of a
/// session excepted by name.
/// </summary>
[Trait("Category", "Unit")]
public sealed class ActivitySoleWriterTests
{
    private const string ActivitiesNamespace = "Dfo.Server.Application.Activities";

    /// <summary>
    /// The contracts and states of the occupancy owners the inventory names (O1 to O17), whether or not they write the
    /// store: the activity domain may reach none of them.
    /// </summary>
    private static readonly Type[] Owners =
    [
        typeof(IDungeonParticipationDomainService), typeof(Application.World.DungeonParticipationDomainService),
        typeof(IIllusionTowerDomainService), typeof(Application.World.IllusionTower.IllusionTowerDomainService),
        typeof(IBossTowerDomainService), typeof(Application.World.BossTower.BossTowerDomainService),
        typeof(IDungeonRunQueryDomainService), typeof(IDungeonRunDomainService), typeof(Application.World.DungeonRunStore),
        typeof(IPvpRoomQueryDomainService), typeof(IPvpRoomDomainService), typeof(Application.Pvp.PvpRoomDomainService),
        typeof(IPvpLobbyDomainService), typeof(Application.Sessions.PvpLobbyDomainService),
        typeof(IPlayerTradeDomainService), typeof(Application.Trade.PlayerTradeDomainService),
        typeof(IStreetAssaultInvitationDomainService), typeof(Application.Pvp.StreetAssaultInvitationDomainService),
        typeof(IStreetAssaultBattleDomainService), typeof(Application.Pvp.StreetAssaultBattleDomainService),
        typeof(IPrivateStoreQueryDomainService), typeof(IPrivateStoreDomainService), typeof(Application.PrivateStore.PrivateStoreDomainService),
        typeof(IExpertStoreDomainService), typeof(Application.Sessions.ExpertStoreDomainService),
        typeof(IAntonRaidDomainService), typeof(Application.Raids.AntonRaidDomainService),
        typeof(Application.Marriage.HousingState),
        typeof(Abstractions.Parties.IAuraPartyTeleportDomainService), typeof(Application.Parties.AuraPartyTeleportDomainService),
        typeof(Application.World.GuardianAltarRuntimeStore),
        typeof(IDungeonEntryIntentDomainService), typeof(Application.World.DungeonEntryIntentDomainService),
        typeof(ITournamentDungeonDomainService), typeof(Application.World.TournamentDungeonDomainService),
    ];

    /// <summary>What the activity domain may hold besides its own types, the activity contracts, values and the runtime.</summary>
    /// <remarks>The transaction is what the accessor hands out; the store finds a transaction's staged entries by it.</remarks>
    private static readonly HashSet<Type> Collaborators =
        [typeof(ISelectedSessionDomainService), typeof(IDomainTransactionAccessor), typeof(IDomainTransaction)];

    /// <summary>The one file each kind is written from: the owner whose state the kind mirrors.</summary>
    /// <remarks>
    /// A write names its kinds by <see cref="CharacterActivity"/> members; an owner that computes them first names the
    /// expression here, with the kinds it can stand for, and may then name no other kind anywhere in the file.
    /// </remarks>
    private static readonly Dictionary<string, Writer> Writers = new(StringComparer.Ordinal)
    {
        ["Dfo.Server.Application/World/DungeonParticipationDomainService.cs"] = new(Dungeon, new()
        {
            // The participation's mode, held, and the other two modes, dropped.
            ["held"] = Dungeon,
            ["CharacterActivity.Dungeon & ~held"] = Dungeon,
        }),
        ["Dfo.Server.Application/World/IllusionTower/IllusionTowerDomainService.cs"] = new(IllusionTowerSeat),
        ["Dfo.Server.Application/World/BossTower/BossTowerDomainService.cs"] = new(BossTowerSeat),
        ["Dfo.Server.Application/World/DungeonRunStore.cs"] = new(OrdinaryRun),
        ["Dfo.Server.Application/Pvp/PvpRoomDomainService.cs"] = new(DuelSeat | PracticeDuelSeat, new()
        {
            // Both seat kinds, the ones a practice room holds or an ordinary room holds, and the rest.
            ["seats"] = DuelSeat | PracticeDuelSeat,
            ["held"] = DuelSeat | PracticeDuelSeat,
            ["seats & ~held"] = DuelSeat | PracticeDuelSeat,
        }),
        ["Dfo.Server.Application/Trade/PlayerTradeDomainService.cs"] = new(TradeUnaccepted | TradeAccepted, new()
        {
            // The trade kind a side holds, and the other one.
            ["held"] = TradeUnaccepted | TradeAccepted,
            ["dropped"] = TradeUnaccepted | TradeAccepted,
        }),
        ["Dfo.Server.Application/Pvp/StreetAssaultInvitationDomainService.cs"] = new(CharacterActivity.StreetAssaultInvitation),
        ["Dfo.Server.Application/Pvp/StreetAssaultBattleDomainService.cs"] = new(CharacterActivity.StreetAssaultBattle),
        ["Dfo.Server.Application/PrivateStore/PrivateStoreDomainService.cs"] = new(PrivateStall),
        ["Dfo.Server.Application/Sessions/ExpertStoreDomainService.cs"] = new(ExpertStoreOfSession | ExpertStoreOfCharacter),
        ["Dfo.Server.Application/Raids/AntonRaidDomainService.cs"] = new(RaidRecruitment),
    };

    /// <summary>The departure's end, which ends every entry a session holds whoever wrote it; the only other writer.</summary>
    private const string SessionEnd = "Dfo.Server.Application/Sessions/Lifecycle/SessionDepartureCoordinator.cs";

    private const string StoreFile = "Dfo.Server.Application/Activities/CharacterActivityStore.cs";

    [Fact]
    public void The_activity_domain_depends_on_the_store_and_the_session_directory_and_on_no_occupancy_owner()
    {
        var types = typeof(CharacterActivityStore).Assembly.GetTypes().Where(type => type.Namespace == ActivitiesNamespace).ToArray();
        Assert.Contains(typeof(CharacterActivityStore), types);
        Assert.Contains(typeof(CharacterActivityReading), types);
        Assert.Contains(typeof(CharacterActivityQuery), types);
        Assert.Contains(typeof(CharacterActivityAdmission), types);
        Assert.Contains(typeof(PartyAdmissionDomainService), types);

        // The scan reads constructors and fields: it meets the collaborators the domain does take.
        var held = types.SelectMany(Dependencies).SelectMany(Leaves).ToHashSet();
        Assert.Contains(typeof(CharacterActivityStore), held);
        Assert.Contains(typeof(ISelectedSessionDomainService), held);
        Assert.Contains(typeof(IDomainTransactionAccessor), held);
        Assert.Contains(typeof(ICharacterActivityAdmission), held);

        Assert.Empty(DependencyViolations(types));
    }

    [Fact]
    public void An_activity_type_taking_or_holding_an_owner_is_refused()
    {
        Assert.All(Owners, owner => Assert.False(Allowed(owner), $"{owner.Name} is an occupancy owner"));

        var taking = Assert.Single(DependencyViolations([typeof(TakesAnOwner)]));
        Assert.Contains(nameof(IDungeonParticipationDomainService), taking);
        Assert.Contains("occupancy owner", taking);
        var holding = Assert.Single(DependencyViolations([typeof(HoldsOwners)]));
        Assert.Contains(nameof(IAntonRaidDomainService), holding);
        Assert.Empty(DependencyViolations([typeof(TakesTheStore)]));
    }

    [Fact]
    public void Each_kind_is_written_only_by_its_owner_and_a_session_ends_only_in_the_departure()
    {
        // Each kind has one writer, and every kind has one.
        var pinned = None;
        foreach (var writer in Writers.Values)
        {
            Assert.Equal(None, pinned & writer.Kinds);
            pinned |= writer.Kinds;
        }
        Assert.Equal(CharacterActivityReading.All, pinned);

        var scan = Scan(ProductionSources());

        Assert.Empty(scan.Violations);
        // Every owner the table names was found writing exactly its kinds, and the departure ending a session.
        Assert.Equal(Writers.Keys.Order(StringComparer.Ordinal), scan.Written.Keys.Order(StringComparer.Ordinal));
        Assert.All(Writers, writer => Assert.Equal(writer.Value.Kinds, scan.Written[writer.Key]));
        Assert.Equal(new[] { SessionEnd }, scan.Ending);
        Assert.True(scan.Calls >= 25, $"Only {scan.Calls} store writes were found.");
    }

    [Fact]
    public void A_write_of_another_kind_outside_its_owner_or_unnamed_is_refused()
    {
        var sources = ProductionSources();

        // An owner writing a kind another owner is pinned to.
        const string battles = "Dfo.Server.Application/Pvp/StreetAssaultBattleDomainService.cs";
        var violation = Assert.Single(Scan(With(sources, battles,
            "    private void Stray(SelectedSessionIdentity session) => activities.Hold(CharacterActivity.TradeAccepted, session, ActivityWrite.Immediate);\n")).Violations);
        Assert.Contains(battles, violation);
        Assert.Contains(nameof(TradeAccepted), violation);

        // A file the table does not name, writing through the store it holds.
        const string reading = "Dfo.Server.Application/Activities/CharacterActivityReading.cs";
        violation = Assert.Single(Scan(With(sources, reading,
            "    private void Stray(CharacterId character) => store.Drop(CharacterActivity.DuelSeat, character, ActivityWrite.Immediate);\n")).Violations);
        Assert.Contains(reading, violation);

        // Kinds the scan cannot tell: an expression the owner's entry does not name.
        const string runs = "Dfo.Server.Application/World/DungeonRunStore.cs";
        violation = Assert.Single(Scan(With(sources, runs,
            "    private void Stray(CharacterActivity kinds, CharacterId character) => this.activities.Hold(kinds, character, null, ActivityWrite.Immediate);\n")).Violations);
        Assert.Contains("kinds", violation);

        // A session ended anywhere but in the departure.
        const string stalls = "Dfo.Server.Application/PrivateStore/PrivateStoreDomainService.cs";
        violation = Assert.Single(Scan(With(sources, stalls,
            "    private void Stray(SelectedSessionIdentity owner) => activities.EndSession(owner);\n")).Violations);
        Assert.Contains(nameof(CharacterActivityStore.EndSession), violation);

        // An owner whose named expressions could stand for a kind it names elsewhere.
        const string rooms = "Dfo.Server.Application/Pvp/PvpRoomDomainService.cs";
        violation = Assert.Single(Scan(With(sources, rooms, "    private const CharacterActivity Stray = CharacterActivity.RaidRecruitment;\n")).Violations);
        Assert.Contains(nameof(RaidRecruitment), violation);
    }

    [Fact]
    public void The_departure_ending_a_session_is_permitted_by_name()
    {
        var sources = ProductionSources();
        Assert.Contains(".EndSession(", sources[SessionEnd], StringComparison.Ordinal);

        var scan = Scan(new Dictionary<string, string>(StringComparer.Ordinal) { [SessionEnd] = sources[SessionEnd] });
        Assert.Empty(scan.Violations);
        Assert.Equal(new[] { SessionEnd }, scan.Ending);
    }

    // ---- The dependency guard ----

    private static IReadOnlyList<string> DependencyViolations(IEnumerable<Type> types) =>
    [
        .. types.SelectMany(type => Dependencies(type).SelectMany(Leaves).Where(leaf => !Allowed(leaf)).Distinct()
            .Select(leaf => $"{type.FullName} depends on {leaf.FullName}{(Owners.Contains(leaf) ? ", an occupancy owner" : "")}")),
    ];

    /// <summary>The types a type's constructors take and its fields hold.</summary>
    private static IEnumerable<Type> Dependencies(Type type)
    {
        const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        return type.GetConstructors(all).SelectMany(constructor => constructor.GetParameters()).Select(parameter => parameter.ParameterType)
            .Concat(type.GetFields(all).Select(field => field.FieldType));
    }

    /// <summary>A type and every type it is built from: element types and generic arguments.</summary>
    private static IEnumerable<Type> Leaves(Type type)
    {
        if (type.HasElementType) return Leaves(type.GetElementType()!);
        if (!type.IsGenericType) return [type];
        return [type.GetGenericTypeDefinition(), .. type.GetGenericArguments().SelectMany(Leaves)];
    }

    private static bool Allowed(Type type) =>
        type.IsGenericParameter
        || Collaborators.Contains(type)
        || type.Namespace is { } name && (name == "System" || name.StartsWith("System.", StringComparison.Ordinal)
            || name == ActivitiesNamespace || name == typeof(CharacterActivity).Namespace
            || name == "Dfo.Server.Data" || name.StartsWith("Dfo.Server.Data.", StringComparison.Ordinal));

    private sealed class TakesAnOwner(IDungeonParticipationDomainService owner)
    {
        public object Owner => owner;
    }

    private sealed class HoldsOwners
    {
        public readonly Dictionary<int, IAntonRaidDomainService[]> Raids = [];
    }

    private sealed class TakesTheStore(CharacterActivityStore store, ISelectedSessionDomainService sessions)
    {
        public object[] Held => [store, sessions];
    }

    // ---- The writer guard ----

    private sealed record Writer(CharacterActivity Kinds, Dictionary<string, CharacterActivity>? Named = null);

    private sealed record WriteScan(IReadOnlyList<string> Violations, IReadOnlyDictionary<string, CharacterActivity> Written,
        IReadOnlyList<string> Ending, int Calls);

    private static readonly Regex Declared = new(@"\bCharacterActivityStore\??\s+(\w+)", RegexOptions.Compiled);
    private static readonly Regex Resolved = new(@"\bvar\s+(\w+)\s*=[^;]*\bCharacterActivityStore\b", RegexOptions.Compiled);
    private static readonly Regex Call = new(@"\b(\w+)\s*\.\s*(Hold|Drop|EndSession)\s*\(", RegexOptions.Compiled);
    private static readonly Regex Named = new(@"\bCharacterActivity\.(\w+)", RegexOptions.Compiled);
    private static readonly Regex Literal = new(@"^[\s()|&~]*CharacterActivity\.\w+(?:[\s()|&~]+CharacterActivity\.\w+)*[\s()]*$", RegexOptions.Compiled);

    /// <summary>
    /// Every call of a store write member: a <c>Hold</c>, <c>Drop</c> or <c>EndSession</c> on a name the file declares as
    /// the store, or a <c>Hold</c> or <c>Drop</c> told how to write (an <see cref="ActivityWrite"/>) on any name.
    /// </summary>
    /// <remarks>
    /// <para>Comment lines are skipped. The kinds are the write's first argument, read as written.</para>
    /// <para>
    /// Known gaps, since the scan reads text one file at a time: a name declared as the store in another file, such as
    /// the store field an owner's main file declares and its partial files use, is not known as the store, so a write
    /// on it is seen only when an <c>ActivityWrite.</c> literal is among its arguments; one whose write mode comes in a
    /// variable, and any <c>EndSession</c> on it, goes unseen. A write call in a comment after code on the same line,
    /// or inside a block comment, is read as code.
    /// </para>
    /// </remarks>
    private static WriteScan Scan(IReadOnlyDictionary<string, string> sources)
    {
        var violations = new List<string>();
        var written = new Dictionary<string, CharacterActivity>(StringComparer.Ordinal);
        var ending = new List<string>();
        var calls = 0;
        foreach (var (path, raw) in sources.OrderBy(source => source.Key, StringComparer.Ordinal))
        {
            if (path == StoreFile) continue;
            var text = Code(raw);
            var stores = Declared.Matches(text).Select(match => match.Groups[1].Value)
                .Concat(Resolved.Matches(text).Select(match => match.Groups[1].Value)).ToHashSet(StringComparer.Ordinal);
            Writers.TryGetValue(path, out var writer);
            foreach (Match call in Call.Matches(text))
            {
                var member = call.Groups[2].Value;
                var arguments = Arguments(text, call.Index + call.Length);
                if (!stores.Contains(call.Groups[1].Value)
                    && (member == nameof(CharacterActivityStore.EndSession) || !arguments.Any(argument => argument.Contains("ActivityWrite.", StringComparison.Ordinal))))
                    continue;
                calls++;
                var line = text[..call.Index].Count(character => character == '\n') + 1;
                if (member == nameof(CharacterActivityStore.EndSession))
                {
                    if (path == SessionEnd) ending.Add(path);
                    else violations.Add($"{path}:{line} calls {nameof(CharacterActivityStore.EndSession)}, which only the departure may.");
                    continue;
                }
                if (writer is null)
                {
                    violations.Add($"{path}:{line} writes the activity store but owns no kind.");
                    continue;
                }
                var expression = Regex.Replace(arguments[0], @"\s+", " ").Trim();
                CharacterActivity kinds;
                if (Literal.IsMatch(expression)) kinds = KindsNamed(expression);
                else if (writer.Named?.TryGetValue(expression, out var named) == true) kinds = named;
                else
                {
                    violations.Add($"{path}:{line} writes kinds \"{expression}\", which name no kind the guard can tell.");
                    continue;
                }
                if ((kinds & ~writer.Kinds) is var stray and not None)
                    violations.Add($"{path}:{line} writes {stray}, which is not this owner's to write.");
                written[path] = written.GetValueOrDefault(path) | (kinds & writer.Kinds);
            }
            // A computed write stands for what its file names: it may name only its own kinds.
            if (writer?.Named is not null && (KindsNamed(text) & ~writer.Kinds) is var foreign and not None)
                violations.Add($"{path} names {foreign}, which its computed writes could stand for.");
        }
        return new(violations, written, ending, calls);
    }

    private static CharacterActivity KindsNamed(string text) =>
        Named.Matches(text).Select(match => Enum.Parse<CharacterActivity>(match.Groups[1].Value)).Aggregate(None, (kinds, kind) => kinds | kind);

    /// <summary>The call's arguments, split at its own commas, from just after its opening parenthesis.</summary>
    private static List<string> Arguments(string text, int start)
    {
        var arguments = new List<string>();
        var depth = 0;
        var from = start;
        for (var at = start; at < text.Length; at++)
        {
            switch (text[at])
            {
                case '(' or '[' or '{':
                    depth++;
                    break;
                case ')' or ']' or '}' when depth > 0:
                    depth--;
                    break;
                case ')':
                    arguments.Add(text[from..at]);
                    return arguments;
                case ',' when depth == 0:
                    arguments.Add(text[from..at]);
                    from = at + 1;
                    break;
            }
        }
        throw new InvalidOperationException("A store write call has no closing parenthesis.");
    }

    /// <summary>The source without comment lines, so a write quoted in a comment is not a write.</summary>
    private static string Code(string source) => string.Join('\n', source.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n')
        .Select(line => line.TrimStart().StartsWith("//", StringComparison.Ordinal) ? "" : line));

    /// <summary><paramref name="sources"/> with <paramref name="member"/> added inside the last type of <paramref name="path"/>.</summary>
    private static Dictionary<string, string> With(IReadOnlyDictionary<string, string> sources, string path, string member)
    {
        var copy = new Dictionary<string, string>(sources, StringComparer.Ordinal);
        var text = copy[path].TrimEnd();
        Assert.EndsWith("}", text, StringComparison.Ordinal);
        copy[path] = text[..^1] + member + "}\n";
        return copy;
    }

    private static Dictionary<string, string> ProductionSources()
    {
        var source = Path.Combine(Repository(), "Server", "src");
        var files = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories))
        {
            var path = Path.GetRelativePath(source, file).Replace('\\', '/');
            if (path.Contains("/bin/", StringComparison.Ordinal) || path.Contains("/obj/", StringComparison.Ordinal)) continue;
            files[path] = File.ReadAllText(file);
        }
        Assert.Contains(StoreFile, files.Keys);
        Assert.All(Writers.Keys.Append(SessionEnd), path => Assert.Contains(path, files.Keys));
        return files;
    }

    private static string Repository()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (Directory.Exists(Path.Combine(directory.FullName, "Server", "src"))) return directory.FullName;
        throw new DirectoryNotFoundException("The activity writer guard requires the repository checkout.");
    }
}
