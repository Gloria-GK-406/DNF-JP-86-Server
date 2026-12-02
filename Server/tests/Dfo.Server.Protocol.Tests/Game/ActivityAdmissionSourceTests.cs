using System.Text.RegularExpressions;
using Xunit.Abstractions;

namespace Dfo.Server.Protocol.Tests.Game;

/// <summary>
/// Whether a character is busy with a conflicting activity is answered in Application, through the activity admission
/// table behind a domain service; a Protocol command only maps that answer to its reply (spec-005 RQ-009). Protocol
/// production sources therefore ask an occupancy owner about its own holding only in the listed files, each pinned to
/// how many such questions it holds and filed under the use that keeps it outside admission: routing, projection
/// content, the owner's own flow, or a premise that requires being in the activity.
/// </summary>
/// <remarks>
/// <para>The scan reads raw text with comments blanked, for three shapes:</para>
/// <list type="bullet">
/// <item><b>OwnerQuery</b>: a member access to <c>IsSeated</c>, <c>FindSeated</c>, <c>IsRecruitingMember</c> or
/// <c>HasOpenStore</c>, called or passed as a method group. Only the duel room, Anton raid and expert store owners
/// declare these names, so no receiver is resolved.</item>
/// <item><b>HolderLookup</b>: <c>Find</c> on a receiver the sources declare with the trade, private stall or street
/// assault owner type.</item>
/// <item><b>RunPresence</b>: a dungeon run lookup tested only for being there (<c>is null</c>, <c>is not null</c>,
/// <c>== null</c>, <c>!= null</c>, <c>is { }</c>, <c>is not { }</c>) on a receiver declared with an
/// <c>IDungeonRun*DomainService</c> type. That is the shape the removed party run refusal took. Reading the run's
/// state (<c>?.RunId ==</c>, <c>is { Layout... }</c>) is the run's own flow or routing and does not match; a run held
/// in a local and tested later escapes the scan, as every presence test inside the run's own commands would
/// otherwise have to be listed.</item>
/// </list>
/// <para>Injection alone is not scanned: an injected owner judges nothing until asked, and the receivers that count are
/// exactly the names the sources inject with the owner types.</para>
/// <para>Division of labour: <c>DungeonOwnerRoutingSourceTests</c> already pins every Protocol lookup of the occupancy
/// registry (<c>IDungeonParticipationDomainService.Find</c>) and of the two towers (<c>Find</c>, <c>IsInTower</c>), so
/// dungeon placements and tower seats are left to it and not repeated here.</para>
/// </remarks>
[Trait("Category", "Unit")]
public sealed class ActivityAdmissionSourceTests(ITestOutputHelper output)
{
    private enum Shape
    {
        OwnerQuery,
        HolderLookup,
        RunPresence,
    }

    /// <summary>Why a listed question stays outside the admission table.</summary>
    private enum Use
    {
        /// <summary>Chooses a handler or an audience by where the character is.</summary>
        Routing,
        /// <summary>Decides what a frame says.</summary>
        Projection,
        /// <summary>The owner's own command, or the run's own flow, asking about the owner's own holding.</summary>
        OwnerFlow,
        /// <summary>Requires being in the activity; not a refusal for being in another (spec-005 RQ-005).</summary>
        Premise,
    }

    private sealed record Site(Shape Shape, string Path, int Count, Use Use, string Reason);

    private const string PartyCommands = "Game/Party/PartyProtocolCommands.cs";

