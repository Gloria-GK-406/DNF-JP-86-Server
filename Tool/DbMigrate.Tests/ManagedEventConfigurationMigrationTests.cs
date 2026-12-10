using System.Text.Json;
using Dfo.Server.Persistence.Schema;
using Microsoft.Data.Sqlite;

namespace DbMigrate.Tests;

public sealed class ManagedEventConfigurationMigrationTests
{
    [Fact]
    public void Version_ninety_adds_empty_lucky_pick_day_without_resetting_the_frozen_board()
    {
        var path = Unversioned.NewPath("lucky-pick-v90");
        string? backup = null;
        try
        {
            _ = Unversioned.Open(path);
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = path,
                Pooling = false,
            }.ToString());
            connection.Open();
            using var seed = connection.CreateCommand();
            seed.CommandText = """
                DROP TABLE event_lucky_pick_day;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO event_configuration(event_id,revision,input,state) VALUES(129,2,'{}','{"DailyDraws":3}');
                INSERT INTO event_lucky_pick_draws VALUES('kept',7,100,43,3030,100,1,1);
                PRAGMA user_version=90;
                """;
            seed.ExecuteNonQuery();

            var migrated = Migrator.Migrate(path);
            backup = migrated.Backup;
            Assert.Equal((90L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.True(File.Exists(backup));
            Assert.Empty(Rows(connection, "SELECT * FROM event_lucky_pick_day"));
            Assert.Equal(43L, Assert.Single(Rows(connection, "SELECT cell_key FROM event_lucky_pick_draws"))[0]);
            Assert.Equal("{\"DailyDraws\":3}", Assert.Single(Rows(connection, "SELECT state FROM event_configuration WHERE event_id=129"))[0]);
            Assert.Empty(Rows(connection, "PRAGMA foreign_key_check"));
            _ = Unversioned.Open(path);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
            if (backup is not null) File.Delete(backup);
        }
    }

    [Fact]
    public void Version_eighty_nine_adds_empty_lucky_pick_storage_and_keeps_the_managed_event_configuration()
    {
        var path = Unversioned.NewPath("lucky-pick-v89");
        string? backup = null;
        try
        {
            _ = Unversioned.Open(path);
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = path,
                Pooling = false,
            }.ToString());
            connection.Open();
            using var seed = connection.CreateCommand();
            seed.CommandText = """
                DROP TABLE event_lucky_pick_day;
                DROP TABLE event_lucky_pick_draws;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO event_configuration(event_id,revision,input) VALUES(2208,2,'{"seasonId":"kept"}');
                PRAGMA user_version=89;
                """;
            seed.ExecuteNonQuery();

            var migrated = Migrator.Migrate(path);
            backup = migrated.Backup;
            Assert.Equal((89L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.True(File.Exists(backup));
            Assert.Equal((long)CharacterDatabaseSchema.Version, Rows(connection, "PRAGMA user_version").Single()[0]);
            Assert.Empty(Rows(connection, "SELECT * FROM event_lucky_pick_draws"));
            Assert.Equal("kept", Assert.Single(Rows(connection, "SELECT m_id FROM accounts WHERE account_id=7"))[0]);
            Assert.Equal(2L, Assert.Single(Rows(connection, "SELECT revision FROM event_configuration WHERE event_id=2208"))[0]);
            Assert.Empty(Rows(connection, "PRAGMA foreign_key_check"));
            _ = Unversioned.Open(path);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
            if (backup is not null) File.Delete(backup);
        }
    }

    [Fact]
    public void Version_seventy_eight_adds_growth_equipment_without_rewriting_managed_events()
    {
        var path = Unversioned.NewPath("events-v78");
        string? backup = null;
        try
        {
            _ = Unversioned.Open(path);
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = path,
                Pooling = false,
            }.ToString());
            connection.Open();
            using var seed = connection.CreateCommand();
            seed.CommandText = """
                DROP TABLE event_growth_equipment;
                INSERT INTO event_configuration(event_id,revision,input) VALUES(2208,4,'{}');
                INSERT INTO event_attendance_week VALUES(2208,'kept',7,100,4,1);
                PRAGMA user_version=78;
                """;
            seed.ExecuteNonQuery();
            var unaffected = UnaffectedRows(connection);

