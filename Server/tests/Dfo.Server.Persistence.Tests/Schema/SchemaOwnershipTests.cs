using Dfo.Server.Testing;
using System.Text;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Persistence.Database;
using Dfo.Server.Persistence.Schema;
using Dfo.Server.Persistence.Tests.Support;
using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Tests.Schema;

/// <summary>
/// What shape the database actually ends up in, and what decides it.
/// </summary>
/// <remarks>
/// Tables used to be declared by whichever components happened to be constructed. Several of them
/// declared the same table differently, and <c>CREATE TABLE IF NOT EXISTS</c> means the first
/// declaration to run wins while the rest are silently ignored -- so the shape of a table was a
/// function of construction order rather than of anything written down.
///
/// That question is settled: one component declares the tables and every repository is handed it,
/// so there is no longer an order to get wrong. What is left to pin is the shape itself, that
/// building the database is enough on its own, and that opening a database already built leaves it
/// as it was.
/// </remarks>
public sealed class SchemaOwnershipTests
{
    /// <remarks>
    /// Every open goes through the schema check, including one of a database built long ago. If
    /// this fails, opening it a second time changed something -- which for a database with players
    /// in it is a change nobody asked for, and the failure message names every column that differs.
    /// </remarks>
    [Fact]
    public async Task BringingADatabaseIntoShapeAgainLeavesItAsItWas()
    {
        var once = await ShapeAsync(times: 1);
        var again = await ShapeAsync(times: 2);

        Assert.Equal(once, again);
    }