    private static readonly IReadOnlyList<Site> Allowed =
    [
        new(Shape.OwnerQuery, "Game/AntonRaid/AntonRaidCommand.cs", 2, Use.OwnerFlow,
            "the raid's own commands: resolving a departing member and the ticket request ask raid membership of the raid itself"),
        new(Shape.OwnerQuery, "Game/ExpertJobs/ExpertStoreSlice.cs", 1, Use.OwnerFlow,
            "closing: a visitor without an open store of its own leaves, an owner closes"),
        new(Shape.OwnerQuery, "Game/PvpBattle/PvpBattleCommands.cs", 3, Use.OwnerFlow,
            "duel battle commands read the seat's admission and match inside the duel room's own flow"),
        new(Shape.OwnerQuery, "Game/PvpRoom/PvpRoomCommands.cs", 1, Use.OwnerFlow,
            "duel room commands act on the room the actor sits in"),
        new(Shape.OwnerQuery, "Game/PvpDailyMission/PvpDailyHealthReport.cs", 1, Use.Premise,
            "a skill report counts toward the daily mission only from a fighting matchmaking room"),
        new(Shape.OwnerQuery, "Game/PvpTotalMatchTeam/PvpTotalMatchCandidateProjection.cs", 2, Use.Projection,
            "team match candidates are projected from the room the session sits in"),

        new(Shape.HolderLookup, "Game/MoveItemSpace/GameMoveTradeItem.cs", 1, Use.OwnerFlow,
            "moving an item into the actor's own accepted trade"),
        new(Shape.HolderLookup, "Game/Party/PeerTradeCommands.cs", 1, Use.OwnerFlow,
            "answering the actor's own pending trade invitation"),
        new(Shape.HolderLookup, "Game/Trade/GameSetTradeStateCommandHandler.cs", 1, Use.OwnerFlow,
            "advancing the actor's own trade"),
        new(Shape.HolderLookup, "Game/StreetAssault/StreetAssaultBattleCommands.cs", 1, Use.OwnerFlow,
            "street assault reports act on the actor's own battle"),
        new(Shape.HolderLookup, "Game/PrivateStore/GamePrivateStoreCommand.cs", 1, Use.Premise,
            "a visit requires the owner's displayed stall (Q16, outside the table)"),

        new(Shape.RunPresence, "Game/GuildVolunteers/GameGuildVolunteerCommandHandler.cs", 1, Use.Premise,
            "a volunteer use requires the actor's run and passes it on (Q12, outside the table)"),
        new(Shape.RunPresence, "Game/TutorialLevelUp/TutorialLevelUpSlice.cs", 1, Use.Premise,
            "the tutorial level up requires being in a run (Q18, outside the table)"),
        new(Shape.RunPresence, "Game/GamePartyTransitionCommandHandler.Stages.cs", 1, Use.OwnerFlow,
            "departure: the leaving member's run ended, so the departure projection follows"),
        new(Shape.RunPresence, "Game/AntonRaid/AntonRaidDeadlines.cs", 1, Use.OwnerFlow,
            "raid member departure: only a member the run no longer holds returns to town"),
        new(Shape.RunPresence, "Game/CardReward/GameCardCommandHandler.cs", 2, Use.OwnerFlow,
            "card rewards act on the actor's own run"),
        new(Shape.RunPresence, "Game/CharacterDeath/GameUseRevivalCoinCommandHandler.cs", 1, Use.OwnerFlow,
            "a revival coin is spent inside the payer's own run"),
        new(Shape.RunPresence, "Game/GroundPickup/GameGetItemCommandHandler.EpicLoot.cs", 1, Use.OwnerFlow,
            "an epic loot ballot belongs to the actor's own run"),
        new(Shape.RunPresence, "Game/StateSynchronization/LostLandCompletionCommands.cs", 1, Use.OwnerFlow,
            "lost land completion is delivered to the sessions the completed run still holds"),
        new(Shape.RunPresence, "Game/QuestCompletion/GameFinishQuestCommand.cs", 1, Use.Routing,
            "quest completion appearance: the audience includes the peers of the actor's run"),
        new(Shape.RunPresence, "Game/CardReward/DungeonCardSelectionProjection.cs", 1, Use.Projection,
            "card selection frames go to the frozen members their run still holds"),
        new(Shape.RunPresence, "Game/DungeonClearCommandProjection.cs", 1, Use.Projection,
            "clear frames go to the frozen members their run still holds"),
        new(Shape.RunPresence, "Game/DungeonTownReturnProjection.cs", 1, Use.Projection,
            "the town is projected only to a session no run holds"),
        new(Shape.RunPresence, "Game/GuardianAltar/GameGuardianAltarCommand.cs", 1, Use.Projection,
            "the reply carries the altar state of the actor's run"),
        new(Shape.RunPresence, "Game/LevelUpTicket/LevelUpTicketSlice.cs", 1, Use.Projection,
            "the town user state frame is sent only outside a run"),
    ];