            var result = Migrator.Migrate(path);
            backup = result.Backup;
            Assert.Equal((78L, (long)CharacterDatabaseSchema.Version), (result.From, result.To));
            Assert.True(File.Exists(backup));
            Assert.Equal(unaffected, UnaffectedRows(connection));
            Assert.Equal(4L, Assert.Single(Rows(connection, "SELECT revision FROM event_configuration WHERE event_id=2208"))[0]);
            Assert.Empty(Rows(connection, "SELECT * FROM event_growth_equipment"));
            _ = Unversioned.Open(path);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
            if (backup is not null) File.Delete(backup);
        }
    }

    [Fact]
    public void Version_sixty_two_resets_managed_events_and_cleans_only_their_legacy_refreshes()
    {
        var path = Unversioned.NewPath("events-v62");
        string? backup = null;
        try
        {
            _ = Unversioned.Open(path);
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = path,
                Pooling = false,
            }.ToString());
            connection.Open();
            using var seed = connection.CreateCommand();
            seed.CommandText = """
                DROP TABLE event_huge_pumpkin;
                DROP TABLE event_huge_pumpkin_daily_hits;
                DROP TABLE event_seria_decoration;
                DROP TABLE event_phoenix_weapon;
                DROP TABLE event_snorkeling_accounts;
                DROP TABLE event_jewelry_battle;
                DROP TABLE account_daily_counters;
                DROP TABLE event_configuration;
                DROP TABLE event_fatigue_reward;
                DROP TABLE event_guess_number;
                DROP TABLE event_mahjong_day;
                CREATE TABLE event_configuration(event_id INTEGER PRIMARY KEY,revision INTEGER NOT NULL,input TEXT NOT NULL);
                INSERT INTO event_configuration VALUES(7,3,'{"DrawMultipliers":{"world":2}}'),(2208,4,'{"RuleDefinition":"frozen"}');
                INSERT INTO event_activation_state VALUES(7,1,3,100),(2208,0,4,200);
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO characters(character_id,account_id,name,job,grow_type,level,exp) VALUES(71,7,'kept',0,0,1,0);
                INSERT INTO character_fatigue(character_id,used,consumed_today,updated_at) VALUES(71,25,40,123456);
                INSERT INTO event_attendance_week VALUES(2208,'previous',7,100,4,1),(2208,'previous',7,200,1,0);
                INSERT INTO event_consumed_runs VALUES(2208,'previous',7,'run-a'),(2208,'previous',7,'run-b');
                CREATE TABLE extension_table(value BLOB);
                INSERT INTO extension_table VALUES(X'FF00'),(NULL);
                PRAGMA foreign_keys=ON;
                INSERT INTO domain_events(event_id,batch_id,occurred_at,origin_instance_id,event_type,schema_version,payload_json) VALUES
                    ('old-config','batch',100,'instance','activity.configuration-changed',1,'{"eventId":7}'),
                    ('old-active','batch',100,'instance','activity.activation-changed',1,'{"eventId":7}'),
                    ('other','batch',100,'instance','other.changed',1,'{}');
                INSERT INTO domain_event_deliveries(event_id,subscriber_id,state,next_attempt_at) VALUES
                    ('old-config','activity.refresh',0,100),('old-active','activity.activation-refresh',1,100),
                    ('old-active','another-subscriber',2,100),('other','subscriber',0,100);
                PRAGMA user_version=62;
                """;
            seed.ExecuteNonQuery();

            var refusal = Assert.Throws<InvalidOperationException>(() => Unversioned.Open(path));
            Assert.Contains($"schema version 62 and this server needs {CharacterDatabaseSchema.Version}", refusal.Message);
            var unaffected = UnaffectedRows(connection, beforeUpgrade: true);

            var result = Migrator.Migrate(path);
            backup = result.Backup;
            Assert.Equal((62L, (long)CharacterDatabaseSchema.Version), (result.From, result.To));
            Assert.True(File.Exists(backup));
            Assert.Equal((long)CharacterDatabaseSchema.Version, Rows(connection, "PRAGMA user_version").Single()[0]);
            Assert.Empty(Rows(connection, "SELECT * FROM event_huge_pumpkin"));
            Assert.Empty(Rows(connection, "SELECT * FROM event_huge_pumpkin_daily_hits"));
            Assert.Empty(Rows(connection, "SELECT * FROM event_seria_decoration"));
            Assert.Empty(Rows(connection, "SELECT * FROM event_phoenix_weapon"));
            Assert.Empty(Rows(connection, "SELECT * FROM event_snorkeling_accounts"));
            Assert.Empty(Rows(connection, "SELECT * FROM event_guess_number"));
            Assert.Empty(Rows(connection, "SELECT * FROM event_jewelry_battle"));
            Assert.Empty(Rows(connection, "SELECT * FROM event_slot_machine_day"));
            Assert.Empty(Rows(connection, "SELECT * FROM event_adventurer_training"));
            Assert.Empty(Rows(connection, "SELECT * FROM account_daily_counters"));
            Assert.Empty(Rows(connection, "SELECT * FROM event_configuration"));
            Assert.Empty(Rows(connection, "SELECT * FROM event_activation_state"));
            Assert.Equal(new[] { "event_id", "revision", "input", "parameters", "state" },
                Rows(connection, "PRAGMA table_info(event_configuration)").Select(column => column[1]));
            Assert.Equal(new[] { "event_id", "active", "configuration_revision", "applied_at" },
                Rows(connection, "PRAGMA table_info(event_activation_state)").Select(column => column[1]));
            Assert.Equal("other", Assert.Single(Rows(connection, "SELECT event_id FROM domain_events"))[0]);
            Assert.Equal("other", Assert.Single(Rows(connection, "SELECT event_id FROM domain_event_deliveries"))[0]);
            Assert.Equal(unaffected, UnaffectedRows(connection));
            Assert.Empty(Rows(connection, "PRAGMA foreign_key_check"));
            Assert.Equal("ok", Rows(connection, "PRAGMA integrity_check").Single()[0]);
            _ = Unversioned.Open(path);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
            if (backup is not null) File.Delete(backup);
        }
    }

    [Fact]
    public void Version_seventy_two_adds_empty_growth_reward_records_and_preserves_activity_settings()
    {
        var path = Unversioned.NewPath("events-v72");
        try
        {
            _ = Unversioned.Open(path);
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = path,
                Pooling = false,
            }.ToString());
            connection.Open();
            using var seed = connection.CreateCommand();
            seed.CommandText = """
                DROP TABLE event_growth_support_rewards;
                INSERT INTO event_configuration VALUES(2208,3,'{}','{}','{}');
                PRAGMA user_version=72;
                """;
            seed.ExecuteNonQuery();
            var settings = Rows(connection, "SELECT * FROM event_configuration");

            var result = Migrator.Migrate(path, backup: false);

            Assert.Equal((72L, (long)CharacterDatabaseSchema.Version), (result.From, result.To));
            Assert.Equal(settings.Single(), Rows(connection, "SELECT * FROM event_configuration").Single());
            Assert.Empty(Rows(connection, "SELECT * FROM event_growth_support_rewards"));
            Assert.Equal("ok", Rows(connection, "PRAGMA integrity_check").Single()[0]);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    [Fact]
    public void Growth_support_candidate_v70_keeps_reward_records_when_upgraded_to_mainline()
    {
        var path = Unversioned.NewPath("growth-support-candidate-v70");
        try
        {
            _ = Unversioned.Open(path);
            using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
            connection.Open();
            using var seed = connection.CreateCommand();
            seed.CommandText = """
                DROP TABLE hot_deal_purchases;
                DROP TABLE event_seria_decoration;
                INSERT INTO event_growth_support_rewards VALUES('spring',7,71,60);
                PRAGMA user_version=70;
                """;
            seed.ExecuteNonQuery();

            var result = Migrator.Migrate(path, backup: false);

            Assert.Equal((70L, (long)CharacterDatabaseSchema.Version), (result.From, result.To));
            Assert.Equal(new object?[] { "spring", 7L, 71L, 60L },
                Rows(connection, "SELECT season_id,account_id,character_id,level FROM event_growth_support_rewards").Single());
            Assert.Empty(Rows(connection, "SELECT activation_id FROM hot_deal_purchases"));
            Assert.Empty(Rows(connection, "SELECT * FROM event_seria_decoration"));
            Assert.Equal("ok", Rows(connection, "PRAGMA integrity_check").Single()[0]);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    [Fact]
    public void Version_eighty_eight_adds_empty_recommended_clear_ledger_and_keeps_prior_events()
    {
        var path = Unversioned.NewPath("recommended-clear-v88");
        try
        {
            _ = Unversioned.Open(path);
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
            connection.Open();
            using var seed = connection.CreateCommand();
            seed.CommandText = """
                DROP TABLE event_recommended_clear_runs;
                INSERT INTO event_configuration(event_id,revision,input) VALUES(2208,4,'old-config');
                INSERT INTO event_attendance_week VALUES(2208,'previous',7,100,4,1);
                PRAGMA user_version=88;
                """;
            seed.ExecuteNonQuery();

            var migrated = Migrator.Migrate(path, backup: false);
            Assert.Equal((88L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Empty(Rows(connection, "SELECT * FROM event_recommended_clear_runs"));
            Assert.Equal("old-config", Assert.Single(Rows(connection, "SELECT input FROM event_configuration"))[0]);
            Assert.Equal(4L, Assert.Single(Rows(connection, "SELECT clears FROM event_attendance_week"))[0]);
            _ = Unversioned.Open(path);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    private static string[] UnaffectedRows(SqliteConnection connection, bool beforeUpgrade = false)
    {
        var schema = Rows(connection, """
            SELECT type,name,tbl_name,sql FROM sqlite_schema
            WHERE tbl_name NOT IN ('account_daily_counters','event_configuration','event_activation_state','event_huge_pumpkin','event_huge_pumpkin_daily_hits','event_seria_decoration','event_phoenix_weapon','event_growth_equipment','event_snorkeling_accounts','event_guess_number','event_mahjong_day','event_jewelry_battle','event_slot_machine_day','event_fatigue_reward')
            ORDER BY type,name
            """);
        var snapshot = schema.Select(row => JsonSerializer.Serialize(row)).ToList();
        foreach (var table in schema.Where(row => (string)row[0]! == "table"))
        {
            var name = (string)table[1]!;
            var quoted = "\"" + name.Replace("\"", "\"\"") + "\"";
            var filter = beforeUpgrade && name is "domain_events" or "domain_event_deliveries"
                ? " WHERE event_id NOT IN ('old-config','old-active')" : "";
            snapshot.Add(JsonSerializer.Serialize(Rows(connection, $"SELECT * FROM {quoted}{filter}")
                .Select(row => JsonSerializer.Serialize(row)).Order(StringComparer.Ordinal)));
        }
        return [.. snapshot];
    }

    private static List<object?[]> Rows(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        var rows = new List<object?[]>();
        while (reader.Read())
            rows.Add(Enumerable.Range(0, reader.FieldCount)
                .Select(i => reader.IsDBNull(i) ? null : reader.GetValue(i)).ToArray());
        return rows;
    }
}
