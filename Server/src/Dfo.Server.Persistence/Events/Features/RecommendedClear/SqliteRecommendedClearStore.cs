using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Characters;
using Dfo.Server.Persistence.Database;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteRecommendedClearStore(SqliteDatabase database) : IRecommendedClearStore
{
    public async ValueTask<bool> HasProgressAsync(string season, CancellationToken ct) =>
        await database.ReadFirstAsync("SELECT 1 FROM event_recommended_clear_runs WHERE season_id=@season LIMIT 1;",
            p => p.AddWithValue("@season", season), _ => new Total(1), ct).ConfigureAwait(false) is not null;

    public async ValueTask<int?> RecordAsync(string season, CharacterId character, DateOnly day, Guid runId, int cap,
        CancellationToken ct)
    {
        var added = await database.ExecuteAsync("""
            INSERT INTO event_recommended_clear_runs(season_id,character_id,day,run_id)
            SELECT @season,@character,@day,@run
            WHERE (SELECT COUNT(*) FROM event_recommended_clear_runs
                   WHERE season_id=@season AND character_id=@character AND day=@day) < @cap
            ON CONFLICT(character_id,run_id) DO NOTHING;
            """, p =>
        {
            p.AddWithValue("@season", season);
            p.AddWithValue("@character", character.Value);
            p.AddWithValue("@day", day.DayNumber);
            p.AddWithValue("@run", runId.ToString("N"));
            p.AddWithValue("@cap", cap);
        }, ct).ConfigureAwait(false);
        if (added != 1) return null;

        var total = await database.ReadFirstAsync("""
            SELECT COUNT(*) FROM event_recommended_clear_runs
            WHERE season_id=@season AND character_id=@character AND day=@day;
            """, p =>
        {
            p.AddWithValue("@season", season);
            p.AddWithValue("@character", character.Value);
            p.AddWithValue("@day", day.DayNumber);
        }, r => new Total(r.GetInt32(0)), ct).ConfigureAwait(false);
        return total!.Count;
    }

    private sealed record Total(int Count);
}
