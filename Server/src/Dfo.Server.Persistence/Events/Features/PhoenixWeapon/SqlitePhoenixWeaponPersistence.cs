using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Persistence.Database;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Events;

internal sealed class SqlitePhoenixWeaponPersistence(SqliteDatabase database) : IPhoenixWeaponPersistence
{
    public async ValueTask<bool> HasProgressAsync(string season, CancellationToken ct) =>
        await database.ReadFirstAsync("""
            SELECT season_id FROM event_phoenix_weapon WHERE season_id=@season
            UNION ALL SELECT season_id FROM event_phoenix_starter_box WHERE season_id=@season LIMIT 1;
            """,
            p => p.AddWithValue("@season", season), r => r.GetString(0), ct) is not null;

    public ValueTask<PhoenixWeaponProgress?> FindAsync(string season, AccountId account, CancellationToken ct) =>
        database.ReadFirstAsync("""
            SELECT character_id,item_uid,temporary_template,clears,day,daily_clears,reinforcements,permanent,exchanged
            FROM event_phoenix_weapon WHERE season_id=@season AND account_id=@account;
            """, p => Bind(p, season, account), r => new PhoenixWeaponProgress(new(r.GetInt32(0)), new(r.GetInt32(1)),
                r.GetInt32(2), r.GetInt32(3), r.GetInt32(4), r.GetInt32(5), r.GetInt32(6), r.GetBoolean(7), r.GetBoolean(8)), ct);

    public async ValueTask SaveAsync(string season, AccountId account, PhoenixWeaponProgress saved, CancellationToken ct)
    {
        await database.ExecuteAsync("""
            INSERT INTO event_phoenix_weapon(season_id,account_id,character_id,item_uid,temporary_template,
                clears,day,daily_clears,reinforcements,permanent,exchanged)
            VALUES(@season,@account,@character,@uid,@template,@clears,@day,@daily,@reinforcements,@permanent,@exchanged)
            ON CONFLICT(season_id,account_id) DO UPDATE SET clears=excluded.clears,day=excluded.day,
                daily_clears=excluded.daily_clears,reinforcements=excluded.reinforcements,
                permanent=excluded.permanent,exchanged=excluded.exchanged;
            """, p =>
        {
            Bind(p, season, account);
            p.AddWithValue("@character", saved.Character.Value);
            p.AddWithValue("@uid", saved.WeaponIdentity.Value);
            p.AddWithValue("@template", saved.TemporaryTemplate);
            p.AddWithValue("@clears", saved.Clears);
            p.AddWithValue("@day", saved.Day);
            p.AddWithValue("@daily", saved.DailyClears);
            p.AddWithValue("@reinforcements", saved.Reinforcements);
            p.AddWithValue("@permanent", saved.Permanent);
            p.AddWithValue("@exchanged", saved.Exchanged);
        }, ct);
    }

    public async ValueTask<CharacterId?> ReadStarterRecipientAsync(string season, AccountId account, CancellationToken ct) =>
        (await database.ReadFirstAsync("""
            SELECT character_id FROM event_phoenix_starter_box WHERE season_id=@season AND account_id=@account;
            """, p => Bind(p, season, account), r => new StarterRecipient(new(r.GetInt32(0))), ct)
            .ConfigureAwait(false))?.Character;

    public async ValueTask<bool> TryRecordStarterAsync(string season, AccountId account, CharacterId recipient, CancellationToken ct) =>
        await database.ExecuteAsync("""
            INSERT INTO event_phoenix_starter_box(season_id,account_id,character_id) VALUES(@season,@account,@character)
            ON CONFLICT DO NOTHING;
            """, p =>
        {
            Bind(p, season, account);
            p.AddWithValue("@character", recipient.Value);
        }, ct).ConfigureAwait(false) == 1;

    public async ValueTask<uint> ReadClaimedLevelsAsync(string season, AccountId account, CancellationToken ct) =>
        (await database.ReadFirstAsync("""
            SELECT claimed FROM event_phoenix_level_rewards WHERE season_id=@season AND account_id=@account;
            """, p => Bind(p, season, account), r => new LevelClaims(checked((uint)r.GetInt64(0))), ct)
            .ConfigureAwait(false))?.Mask ?? 0;

