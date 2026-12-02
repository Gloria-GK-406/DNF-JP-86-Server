using System.Globalization;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.Characters;
using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Abstractions;

namespace Dfo.Server.Networking.Tests.Characterization;

/// <summary>
/// Entering the world again is safe: the same character entered twice in full, with a disconnect between, leaves the
/// database exactly as one entry left it.
/// </summary>
/// <remarks>
/// Every table is compared, row for row, not only the ones known today to be written on entry, so an entry write added
/// later is held to the same rule without this test naming it. The clock is fixed (<see cref="CharacterizationHost.Now"/>),
/// so a timestamp written by both entries reads the same and is compared too.
/// </remarks>
[Collection(CharacterizationCollection.Name)]
public sealed class SessionEntryRerunWireTests(ITestOutputHelper output)
{
    /// <summary>Whole tables left out of the comparison, each with the reason it may differ.</summary>
    /// <remarks>
    /// Only the domain event journal. It records what happened, not what is: every entry appends the events its writes
    /// raised, by design -- the Southern Dale online refill raises its completion on every entry, granted or not, so a
    /// new game day restores the daily quest. What the journal's subscribers do with an event lands in the domain tables,
    /// which are compared.
    /// </remarks>
    private static readonly Dictionary<string, string> ExcludedTables = new(StringComparer.Ordinal)
    {
        ["domain_events"] = "an append-only journal: each entry appends the events it raised",
        ["domain_event_deliveries"] = "the journal's per-subscriber delivery record, one row per appended event and subscriber",
    };

    /// <summary>Columns left out of the comparison, by table, each with the reason it may differ.</summary>
    /// <remarks>None: with the fixed clock, every timestamp an entry writes reads the same on the second entry.</remarks>
    private static readonly Dictionary<(string Table, string Column), string> ExcludedColumns = new();

    [PvfFact]
    public async Task A_second_complete_entry_after_a_disconnect_leaves_the_database_as_one_entry_did()
    {
        using var timeout = new CancellationTokenSource(CharacterizationCollection.Budget);
        var ct = timeout.Token;
        await using var server = await CharacterizationHost.StartAsync(null, ct);

        IReadOnlyDictionary<string, IReadOnlyList<string>> once;
        using (var player = await server.EnterWorldAsync("player", "rerun", "Rerun", ct))
        {
            await player.FenceAsync(ct);
            once = await SnapshotAsync(server, ct);
        }

        await DepartedAsync(server, ct);
        var (mId, ticket) = await server.IssueTicketAsync("rerun", ct);
        using var again = await server.ConnectAsync("again", ct);
        await again.LoginAsync(mId, ticket, ct);
        await again.SelectCharacterAsync(ct);
        await again.FenceAsync(ct);
        var twice = await SnapshotAsync(server, ct);

        output.WriteLine("Tables with rows after one entry: " + string.Join(", ",
            once.Where(table => table.Value.Count > 0).Select(table => $"{table.Key}({table.Value.Count})")));
        // Not a comparison of nothing: the first entry made at least one durable daily claim, and granted for it.
        Assert.Contains(once["character_daily_counters"], row => row.Contains("counter_key=pvf_daily_refill_item_", StringComparison.Ordinal));
        Assert.Contains(once["item_slots"], row => row.Contains("owner_scope=character|owner_id=1|list_type=0|", StringComparison.Ordinal));
        Assert.Equal(once.Keys, twice.Keys);
        var differences = once.Keys
            .Where(table => !once[table].SequenceEqual(twice[table]))
            .Select(table => $"{table}: only after one entry [{string.Join("; ", once[table].Except(twice[table]))}], "
                + $"only after two [{string.Join("; ", twice[table].Except(once[table]))}]")
            .ToArray();
        Assert.True(differences.Length == 0, string.Join(Environment.NewLine, differences));
    }

    /// <summary>
    /// The disconnect is processed: the closed connection's selected session is gone, which is when its departure has
    /// stored what it stores.
    /// </summary>
    private static async Task DepartedAsync(CharacterizationHost server, CancellationToken ct)
    {
        var character = new CharacterId(Convert.ToInt32(
            Assert.Single(await server.QueryAsync("SELECT character_id FROM characters", ct))[0], CultureInfo.InvariantCulture));
        var sessions = server.Services.GetRequiredService<ISelectedSessionDomainService>();
        while (await TestGameplay.RunAsync(server.Services, () => Task.FromResult(sessions.FindByCharacter(character) is not null)))
            await Task.Delay(25, ct);
    }

    /// <summary>How long the journal's subscribers are given to process what the entry raised.</summary>
    private static readonly TimeSpan SubscriberBudget = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Every table, by name, with its rows rendered and sorted; excluded tables and columns left out. Taken only once
    /// every journal delivery has been processed and none has failed, so that excluding the journal hides neither a
    /// subscriber's write still on its way nor one that failed.
    /// </summary>
    private static async Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> SnapshotAsync(
        CharacterizationHost server, CancellationToken ct)
    {
        await DeliveredAsync(server, ct);
        var snapshot = new SortedDictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        var tables = await server.QueryAsync(
            "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name", ct);
        foreach (var table in tables.Select(row => (string)row[0]!))
        {
            if (ExcludedTables.ContainsKey(table)) continue;
            var columns = (await server.QueryAsync($"SELECT name FROM pragma_table_info('{table}') ORDER BY cid", ct))
                .Select(row => (string)row[0]!)
                .Where(column => !ExcludedColumns.ContainsKey((table, column)))
                .ToArray();
            var rows = await server.QueryAsync(
                $"SELECT {string.Join(", ", columns.Select(column => $"\"{column}\""))} FROM \"{table}\"", ct);
            snapshot[table] = rows
                .Select(row => string.Join("|", columns.Select((column, index) => $"{column}={Render(row[index])}")))
                .Order(StringComparer.Ordinal)
                .ToArray();
        }

        return snapshot;
    }

    /// <summary>
    /// Waits until no journal delivery is pending (state 0), then demands that none ended terminally (state 2,
    /// <c>DomainEventDeliveryState.Terminal</c>).
    /// </summary>
    private static async Task DeliveredAsync(CharacterizationHost server, CancellationToken ct)
    {
        const string Delivery = "SELECT subscriber_id, event_id, attempt_count, last_error FROM domain_event_deliveries WHERE state = {0}";
        var deadline = DateTimeOffset.UtcNow + SubscriberBudget;
        IReadOnlyList<object?[]> pending;
        while ((pending = await server.QueryAsync(string.Format(CultureInfo.InvariantCulture, Delivery, 0), ct)).Count > 0)
        {
            Assert.True(DateTimeOffset.UtcNow < deadline,
                $"journal deliveries still pending after {SubscriberBudget}: {Rows(pending)}");
            await Task.Delay(25, ct);
        }

        var failed = await server.QueryAsync(string.Format(CultureInfo.InvariantCulture, Delivery, 2), ct);
        Assert.True(failed.Count == 0, $"journal deliveries failed: {Rows(failed)}");
    }

    private static string Rows(IEnumerable<object?[]> rows) =>
        string.Join("; ", rows.Select(row => string.Join("|", row.Select(Render))));

    private static string Render(object? value) => value switch
    {
        null => "null",
        byte[] bytes => Convert.ToHexString(bytes),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? "",
    };
}
