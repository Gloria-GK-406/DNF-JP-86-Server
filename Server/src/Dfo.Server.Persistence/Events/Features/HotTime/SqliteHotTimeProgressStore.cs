using Dfo.Server.Abstractions.Events.Features.HotTime;
using Dfo.Server.Data.Characters;
using Dfo.Server.Persistence.Database;

namespace Dfo.Server.Persistence.Events.Features.HotTime;

internal sealed class SqliteHotTimeProgressStore(SqliteDatabase database) : IHotTimeProgressStore
{
    public async ValueTask<HotTimeProgress?> ReadAsync(CharacterId character, CancellationToken ct) =>
        (await database.ReadAllAsync("""
            SELECT season_id, game_day, consumed, has_attribute_progress FROM hot_time_progress WHERE character_id=@character
            """, p => p.AddWithValue("@character", character.Value),
            r => new HotTimeProgress(r.GetString(0), DateOnly.FromDayNumber(r.GetInt32(1)), r.GetInt32(2), r.GetBoolean(3)), ct)
            .ConfigureAwait(false)).SingleOrDefault();

    public async ValueTask SaveAsync(CharacterId character, HotTimeProgress progress, CancellationToken ct) =>
        _ = await database.ExecuteAsync("""
            INSERT INTO hot_time_progress(character_id, season_id, game_day, consumed, has_attribute_progress)
            VALUES(@character,@season,@day,@consumed,@attributes)
            ON CONFLICT(character_id) DO UPDATE SET season_id=excluded.season_id, game_day=excluded.game_day,
                consumed=excluded.consumed, has_attribute_progress=excluded.has_attribute_progress
            """, p =>
            {
                p.AddWithValue("@character", character.Value);
                p.AddWithValue("@season", progress.Season);
                p.AddWithValue("@day", progress.Day.DayNumber);
                p.AddWithValue("@consumed", progress.Consumed);
                p.AddWithValue("@attributes", progress.HasAttributeProgress);
            }, ct).ConfigureAwait(false);
}