    [Fact]
    public void Protocol_sources_ask_occupancy_owners_only_where_listed()
    {
        var files = ProductionSources();
        output.WriteLine($"scanned source files: {files.Count}");
        Assert.True(files.Count > 500, $"the scan found only {files.Count} files");
        Assert.Contains(PartyCommands, files.Keys);
        Assert.Contains("Game/PvpRoom/PvpRoomCommands.cs", files.Keys);
        var receivers = Receivers(Code(files));
        Assert.Contains("runs", receivers.Runs);
        Assert.Contains("trades", receivers.Holders);

        var hits = Hits(files);
        foreach (var hit in hits)
        {
            var site = Allowed.FirstOrDefault(site => site.Shape == hit.Shape && site.Path == hit.Path);
            output.WriteLine($"{hit.Shape} {hit.Path}:{hit.Line}: {(site is null ? "NOT LISTED" : $"{site.Use}, {site.Reason}")}");
        }
        var violations = Violations(files);

        Assert.True(violations.Count == 0, string.Join("\n", violations));
    }

    [Fact]
    public void The_listed_sites_alone_are_clean()
    {
        Assert.Empty(Violations(Listed()));
    }

    [Fact]
    public void Reinstating_the_party_run_refusal_in_the_party_commands_is_named()
    {
        var files = ProductionSources();
        files[PartyCommands] += """

            internal static class PartyRunAdmission
            {
                public static bool Refusal(IDungeonRunQueryDomainService runs, CharacterId first, CharacterId second) =>
                    runs.Find(first) is not null || runs.Find(second) is not null;
            }
            """;

        var violations = Violations(files);

        Assert.Equal(2, violations.Count);
        Assert.All(violations, violation => Assert.Matches(@"^Game/Party/PartyProtocolCommands\.cs:\d+ RunPresence is not listed", violation));
    }

    [Fact]
    public void Each_shape_in_an_unlisted_file_is_named()
    {
        var files = Listed();
        files["Game/Party/Seat.cs"] = "if (rooms.IsSeated(inviter.CharacterId) || rooms?.FindSeated(target.CharacterId) is not null) return;";
        files["Game/Party/Raid.cs"] = "if (members.Any(raids.IsRecruitingMember)) return;";
        files["Game/Party/Store.cs"] = "if (expertStores.HasOpenStore(actor)) return;";
        files["Game/Party/Trade.cs"] = "if (trades.Find(actor) is { Accepted: true }) return;";
        files["Game/Party/Stall.cs"] = "if (storeQuery.Find(actor.CharacterId) is not null) return;";
        files["Game/Party/Battle.cs"] = "if (battles?.Find(actor) is { } battle) return;";
        files["Game/Party/Run.cs"] = """
            if (runs.Find(a.CharacterId) != null) return;
            if (runs?.Find(b.CharacterId) is { }) return;
            if (runs.Find(Of(c)) is not { } run) return;
            """;

        var violations = Violations(files);

        Assert.Equal(10, violations.Count);
        Assert.Equal(2, violations.Count(violation => violation.StartsWith("Game/Party/Seat.cs:1 OwnerQuery is not listed", StringComparison.Ordinal)));
        Assert.Contains("Game/Party/Raid.cs:1 OwnerQuery is not listed; ask the activity admission in Application", violations);
        Assert.Contains("Game/Party/Store.cs:1 OwnerQuery is not listed; ask the activity admission in Application", violations);
        Assert.Contains("Game/Party/Trade.cs:1 HolderLookup is not listed; ask the activity admission in Application", violations);
        Assert.Contains("Game/Party/Stall.cs:1 HolderLookup is not listed; ask the activity admission in Application", violations);
        Assert.Contains("Game/Party/Battle.cs:1 HolderLookup is not listed; ask the activity admission in Application", violations);
        Assert.Contains("Game/Party/Run.cs:1 RunPresence is not listed; ask the activity admission in Application", violations);
        Assert.Contains("Game/Party/Run.cs:2 RunPresence is not listed; ask the activity admission in Application", violations);
        Assert.Contains("Game/Party/Run.cs:3 RunPresence is not listed; ask the activity admission in Application", violations);
    }

    [Fact]
    public void A_listed_file_holding_one_more_or_one_fewer_is_named()
    {
        const string path = "Game/PvpRoom/PvpRoomCommands.cs";
        var more = Listed();
        more[path] += "\nif (rooms.IsSeated(target.CharacterId)) return;";
        var fewer = Listed();
        fewer[path] = "internal sealed class PvpRoomCommands { }";
        var otherShape = Listed();
        otherShape[path] += "\nif (runs.Find(actor.CharacterId) is null) return;";

        Assert.Equal($"{path} holds 2 OwnerQuery, pinned 1", Assert.Single(Violations(more)));
        Assert.Equal($"{path} holds 0 OwnerQuery, pinned 1", Assert.Single(Violations(fewer)));
        Assert.Equal($"{path}:2 RunPresence is not listed; ask the activity admission in Application", Assert.Single(Violations(otherShape)));
    }

