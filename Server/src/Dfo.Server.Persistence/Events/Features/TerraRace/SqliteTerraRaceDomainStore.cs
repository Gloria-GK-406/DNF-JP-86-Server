using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteTerraRaceDomainStore(SqliteDatabase database) : ITerraRaceDomainStore
{
    public async ValueTask<bool> RecordAsync(string season, CharacterId character, int milliseconds,
        DateTimeOffset clearedAt, CancellationToken ct)
    {
        var inserted = await database.ExecuteAsync("""
            INSERT INTO terra_race_best(season, character_id, elapsed_ms, cleared_at)
            VALUES(@season, @character, @elapsed, @cleared)
            ON CONFLICT(season, character_id) DO NOTHING;
            """, Bind, ct).ConfigureAwait(false);
        if (inserted == 1) return true;

        await database.ExecuteAsync("""
            UPDATE terra_race_best SET elapsed_ms=@elapsed, cleared_at=@cleared
            WHERE season=@season AND character_id=@character AND elapsed_ms>@elapsed;
            """, Bind, ct).ConfigureAwait(false);
        return false;

        void Bind(SqliteParameterCollection parameters)
        {
            parameters.AddWithValue("@season", season);
            parameters.AddWithValue("@character", character.Value);
            parameters.AddWithValue("@elapsed", milliseconds);
            parameters.AddWithValue("@cleared", clearedAt.UtcTicks);
        }
    }

    public async ValueTask<TerraRaceBoard> ReadAsync(string season, CharacterId character, CancellationToken ct)
    {
        var results = await database.ReadAllAsync("""
            WITH standings AS (
                SELECT ROW_NUMBER() OVER (ORDER BY r.elapsed_ms, r.cleared_at, r.character_id) AS position,
                    r.character_id, c.name, r.elapsed_ms
                FROM terra_race_best r JOIN characters c ON c.character_id=r.character_id
                WHERE r.season=@season AND c.delete_flag=0
            )
            SELECT position, character_id, name, elapsed_ms FROM standings
            WHERE position<=10 OR character_id=@character ORDER BY position;
            """, parameters =>
            {
                parameters.AddWithValue("@season", season);
                parameters.AddWithValue("@character", character.Value);
            }, row => new TerraRaceStanding(row.GetInt32(0), new(row.GetInt32(1)), row.GetString(2), row.GetInt32(3)),
            ct).ConfigureAwait(false);

        return new([.. results.TakeWhile(row => row.Rank <= 10)], results.SingleOrDefault(row => row.Character == character));
    }
}