    public async ValueTask<bool> TryClaimLevelAsync(string season, AccountId account, uint tierBit, CancellationToken ct) =>
        await database.ExecuteAsync("""
            INSERT INTO event_phoenix_level_rewards(season_id,account_id,claimed) VALUES(@season,@account,@bit)
            ON CONFLICT(season_id,account_id) DO UPDATE SET claimed=claimed | excluded.claimed
            WHERE (claimed & excluded.claimed)=0;
            """, p =>
        {
            Bind(p, season, account);
            p.AddWithValue("@bit", (long)tierBit);
        }, ct).ConfigureAwait(false) == 1;

    public async ValueTask<uint> ReadClaimedClearsAsync(string season, AccountId account, int day, CancellationToken ct) =>
        (await database.ReadFirstAsync("""
            SELECT COALESCE(SUM(claimed),0) FROM event_phoenix_clear_rewards
            WHERE season_id=@season AND account_id=@account AND reward_day IN (0,@day);
            """, p =>
        {
            Bind(p, season, account);
            p.AddWithValue("@day", day);
        }, r => new LevelClaims(checked((uint)r.GetInt64(0))), ct).ConfigureAwait(false))?.Mask ?? 0;

    public async ValueTask<bool> TryClaimClearAsync(string season, AccountId account, int day, uint tierBit, CancellationToken ct) =>
        await database.ExecuteAsync("""
            INSERT INTO event_phoenix_clear_rewards(season_id,account_id,reward_day,claimed) VALUES(@season,@account,@day,@bit)
            ON CONFLICT(season_id,account_id,reward_day) DO UPDATE SET claimed=claimed | excluded.claimed
            WHERE (claimed & excluded.claimed)=0;
            """, p =>
        {
            Bind(p, season, account);
            p.AddWithValue("@day", day);
            p.AddWithValue("@bit", (long)tierBit);
        }, ct).ConfigureAwait(false) == 1;

    public async ValueTask<PhoenixUpgradeRewardState> ReadUpgradeRewardAsync(string season, AccountId account, CancellationToken ct) =>
        (await database.ReadFirstAsync("""
            SELECT status FROM event_phoenix_upgrade_rewards WHERE season_id=@season AND account_id=@account;
            """, p => Bind(p, season, account), r => new UpgradeReward((PhoenixUpgradeRewardState)r.GetInt32(0)), ct)
            .ConfigureAwait(false))?.State ?? PhoenixUpgradeRewardState.Unavailable;

    public async ValueTask<bool> TryAdvanceUpgradeRewardAsync(string season, AccountId account,
        PhoenixUpgradeRewardState state, CancellationToken ct) =>
        await database.ExecuteAsync("""
            INSERT INTO event_phoenix_upgrade_rewards(season_id,account_id,status) VALUES(@season,@account,@status)
            ON CONFLICT(season_id,account_id) DO UPDATE SET status=excluded.status WHERE status<excluded.status;
            """, p =>
        {
            Bind(p, season, account);
            p.AddWithValue("@status", (int)state);
        }, ct).ConfigureAwait(false) == 1;

    public async ValueTask<bool> TryRecordRunAsync(int eventId, string season, AccountId account, Guid run, CancellationToken ct) =>
        await database.ExecuteAsync("""
            INSERT INTO event_consumed_runs(event_id,season_id,account_id,run_id)
            VALUES(@event,@season,@account,@run) ON CONFLICT DO NOTHING;
            """, p =>
        {
            Bind(p, season, account);
            p.AddWithValue("@event", eventId);
            p.AddWithValue("@run", run.ToString("N"));
        }, ct) == 1;

    private static void Bind(SqliteParameterCollection parameters, string season, AccountId account)
    {
        parameters.AddWithValue("@season", season);
        parameters.AddWithValue("@account", account.Value);
    }

    private sealed record LevelClaims(uint Mask);
    private sealed record UpgradeReward(PhoenixUpgradeRewardState State);
    private sealed record StarterRecipient(CharacterId Character);
}