    [Fact]
    public void Comments_declarations_run_state_and_registry_lookups_are_not_admission_questions()
    {
        var files = Listed();
        files["Game/Party/Other.cs"] = """
            /// <summary>Unlike <c>rooms.IsSeated(character)</c>, asks the admission.</summary>
            internal sealed class Other(IPvpRoomQueryDomainService rooms, IDungeonRunQueryDomainService runs)
            {
                public bool IsSeated(CharacterId character) => false;
                public void Act(SelectedSessionIdentity session, DungeonRunId id)
                {
                    // if (runs.Find(session.CharacterId) is not null) return;
                    /* trades.Find(session) */
                    if (runs.Find(session.CharacterId)?.RunId == id) return;
                    if (runs.Find(session.CharacterId) is { Layout.Mode: DungeonRunMode.Guardian } guardian) return;
                    var run = runs.Find(session.CharacterId);
                    if (participation.Find(session.CharacterId) is not null) return;
                    if (raids.Find(channel, id) is { } raid) return;
                    if (admission.SeatConflict(session, session) is not null) return;
                }
            }
            """;

        Assert.Empty(Violations(files));
    }

    private sealed record Hit(Shape Shape, string Path, int Line);

    private sealed record ReceiverNames(IReadOnlyList<string> Runs, IReadOnlyList<string> Holders);

