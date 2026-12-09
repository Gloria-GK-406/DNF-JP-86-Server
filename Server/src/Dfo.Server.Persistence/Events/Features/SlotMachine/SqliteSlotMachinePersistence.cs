using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqliteSlotMachinePersistence(SqliteDatabase database) : ISlotMachinePersistence
{
    public ValueTask<SlotMachineDay?> ReadAsync(AccountId account, string season, DateOnly day, CancellationToken ct) =>
        database.ReadFirstAsync("""
            SELECT settled,pending_reels,recommended_clears FROM event_slot_machine_day
            WHERE account_id=@account AND season_id=@season AND game_day=@day;
            """, p => Bind(p, account, season, day), reader => new SlotMachineDay(reader.GetInt32(0),
                reader.IsDBNull(1) ? null : Decode(reader.GetInt32(1)), reader.GetInt32(2)), ct);

    public async ValueTask SaveAsync(AccountId account, string season, DateOnly day, SlotMachineDay state, CancellationToken ct)
    {
        await database.ExecuteAsync("""
            INSERT INTO event_slot_machine_day(account_id,season_id,game_day,settled,pending_reels,recommended_clears)
            VALUES(@account,@season,@day,@settled,@pending,@recommended)
            ON CONFLICT(account_id,season_id,game_day) DO UPDATE SET
                settled=excluded.settled,pending_reels=excluded.pending_reels,recommended_clears=excluded.recommended_clears;
            """, p =>
        {
            Bind(p, account, season, day);
            p.AddWithValue("@settled", state.Settled);
            p.AddWithValue("@pending", state.Pending is { } reels ? Encode(reels) : DBNull.Value);
            p.AddWithValue("@recommended", state.RecommendedClears);
        }, ct).ConfigureAwait(false);
    }

    private const int ReelBase = 6;

    private static int Encode(SlotMachineReels reels) => (reels.First * ReelBase + reels.Second) * ReelBase + reels.Third;

    private static SlotMachineReels Decode(int value) =>
        new((byte)(value / (ReelBase * ReelBase)), (byte)(value / ReelBase % ReelBase), (byte)(value % ReelBase));

    private static void Bind(SqliteParameterCollection parameters, AccountId account, string season, DateOnly day)
    {
        parameters.AddWithValue("@account", account.Value);
        parameters.AddWithValue("@season", season);
        parameters.AddWithValue("@day", day.DayNumber);
    }
}