    /// <remarks>
    /// Every table a component declares must be reachable after building only that component, or
    /// the component is quietly relying on someone else having been built first. The item store
    /// depends on exactly this today, which is why its own tests construct two repositories to get
    /// one store's tables.
    /// </remarks>
    [Fact]
    public async Task EveryTableIsDeclaredSomewhereRatherThanByAccident()
    {
        var shape = await ShapeAsync();

        // Counted rather than sampled: naming a handful of tables would stay green while forty of
        // the declarations went missing.
        Assert.Equal(216, shape.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
        Assert.Contains("event_dice_board(account_id:INTEGER,bonus_session:TEXT,game_day:INTEGER,laps:INTEGER,position:INTEGER,season_id:TEXT,turn:INTEGER,used_rolls:INTEGER)", shape, StringComparison.Ordinal);
        Assert.Contains("event_fatigue_reward(account_id:INTEGER,day:INTEGER,points:INTEGER,recipient_id:INTEGER,season_id:TEXT)", shape, StringComparison.Ordinal);
        Assert.Contains("event_lucky_pick_draws(", shape, StringComparison.Ordinal);
        Assert.Contains("event_lucky_pick_day(", shape, StringComparison.Ordinal);
        Assert.Contains("event_recommended_clear_runs(character_id:INTEGER,day:INTEGER,run_id:TEXT,season_id:TEXT)",
            shape, StringComparison.Ordinal);
        Assert.Contains("event_farm_growth(account_id:INTEGER,day:INTEGER,feed_claims:INTEGER,level:INTEGER,plots:BLOB,score:INTEGER,season_id:TEXT,timer_seconds:INTEGER)", shape, StringComparison.Ordinal);
        Assert.Contains("hot_deal_purchases(account_id:INTEGER,activation_id:TEXT,game_day:INTEGER,slot:INTEGER)",
            shape, StringComparison.Ordinal);
        Assert.Contains("event_seria_decoration(character_id:INTEGER,issued:INTEGER,last_grant_day:INTEGER,season_id:TEXT,stage:INTEGER)",
            shape, StringComparison.Ordinal);
        Assert.Contains("event_growth_support_rewards(account_id:INTEGER,character_id:INTEGER,level:INTEGER,season_id:TEXT)",
            shape, StringComparison.Ordinal);
        Assert.Contains("event_growth_equipment(account_id:INTEGER,character_id:INTEGER,daily_clears:INTEGER,day:INTEGER,item_uid:INTEGER,permanent:INTEGER,points:INTEGER,reinforced:INTEGER,season_id:TEXT)",
            shape, StringComparison.Ordinal);
        Assert.Contains("event_beanstalk(character_id:INTEGER,season_id:TEXT,stage:INTEGER)", shape, StringComparison.Ordinal);
        Assert.Contains("event_lucky_balloon(account_id:INTEGER,daily_clears:INTEGER,dart_0:INTEGER,dart_1:INTEGER,dart_2:INTEGER,dart_3:INTEGER,day_start:INTEGER,popped:INTEGER,resets:INTEGER,season_id:TEXT,week_start:INTEGER,weekly_clears:INTEGER)",
            shape, StringComparison.Ordinal);
        Assert.Contains("event_huge_pumpkin(remaining_hp:INTEGER,season_id:TEXT)", shape, StringComparison.Ordinal);
        Assert.Contains("event_growth_support_rewards(account_id:INTEGER,character_id:INTEGER,level:INTEGER,season_id:TEXT)",
            shape, StringComparison.Ordinal);
        Assert.Contains("event_huge_pumpkin_daily_hits(character_id:INTEGER,period_day:INTEGER,remaining_hp:INTEGER,season_id:TEXT)",
            shape, StringComparison.Ordinal);
        Assert.Contains("event_slot_machine_day(account_id:INTEGER,game_day:INTEGER,pending_reels:INTEGER,recommended_clears:INTEGER,season_id:TEXT,settled:INTEGER)",
            shape, StringComparison.Ordinal);
        Assert.Contains("guilds(", shape, StringComparison.Ordinal);
        Assert.Contains("event_adventurer_training(account_id:INTEGER,progress:TEXT,season_id:TEXT)", shape, StringComparison.Ordinal);
        Assert.Contains("character_consumable_cooldowns(character_id:INTEGER,cooldown_key:INTEGER,expires_at_utc_ticks:INTEGER,is_shared:INTEGER,item_id:INTEGER)", shape, StringComparison.Ordinal);
        Assert.Contains("guild_members(", shape, StringComparison.Ordinal);
        Assert.Contains("guild_applications(", shape, StringComparison.Ordinal);
        Assert.Contains("character_guardian_altar(character_id:INTEGER,revision:INTEGER,state_json:TEXT)", shape, StringComparison.Ordinal);
        Assert.Contains("guardian_altar_settlements(character_id:INTEGER,round:INTEGER,run_id:TEXT)", shape, StringComparison.Ordinal);
        Assert.Contains("equipment_rental_instances(character_id:INTEGER,item_uid:INTEGER,template_id:INTEGER)", shape, StringComparison.Ordinal);
        Assert.Contains("lucky_star_clear_rewards(character_id:INTEGER,run_id:TEXT)", shape, StringComparison.Ordinal);
        Assert.Contains("southern_dale_clear_rewards(character_id:INTEGER,run_id:TEXT)", shape, StringComparison.Ordinal);
        Assert.Contains("southern_dale_daily_quest(character_id:INTEGER,period:TEXT)", shape, StringComparison.Ordinal);
        Assert.Contains("character_relations(created_at:INTEGER,dungeon_id:INTEGER,kind:INTEGER,owner_id:INTEGER,target_id:INTEGER)", shape, StringComparison.Ordinal);
        Assert.Contains("auction_trades(", shape, StringComparison.Ordinal);
        foreach (var pvpTable in new[] { "character_pvp_record", "character_pvp_skill_state", "character_pvp_legacy", "pvp_matches", "pvp_match_results" })
            Assert.Contains(pvpTable + "(", shape, StringComparison.Ordinal);
        Assert.Contains("auction_custody(", shape, StringComparison.Ordinal);
        Assert.Contains("character_collectbox_state(character_id:INTEGER,selected_box_index:INTEGER)", shape, StringComparison.Ordinal);
        Assert.Contains("marriage_ceremonies(", shape, StringComparison.Ordinal);
        foreach (var weddingTable in new[] { "marriage_weddings", "marriage_wedding_guests", "marriage_guest_comments", "marriage_wedding_cleanup", "marriage_church_rooms", "marriage_church_admissions" })
            Assert.Contains(weddingTable + "(", shape, StringComparison.Ordinal);
        foreach (var housingTable in new[] { "marriage_housing_rooms", "marriage_housing_storage", "marriage_housing_placements", "marriage_housing_trees", "marriage_housing_harvests",
                     "marriage_ring_state", "marriage_capsules", "marriage_capsule_clears", "marriage_daily_points", "marriage_personal_points", "marriage_points_migration_audit" })
            Assert.Contains(housingTable + "(", shape, StringComparison.Ordinal);
        Assert.Contains("sao_tower_progress(next_floor:INTEGER,revision:INTEGER,round:INTEGER,season:TEXT)", shape, StringComparison.Ordinal);
        Assert.Contains("sao_first_clears(floor:INTEGER,round:INTEGER,run_id:TEXT,season:TEXT)", shape, StringComparison.Ordinal);
        Assert.Contains("sao_first_clear_rewards(character_id:INTEGER,item_id:INTEGER,run_id:TEXT)", shape, StringComparison.Ordinal);
        Assert.Contains("account_hotkey_options(account_id:INTEGER,key_type:INTEGER,payload:BLOB)", shape, StringComparison.Ordinal);
        Assert.Contains("character_despair_tower(character_id:INTEGER,highest_cleared_floor:INTEGER,last_clear_run:TEXT)", shape, StringComparison.Ordinal);
        Assert.Contains("character_mirror_quests(character_id:INTEGER,run_id:TEXT,state_json:TEXT)", shape, StringComparison.Ordinal);
        Assert.Contains("character_mirror_daily(character_id:INTEGER,clears:INTEGER,daily_reward_claimed:INTEGER,day:TEXT,entries:INTEGER)", shape, StringComparison.Ordinal);
        Assert.Contains("achievement_consumed_facts(character_id:INTEGER,event_id:TEXT)", shape, StringComparison.Ordinal);
        Assert.Contains("title_book_unlocks(category:INTEGER,character_id:INTEGER,item_id:INTEGER,slot_index:INTEGER)", shape, StringComparison.Ordinal);
        Assert.Contains("domain_events(batch_id:TEXT,event_id:TEXT,event_type:TEXT,occurred_at:INTEGER,origin_instance_id:TEXT,payload_json:TEXT,schema_version:INTEGER,sequence:INTEGER)", shape, StringComparison.Ordinal);
        Assert.Contains("domain_event_deliveries(attempt_count:INTEGER,coalescing_key:TEXT,event_id:TEXT,last_error:TEXT,next_attempt_at:INTEGER,processed_at:INTEGER,state:INTEGER,subscriber_id:TEXT)", shape, StringComparison.Ordinal);
        Assert.Contains("account_epic_pieces(account_id:INTEGER,count:INTEGER,piece_id:INTEGER)", shape, StringComparison.Ordinal);
        Assert.Contains("account_dungeon_permissions(account_id:INTEGER,clear_state:INTEGER,dungeon_id:INTEGER)", shape, StringComparison.Ordinal);
        Assert.Contains("event_joust_result(odds:TEXT,result_index:INTEGER,round_id:TEXT,starts_at:INTEGER,winner_index:INTEGER)", shape, StringComparison.Ordinal);
        Assert.Contains("event_bingo_native(account_id:INTEGER,awarded:INTEGER,board_key:INTEGER,claimed_through:INTEGER,cleared_runs:INTEGER,game_day:INTEGER,marks:BLOB,reset_used:INTEGER,season_id:TEXT,week_day:INTEGER)", shape, StringComparison.Ordinal);
        Assert.Contains("event_bingo_progress(account_id:INTEGER,board:BLOB,claimed_stages:INTEGER,cubes:INTEGER,earned:INTEGER,game_day:INTEGER,marks:INTEGER,season_id:TEXT,week_day:INTEGER)", shape, StringComparison.Ordinal);
        Assert.Contains("daily_refill_settings(id:INTEGER,input:TEXT,revision:INTEGER,updated_at:INTEGER,updated_by:TEXT)", shape, StringComparison.Ordinal);
        Assert.Contains("initialization_settings(input:TEXT,kind:TEXT,revision:INTEGER,updated_at:INTEGER,updated_by:TEXT)", shape, StringComparison.Ordinal);
        Assert.Contains("gm_administrators(enabled:INTEGER,id:INTEGER,login_name:TEXT,password_record:TEXT,permissions:INTEGER)", shape, StringComparison.Ordinal);
        Assert.Contains("gm_sessions(administrator_id:INTEGER,expires_at:INTEGER,token_hash:TEXT)", shape, StringComparison.Ordinal);
        Assert.Contains("gm_audit(account_id:INTEGER,action:TEXT,actor_kind:TEXT,administrator_id:INTEGER,administrator_name:TEXT,occurred_at:INTEGER,operation_id:TEXT,outcome:TEXT,reason:TEXT,target:TEXT)", shape, StringComparison.Ordinal);
        Assert.Contains("player_portal_settings(cera_enabled:INTEGER,cera_per_day:INTEGER,cera_per_grant:INTEGER,enabled:INTEGER,id:INTEGER,mail_enabled:INTEGER,mail_gold_per_mail:INTEGER,mails_per_day:INTEGER,revision:INTEGER,token_cera_per_day:INTEGER,token_cera_per_grant:INTEGER)", shape, StringComparison.Ordinal);
        Assert.Contains("player_portal_sessions(account_id:INTEGER,created_at:INTEGER,expires_at:INTEGER,token_hash:TEXT)", shape, StringComparison.Ordinal);
        Assert.Contains("player_portal_operations(account_id:INTEGER,amount:INTEGER,committed_at:INTEGER,currency:TEXT,kind:TEXT,payload_hash:TEXT,period_day:TEXT,receipt_json:TEXT,request_id:TEXT)", shape, StringComparison.Ordinal);
        Assert.Contains("gm_mail_drafts(administrator_id:INTEGER,document:TEXT)", shape, StringComparison.Ordinal);
        Assert.Contains("gm_mail_templates(administrator_id:INTEGER,document:TEXT,id:TEXT,name:TEXT)", shape, StringComparison.Ordinal);
        Assert.Contains("gm_mail_operations(administrator_id:INTEGER,committed_at:INTEGER,payload_hash:TEXT,receipt:TEXT,request_id:TEXT)", shape, StringComparison.Ordinal);
        Assert.Contains("gm_cera_operations(administrator_id:INTEGER,committed_at:INTEGER,payload_hash:TEXT,receipt:TEXT,request_id:TEXT)", shape, StringComparison.Ordinal);
        Assert.Contains("characters(", shape, StringComparison.Ordinal);
        Assert.Contains("items(", shape, StringComparison.Ordinal);
        Assert.Contains("item_slots(", shape, StringComparison.Ordinal);
        Assert.Contains("accounts(", shape, StringComparison.Ordinal);
        Assert.Contains("extra_character_slots:INTEGER", shape, StringComparison.Ordinal);
        Assert.Contains("account_daily_counters(", shape, StringComparison.Ordinal);
        Assert.Contains("account_purchase_restrictions(account_id:INTEGER,end_time:INTEGER,restriction_id:INTEGER)", shape, StringComparison.Ordinal);
        Assert.DoesNotContain("login_tickets(", shape, StringComparison.Ordinal);
        Assert.Contains("character_active_quests(", shape, StringComparison.Ordinal);
        Assert.Contains("character_quest_acceptance_times(accepted_at_ticks:INTEGER,character_id:INTEGER,slot:INTEGER)", shape, StringComparison.Ordinal);
        Assert.Contains("npc_shop_purchase_counts(count:INTEGER,item_id:INTEGER,npc_id:INTEGER,owner_id:INTEGER,owner_scope:TEXT,period:TEXT)",
            shape, StringComparison.Ordinal);

        // The creatures table is named here as one that is gone. Its eight facts are columns of
        // the world row the creature is, so a database still declaring it would be one where a
        // creature could be recorded twice and the two could disagree.
        Assert.DoesNotContain("character_creatures(", shape, StringComparison.Ordinal);
        // One table spelled out column by column, so that a declaration quietly losing one fails
        // here rather than only wherever it happens to be read. The gold limits used to be a table
        // of their own; they are caps derived from level, so they sit with the other derived
        // numbers now, and this is where that shows.
        Assert.Contains(
            "character_settings(character_id:INTEGER,character_option_blob:BLOB,user_state_bits:INTEGER)",
            shape, StringComparison.Ordinal);
    }

    /// <remarks>
    /// Building one component and nothing else has to be enough. The item store relies on exactly
    /// this: it declares no table of its own, and used to work only because some repository had
    /// been constructed first and happened to declare the ones it writes.
    /// </remarks>
    [Fact]
    public async Task OneComponentBuiltAloneFindsEverythingItNeeds()
    {
        var path = Path.Combine(Path.GetTempPath(), $"dfo-alone-{Guid.NewGuid():N}.db");
        try
        {
            _ = new SqliteDatabase(path, TestRequired.TransactionScope());

            await using var connection = new SqliteConnection(
                new SqliteConnectionStringBuilder { DataSource = path }.ToString());
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText =
                "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name IN "
                + "('characters','items','accounts','character_active_quests')";

            Assert.Equal(4L, Convert.ToInt64(await command.ExecuteScalarAsync()));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try
            {
                File.Delete(path);
            }
            catch (IOException)
            {
                // A file the runtime still holds is left for the temp directory to reap.
            }
        }
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void Existing_accounts_start_without_extra_character_slots_after_v103_upgrade()
    {
        var path = Path.Combine(Path.GetTempPath(), $"dfo-slots-{Guid.NewGuid():N}.db");
        try
        {
            using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE accounts(account_id INTEGER PRIMARY KEY, cera INTEGER NOT NULL);
                INSERT INTO accounts VALUES(42, 2900);
                PRAGMA user_version=103;
                """;
            command.ExecuteNonQuery();
            HandWrittenShape.Adopt(path);
            command.CommandText = "SELECT extra_character_slots FROM accounts WHERE account_id=42 AND cera=2900";
            Assert.Equal(0L, command.ExecuteScalar());
            command.CommandText = "UPDATE accounts SET extra_character_slots=9";
            Assert.Throws<SqliteException>(() => command.ExecuteNonQuery());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    [Trait("Category", "Unit")]
    public async Task Opening_an_old_database_requires_migration_and_preserves_existing_relations()
    {
        var path = Path.Combine(Path.GetTempPath(), $"dfo-schema-v61-{Guid.NewGuid():N}.db");
        var connectionString = new SqliteConnectionStringBuilder { DataSource = path }.ToString();
        try
        {
            var transactions = TestRequired.TransactionScope();
            _ = new SqliteDatabase(path, transactions);
            await using (var connection = new SqliteConnection(connectionString))
            {
                await connection.OpenAsync();
                await using var command = connection.CreateCommand();
                command.CommandText = """
                    ALTER TABLE character_relations DROP COLUMN dungeon_id;
                    DROP TABLE event_bingo_progress;
                    DROP TABLE event_bingo_native;
                    INSERT INTO characters(character_id,account_id,name) VALUES(1,1,'owner'),(2,2,'friend');
                    INSERT INTO character_relations(owner_id,target_id,kind,created_at) VALUES(1,2,1,1234);
                    PRAGMA user_version=61;
                    """;
                await command.ExecuteNonQueryAsync();
            }

            var refusal = Assert.Throws<InvalidOperationException>(() => new SqliteDatabase(path, transactions));
            Assert.Contains("DbMigrate", refusal.Message);
            await using (var old = new SqliteConnection(connectionString))
            {
                await old.OpenAsync();
                await using var command = old.CreateCommand();
                command.CommandText = "PRAGMA user_version";
                Assert.Equal(61L, await command.ExecuteScalarAsync());
            }

            HandWrittenShape.Adopt(path);
            var database = new SqliteDatabase(path, transactions);
            Assert.Equal((2L, 1L, 1234L), await database.ReadAsync(async (command, ct) =>
            {
                command.CommandText = "SELECT target_id,kind,created_at,dungeon_id FROM character_relations WHERE owner_id=1";
                await using var reader = await command.ExecuteReaderAsync(ct);
                Assert.True(await reader.ReadAsync(ct));
                Assert.True(reader.IsDBNull(3));
                return (reader.GetInt64(0), reader.GetInt64(1), reader.GetInt64(2));
            }, default));
            Assert.Equal((long)CharacterDatabaseSchema.Version, await database.ReadAsync(async (command, ct) =>
            {
                command.CommandText = "PRAGMA user_version";
                return (long)(await command.ExecuteScalarAsync(ct))!;
            }, default));
            Assert.Equal(0L, await database.ReadAsync(async (command, ct) =>
            {
                command.CommandText = "SELECT COUNT(*) FROM event_bingo_progress";
                return (long)(await command.ExecuteScalarAsync(ct))!;
            }, default));
        }
        finally
        {
            using var pool = new SqliteConnection(connectionString);
            SqliteConnection.ClearPool(pool);
            File.Delete(path);
        }
    }

    /// <summary>Builds a database and reports every table and column it ended up with.</summary>
    private static async Task<string> ShapeAsync(int times = 1)
    {
        var path = Path.Combine(Path.GetTempPath(), $"dfo-schema-{Guid.NewGuid():N}.db");
        try
        {
            for (var attempt = 0; attempt < times; attempt++)
            {
                _ = new SqliteDatabase(path, TestRequired.TransactionScope());
            }

            return await DescribeAsync(path);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try
            {
                File.Delete(path);
            }
            catch (IOException)
            {
                // A file the runtime still holds is left for the temp directory to reap.
            }
        }
    }

    private static async Task<string> DescribeAsync(string path)
    {
        await using var connection = new SqliteConnection(
            new SqliteConnectionStringBuilder { DataSource = path }.ToString());
        await connection.OpenAsync();

        var tables = new List<string>();
        await using (var names = connection.CreateCommand())
        {
            names.CommandText =
                "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' ORDER BY name";
            await using var reader = await names.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                tables.Add(reader.GetString(0));
            }
        }

        var shape = new StringBuilder();
        foreach (var table in tables)
        {
            var columns = new List<string>();
            await using var info = connection.CreateCommand();
            info.CommandText = $"PRAGMA table_info('{table}')";
            await using var reader = await info.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                columns.Add($"{reader.GetString(1)}:{reader.GetString(2)}");
            }

            columns.Sort(StringComparer.Ordinal);
            shape.Append(table).Append('(').AppendJoin(',', columns).Append(')').Append('\n');
        }

        return shape.ToString();
    }
}