    private static readonly Regex OwnerQuery = new(@"\.\s*(?:IsSeated|FindSeated|IsRecruitingMember|HasOpenStore)\b",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex RunReceiver = new(@"\bIDungeonRun\w*DomainService\s*\??\s+(\w+)\b(?!\s*[(<])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex HolderReceiver = new(
        @"\b(?:IPlayerTradeDomainService|IPrivateStore(?:Query)?DomainService|IStreetAssault(?:Invitation|Battle)DomainService)\s*\??\s+(\w+)\b(?!\s*[(<])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>One nesting level of parentheses inside the lookup's arguments.</summary>
    private const string Arguments = @"\((?:[^()]|\([^()]*\))*\)";

    private const string Presence = @"\s*(?:\bis\s+(?:not\s+)?(?:null\b|\{\s*\})|[!=]=\s*null\b)";

    private static IReadOnlyList<Hit> Hits(IReadOnlyDictionary<string, string> files)
    {
        var code = Code(files);
        var receivers = Receivers(code);
        var patterns = new (Shape Shape, Regex? Pattern)[]
        {
            (Shape.OwnerQuery, OwnerQuery),
            (Shape.HolderLookup, Call(receivers.Holders, @"Find\b")),
            (Shape.RunPresence, Call(receivers.Runs, @"Find\s*" + Arguments + Presence)),
        };
        var hits = new List<Hit>();
        foreach (var (path, text) in code.OrderBy(file => file.Key, StringComparer.Ordinal))
            foreach (var (shape, pattern) in patterns)
            {
                if (pattern is null) continue;
                foreach (Match match in pattern.Matches(text))
                    hits.Add(new(shape, path, 1 + text.AsSpan(0, match.Index).Count('\n')));
            }
        return hits;
    }

    private static List<string> Violations(IReadOnlyDictionary<string, string> files)
    {
        var hits = Hits(files);
        var violations = hits
            .Where(hit => !Allowed.Any(site => site.Shape == hit.Shape && site.Path == hit.Path))
            .Select(hit => $"{hit.Path}:{hit.Line} {hit.Shape} is not listed; ask the activity admission in Application")
            .ToList();
        foreach (var site in Allowed)
        {
            var found = hits.Count(hit => hit.Shape == site.Shape && hit.Path == site.Path);
            if (found != site.Count) violations.Add($"{site.Path} holds {found} {site.Shape}, pinned {site.Count}");
        }
        return violations;
    }

    private static ReceiverNames Receivers(IReadOnlyDictionary<string, string> code)
    {
        static string[] Names(IEnumerable<string> texts, Regex receiver) =>
            texts.SelectMany(text => receiver.Matches(text).Select(match => match.Groups[1].Value))
                .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        return new(Names(code.Values, RunReceiver), Names(code.Values, HolderReceiver));
    }

    /// <summary>A member access on any of the receivers, or none when no source declares one.</summary>
    private static Regex? Call(IReadOnlyList<string> receivers, string member) =>
        receivers.Count == 0 ? null
            : new Regex(@"\b(?:" + string.Join('|', receivers) + @")\s*\??\s*\.\s*" + member, RegexOptions.CultureInvariant);

    private static Dictionary<string, string> Code(IReadOnlyDictionary<string, string> files) =>
        files.ToDictionary(file => file.Key, file => WithoutComments(file.Value), StringComparer.Ordinal);

    /// <summary>Blanks comments to spaces, keeping line breaks and string literals in place.</summary>
    private static string WithoutComments(string text)
    {
        var result = text.Replace("\r\n", "\n", StringComparison.Ordinal).ToCharArray();
        var i = 0;
        while (i < result.Length)
        {
            if (result[i] == '/' && i + 1 < result.Length && result[i + 1] == '/')
            {
                while (i < result.Length && result[i] != '\n') result[i++] = ' ';
            }
            else if (result[i] == '/' && i + 1 < result.Length && result[i + 1] == '*')
            {
                var close = new string(result).IndexOf("*/", i + 2, StringComparison.Ordinal);
                var end = close < 0 ? result.Length : close + 2;
                for (; i < end; i++) if (result[i] != '\n') result[i] = ' ';
            }
            else if (result[i] == '\'')
            {
                i += result[Math.Min(i + 1, result.Length - 1)] == '\\' ? 1 : 0;
                var close = Array.IndexOf(result, '\'', Math.Min(i + 2, result.Length - 1));
                i = close < 0 ? result.Length : close + 1;
            }
            else if (result[i] == '"')
            {
                i = SkipString(result, i);
            }
            else i++;
        }
        return new string(result);
    }

    private static int SkipString(char[] text, int open)
    {
        var verbatim = open > 0 && (text[open - 1] == '@' || open > 1 && text[open - 2] == '@' && text[open - 1] == '$');
        if (open + 2 < text.Length && text[open + 1] == '"' && text[open + 2] == '"')
        {
            var raw = new string(text).IndexOf("\"\"\"", open + 3, StringComparison.Ordinal);
            return raw < 0 ? text.Length : raw + 3;
        }
        for (var i = open + 1; i < text.Length; i++)
        {
            if (!verbatim && text[i] == '\\') { i++; continue; }
            if (text[i] != '"') continue;
            if (verbatim && i + 1 < text.Length && text[i + 1] == '"') { i++; continue; }
            return i + 1;
        }
        return text.Length;
    }

    /// <summary>Every listed file holding exactly its pinned questions, beside the declarations that name the receivers.</summary>
    private static Dictionary<string, string> Listed()
    {
        var samples = new Dictionary<Shape, string>
        {
            [Shape.OwnerQuery] = "_ = rooms.FindSeated(session.CharacterId);",
            [Shape.HolderLookup] = "_ = trades.Find(session);",
            [Shape.RunPresence] = "_ = runs.Find(session.CharacterId) is null;",
        };
        var files = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Game/Services.cs"] = "internal sealed class Services(IDungeonRunQueryDomainService runs, IPlayerTradeDomainService trades, "
                + "IPrivateStoreQueryDomainService storeQuery, IStreetAssaultBattleDomainService battles);",
        };
        foreach (var file in Allowed.GroupBy(site => site.Path, StringComparer.Ordinal))
            files[file.Key] = string.Join("\n", file.OrderBy(site => site.Shape)
                .SelectMany(site => Enumerable.Repeat(samples[site.Shape], site.Count)));
        return files;
    }

    private static Dictionary<string, string> ProductionSources()
    {
        var source = Path.Combine(Repository(), "Server", "src", "Dfo.Server.Protocol");
        var files = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories))
        {
            var path = Path.GetRelativePath(source, file).Replace('\\', '/');
            if (path.StartsWith("bin/", StringComparison.Ordinal) || path.StartsWith("obj/", StringComparison.Ordinal))
                continue;
            files[path] = File.ReadAllText(file);
        }
        return files;
    }

    private static string Repository()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (Directory.Exists(Path.Combine(directory.FullName, "Server", "src", "Dfo.Server.Protocol"))) return directory.FullName;
        throw new DirectoryNotFoundException("The activity admission source test requires the repository checkout.");
    }
}
