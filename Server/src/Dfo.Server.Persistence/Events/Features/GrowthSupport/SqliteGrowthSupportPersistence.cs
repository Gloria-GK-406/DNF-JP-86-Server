using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Persistence.Database;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteGrowthSupportPersistence(SqliteDatabase database) : IGrowthSupportPersistence
{
    public async ValueTask<bool> TryRecordRewardAsync(string seasonId, AccountId account, CharacterId character,
        int level, CancellationToken ct) =>
        await database.ExecuteAsync("""
            INSERT INTO event_growth_support_rewards(season_id,account_id,character_id,level)
            SELECT @season,@account,@character,@level
            WHERE NOT EXISTS (
                SELECT 1 FROM event_growth_support_rewards
                WHERE season_id=@season AND account_id=@account AND character_id<>@character
            )
            ON CONFLICT(season_id,account_id,level) DO NOTHING;
            """,
            parameters =>
            {
                parameters.AddWithValue("@season", seasonId);
                parameters.AddWithValue("@account", account.Value);
                parameters.AddWithValue("@character", character.Value);
                parameters.AddWithValue("@level", level);
            }, ct) == 1;
}
