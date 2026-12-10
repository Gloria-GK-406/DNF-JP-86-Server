using Dfo.Server.Persistence.Schema;
using Microsoft.Data.Sqlite;

namespace DbMigrate.Tests;

public sealed class SchemaVersionTests
{
    [Theory]
    [InlineData(63, "")]
    [InlineData(64, "daily")]
    [InlineData(64, "pcroom")]
    [InlineData(64, "hot-time")]
    [InlineData(64, "on-time")]
    [InlineData(88, "combined")]
    [InlineData(91, "")]
    public void Activity_candidate_databases_upgrade_without_losing_progress(int version, string activity)
    {
        var path = Unversioned.NewPath("combined-activities");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            (string Activity, string Table, string Values, string CheckedColumn, int Expected)[] ledgers =
            [
                ("daily", "event_attendance_day", "2370,'daily',7,100,2,1", "attended", 1),
                ("daily", "event_attendance_stage", "2370,'daily',7,1", "stage", 1),
                ("pcroom", "event_pcroom_timepoint", "'pcroom',7,100,80000,2,3", "claimed", 3),
                ("hot-time", "hot_time_progress", "71,'hot-time',100,121,1", "consumed", 121),
                ("on-time", "on_time_reward_occurrences", "123456,4", "recipient_count", 4),
            ];
            Execute(path, """
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO characters(character_id,account_id,name) VALUES(71,7,'kept');
                INSERT INTO event_configuration VALUES(2208,4,'{"SeasonId":"weekly"}',NULL,'{}');
                INSERT INTO event_attendance_week VALUES(2208,'weekly',7,100,4,1);
                INSERT INTO character_fatigue VALUES(71,25,40,123456);
                """);
            bool HasLedger(string name) => activity == "combined" || name == activity;
            foreach (var ledger in ledgers)
                Execute(path, HasLedger(ledger.Activity)
                    ? $"INSERT INTO {ledger.Table} VALUES ({ledger.Values});"
                    : $"DROP TABLE {ledger.Table};");
            if (activity == "combined")
                Execute(path, """
                    DROP TABLE event_adventurer_training;
                    DROP TABLE event_recommended_clear_runs;
                    DROP TABLE event_lucky_pick_draws;
                    DROP TABLE event_lucky_pick_day;
                    """);
            Execute(path, $"PRAGMA user_version={version};");

            var migrated = Migrator.Migrate(path, backup: false);

            Assert.Equal(((long)version, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(4, Scalar(path, "SELECT revision FROM event_configuration WHERE event_id=2208"));
            Assert.Equal(1, Scalar(path, "SELECT attendance_no FROM event_attendance_week WHERE account_id=7"));
            Assert.Equal(25, Scalar(path, "SELECT used FROM character_fatigue WHERE character_id=71"));
            foreach (var ledger in ledgers)
                Assert.Equal(HasLedger(ledger.Activity) ? ledger.Expected : 0,
                    Scalar(path, $"SELECT COALESCE(SUM({ledger.CheckedColumn}), 0) FROM {ledger.Table}"));
            _ = Unversioned.Open(path);
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_ninety_two_adds_fishing_without_changing_managed_events_or_characters()
    {
        var path = Unversioned.NewPath("fishing-v92");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE event_fishing_day;
                DROP TABLE event_fishing_native_day;
                PRAGMA user_version=92;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO characters(character_id,account_id,name) VALUES(71,7,'member');
                INSERT INTO event_configuration(event_id,revision,input) VALUES(7,5,'{}');
                """);

            var migrated = Migrator.Migrate(path, backup: false);

            Assert.Equal((92L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(1, Scalar(path, "SELECT COUNT(*) FROM characters WHERE character_id=71 AND account_id=7"));
            Assert.Equal(1, Scalar(path, "SELECT COUNT(*) FROM event_configuration WHERE event_id=7 AND revision=5"));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM event_fishing_day"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_ninety_three_adds_native_fishing_and_keeps_the_candidate_ledger()
    {
        var path = Unversioned.NewPath("fishing-native-v93");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE event_fishing_native_day;
                PRAGMA user_version=93;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO event_fishing_day(account_id,season_id,day,bait_claimed,attempts)
                VALUES(7,'season',123,1,4);
                """);
            var migrated = Migrator.Migrate(path, backup: false);
            Assert.Equal((93L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(4, Scalar(path, "SELECT attempts FROM event_fishing_day WHERE account_id=7"));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM event_fishing_native_day"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_ninety_four_adds_an_empty_fatigue_reward_ledger_and_preserves_accounts()
    {
        var path = Unversioned.NewPath("fatigue-reward-v94");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE event_fatigue_reward;
                PRAGMA user_version=94;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO characters(character_id,account_id,name) VALUES(71,7,'member');
                INSERT INTO event_fishing_native_day(account_id,season_id,day,progress)
                VALUES(7,'season',123,'{}');
                """);

            var migrated = Migrator.Migrate(path, backup: false);

            Assert.Equal((94L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM event_fatigue_reward"));
            Assert.Equal(1, Scalar(path, "SELECT COUNT(*) FROM event_fishing_native_day WHERE account_id=7"));
            Assert.Equal(1, Scalar(path, "SELECT COUNT(*) FROM characters WHERE character_id=71 AND account_id=7"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_eighty_seven_adds_adventurer_training_without_resetting_activities()
    {
        var path = Unversioned.NewPath("adventurer-training-v87");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE event_adventurer_training;
                PRAGMA user_version=87;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO event_configuration(event_id,revision,input) VALUES(2208,3,'kept');
                """);

            var migrated = Migrator.Migrate(path, backup: false);

            Assert.Equal((87L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(1, Scalar(path, "SELECT COUNT(*) FROM accounts WHERE account_id=7 AND m_id='kept'"));
            Assert.Equal(1, Scalar(path, "SELECT COUNT(*) FROM event_configuration WHERE event_id=2208 AND revision=3 AND input='kept'"));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM event_adventurer_training"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_eighty_six_adds_clear_progress_without_changing_pending_rounds()
    {
        var path = Unversioned.NewPath("slot-machine-v86");
        try
        {
            _ = Unversioned.Open(path);
            Execute(path, """
                ALTER TABLE event_slot_machine_day DROP COLUMN recommended_clears;
                PRAGMA user_version=86;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO event_slot_machine_day(account_id, season_id, game_day, settled, pending_reels)
                VALUES(7,'existing',42,2,9);
                """);

            var migrated = Migrator.Migrate(path, backup: false);

            Assert.Equal((86L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(1, Scalar(path, """
                SELECT COUNT(*) FROM event_slot_machine_day
                WHERE account_id=7 AND season_id='existing' AND game_day=42
                    AND settled=2 AND pending_reels=9 AND recommended_clears=0;
                """));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_eighty_five_adds_empty_slot_machine_progress_and_preserves_accounts_and_periods()
    {
        var path = Unversioned.NewPath("slot-machine-v85");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE event_slot_machine_day;
                PRAGMA user_version=85;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO event_configuration(event_id,revision,input) VALUES(2208,2,'{}');
                """);

            var migrated = Migrator.Migrate(path, backup: false);

            Assert.Equal((85L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM event_slot_machine_day"));
            Assert.Equal(1, Scalar(path, "SELECT COUNT(*) FROM accounts WHERE account_id=7 AND m_id='kept'"));
            Assert.Equal(1, Scalar(path, "SELECT COUNT(*) FROM event_configuration WHERE event_id=2208 AND revision=2"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_eighty_four_adds_empty_terra_standings_and_preserves_character_assets()
    {
        var path = Unversioned.NewPath("terra-race-v84");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE terra_race_best;
                PRAGMA user_version=84;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO characters(character_id,account_id,name) VALUES(71,7,'member');
                INSERT INTO character_stats(character_id,carried_gold) VALUES(71,897);
                INSERT INTO event_jewelry_battle(account_id,season_id,progress) VALUES(7,'kept-season','{}');
                """);

            var migrated = Migrator.Migrate(path, backup: false);

            Assert.Equal((84L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM terra_race_best"));
            Assert.Equal(1, Scalar(path, "SELECT COUNT(*) FROM event_jewelry_battle WHERE account_id=7 AND season_id='kept-season' AND progress='{}'"));
            Assert.Equal(897, Scalar(path, "SELECT carried_gold FROM character_stats WHERE character_id=71"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_eighty_three_adds_jewelry_battle_progress_and_preserves_mahjong_state()
    {
        var path = Unversioned.NewPath("jewelry-battle-v83");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE event_jewelry_battle;
                PRAGMA user_version=83;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO event_mahjong_day VALUES('season',7,100,'{}');
                """);

            var migrated = Migrator.Migrate(path, backup: false);

            Assert.Equal((83L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(1, Scalar(path, "SELECT COUNT(*) FROM accounts WHERE account_id=7 AND m_id='kept'"));
            Assert.Equal(1, Scalar(path, "SELECT COUNT(*) FROM event_mahjong_day WHERE season_id='season' AND account_id=7 AND day_start=100 AND state='{}'"));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM event_jewelry_battle"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_eighty_two_adds_empty_mahjong_storage_without_resetting_events()
    {
        var path = Unversioned.NewPath("mahjong-v82");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE event_mahjong_day;
                INSERT INTO event_configuration(event_id,revision,input) VALUES(2208,7,'{}');
                INSERT INTO event_consumed_runs VALUES(2208,'season',3,'run');
                PRAGMA user_version=82;
                """);

            var migrated = Migrator.Migrate(path, backup: false);

            Assert.Equal((82L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM event_mahjong_day"));
            Assert.Equal(7, Scalar(path, "SELECT revision FROM event_configuration WHERE event_id=2208"));
            Assert.Equal(1, Scalar(path, "SELECT COUNT(*) FROM event_consumed_runs WHERE event_id=2208"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_ninety_five_adds_empty_farm_growth_and_preserves_existing_character_gold()
    {
        var path = Unversioned.NewPath("farm-v95");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE event_farm_growth;
                PRAGMA user_version=95;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO characters(character_id,account_id,name) VALUES(71,7,'farmer');
                INSERT INTO character_stats(character_id,carried_gold) VALUES(71,897);
                """);

            var migrated = Migrator.Migrate(path, backup: false);

            Assert.Equal((95L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM event_farm_growth"));
            Assert.Equal(897, Scalar(path, "SELECT carried_gold FROM character_stats WHERE character_id=71"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_ninety_eight_adds_pair_puzzle_login_and_large_chance_counts()
    {
        var path = Unversioned.NewPath("pair-puzzle-v98");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE event_pair_puzzle;
                INSERT INTO accounts(account_id,m_id) VALUES(4,'puzzle-test');
                PRAGMA user_version=98;
                """);

            var result = Migrator.Migrate(path, backup: false);
            Assert.Equal((98L, (long)CharacterDatabaseSchema.Version), (result.From, result.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Execute(path, """
                INSERT INTO event_pair_puzzle (season_id,account_id,day_start,granted,used,points,matched)
                    SELECT 'test',account_id,1000,65536,3,30,7 FROM accounts WHERE account_id=4 AND m_id='puzzle-test';
                """);
            Assert.Equal(1, Scalar(path, """
                SELECT COUNT(*) FROM event_pair_puzzle WHERE season_id='test' AND account_id=4
                    AND granted=65536 AND used=3 AND points=30 AND matched=7 AND login_claimed=0;
                """));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_seventy_eight_preserves_rewards_and_allows_claiming_permanence_first()
    {
        var path = Unversioned.NewPath("growth-equipment-v78");
        try
        {
            _ = Unversioned.Open(path);
            const string table = "event_growth_equipment";
            using (var connection = new SqliteConnection($"Data Source={path}"))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = "SELECT sql FROM sqlite_schema WHERE type='table' AND name='event_growth_equipment';";
                var declaration = Assert.IsType<string>(command.ExecuteScalar());
                var old = declaration.Replace("CHECK(permanent IN (0,1))",
                    "CHECK(permanent IN (0,1) AND permanent <= reinforced)", StringComparison.Ordinal);
                Assert.NotEqual(declaration, old);
                command.CommandText = $"DROP TABLE {table}; {old}; PRAGMA user_version=78;";
                command.ExecuteNonQuery();
            }
            Execute(path, """
                INSERT INTO event_growth_equipment VALUES('archived',1,11,101,29,800,4,1,1);
                INSERT INTO event_growth_equipment VALUES('current',2,22,202,200,801,5,0,0);
                """);
            Assert.Throws<SqliteException>(() => Execute(path,
                "UPDATE event_growth_equipment SET permanent=1 WHERE account_id=2;"));

            var migrated = Migrator.Migrate(path, backup: false);
            Assert.Equal((78L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(1, Scalar(path, """
                SELECT COUNT(*) FROM event_growth_equipment WHERE season_id='archived' AND account_id=1
                    AND character_id=11 AND item_uid=101 AND points=29 AND day=800 AND daily_clears=4
                    AND reinforced=1 AND permanent=1;
                """));
            Execute(path, "UPDATE event_growth_equipment SET permanent=1 WHERE account_id=2;");
            Assert.Equal(1, Scalar(path, """
                SELECT COUNT(*) FROM event_growth_equipment WHERE season_id='current' AND account_id=2
                    AND character_id=22 AND item_uid=202 AND points=200 AND day=801 AND daily_clears=5
                    AND reinforced=0 AND permanent=1;
                """));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Theory]
    [InlineData("event_card_game")]
    [InlineData("event_beanstalk")]
    public void Version_sixty_five_reconciles_activity_tables_preserving_progress(string missingTable)
    {
        var path = Unversioned.NewPath("activity-v65");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO characters(character_id,account_id,name,level) VALUES(71,7,'member',86);
                INSERT INTO event_four_day_challenge VALUES('season',7,0,1,8,0);
                INSERT INTO event_beanstalk VALUES('season',71,2);
                INSERT INTO event_card_game VALUES(7,'season','{}');
                PRAGMA user_version=65;
                """);
            Execute(path, $"DROP TABLE {missingTable};");

            var migrated = Migrator.Migrate(path, backup: false);

            Assert.Equal((65L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(8, Scalar(path, "SELECT progress FROM event_four_day_challenge WHERE account_id=7"));
            Assert.Equal(missingTable == "event_beanstalk" ? 0 : 1,
                Scalar(path, "SELECT COUNT(*) FROM event_beanstalk WHERE character_id=71 AND stage=2"));
            Assert.Equal(missingTable == "event_card_game" ? 0 : 1,
                Scalar(path, "SELECT COUNT(*) FROM event_card_game WHERE account_id=7 AND season_id='season'"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_seventy_four_adds_the_phoenix_level_ledger_without_changing_weapon_progress()
    {
        var path = Unversioned.NewPath("phoenix-level-rewards-v74");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE event_phoenix_level_rewards;
                INSERT INTO event_phoenix_weapon VALUES('phoenix-lab',4,2,99,401000003,9,10,3,2,1,0);
                PRAGMA user_version=74;
                """);

            var migrated = Migrator.Migrate(path, backup: false);

            Assert.Equal((74L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM event_phoenix_level_rewards"));
            Assert.Equal(9, Scalar(path, "SELECT clears FROM event_phoenix_weapon WHERE item_uid=99"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_sixty_four_adds_empty_beanstalk_state_and_preserves_players()
    {
        var path = Unversioned.NewPath("beanstalk-v64");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE event_beanstalk;
                DROP TABLE event_card_game;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO characters(character_id,account_id,name,level) VALUES(71,7,'member',86);
                INSERT INTO event_four_day_challenge VALUES('season',7,0,1,8,0);
                PRAGMA user_version=64;
                """);

            var migrated = Migrator.Migrate(path, backup: false);

            Assert.Equal((64L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM event_beanstalk"));
            Assert.Equal(86, Scalar(path, "SELECT level FROM characters WHERE character_id=71"));
            Assert.Equal(8, Scalar(path, "SELECT progress FROM event_four_day_challenge WHERE account_id=7"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_sixty_three_adds_four_day_state_without_changing_other_activity_records()
    {
        var path = Unversioned.NewPath("four-day-challenge-v63");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE event_four_day_challenge;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO event_attendance_week VALUES(2208,'season',7,100,4,1);
                INSERT INTO event_consumed_runs VALUES(2208,'season',7,'run');
                PRAGMA user_version=63;
                """);

            var migrated = Migrator.Migrate(path, backup: false);

            Assert.Equal((63L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM event_four_day_challenge"));
            Assert.Equal(1, Scalar(path, "SELECT COUNT(*) FROM event_attendance_week WHERE attendance_no=1"));
            Assert.Equal(1, Scalar(path, "SELECT COUNT(*) FROM event_consumed_runs WHERE run_id='run'"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Earlier_phoenix_v67_keeps_its_state_and_receives_mainline_activity_tables()
    {
        var path = Unversioned.NewPath("phoenix-weapon-v67");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE event_lucky_balloon;
                DROP TABLE event_huge_pumpkin;
                DROP TABLE event_huge_pumpkin_daily_hits;
                INSERT INTO event_phoenix_weapon VALUES('phoenix-lab',4,2,99,401000003,9,10,3,2,1,0);
                PRAGMA user_version=67;
                """);

            var migrated = Migrator.Migrate(path, backup: false);

            Assert.Equal((67L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(1, Scalar(path, """
                SELECT COUNT(*) FROM event_phoenix_weapon
                WHERE season_id='phoenix-lab' AND account_id=4 AND item_uid=99
                    AND clears=9 AND reinforcements=2 AND permanent=1;
                """));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_seventy_three_adds_phoenix_progress_and_preserves_managed_events()
    {
        var path = Unversioned.NewPath("phoenix-weapon-v73");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE event_phoenix_weapon;
                INSERT INTO event_configuration(event_id,revision,input) VALUES(2208,7,'{}');
                INSERT INTO event_consumed_runs VALUES(2208,'previous',7,'kept-run');
                PRAGMA user_version=73;
                """);

            var migrated = Migrator.Migrate(path, backup: false);

            Assert.Equal((73L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM event_phoenix_weapon"));
            Assert.Equal(7, Scalar(path, "SELECT revision FROM event_configuration WHERE event_id=2208"));
            Assert.Equal(1, Scalar(path, "SELECT COUNT(*) FROM event_consumed_runs WHERE run_id='kept-run'"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_seventy_one_adds_empty_seria_decoration_progress_and_preserves_characters()
    {
        var path = Unversioned.NewPath("seria-decoration-v71");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE event_seria_decoration;
                PRAGMA user_version=71;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO characters(character_id,account_id,name,level) VALUES(71,7,'member',86);
                """);

            var migrated = Migrator.Migrate(path, backup: false);

            Assert.Equal((71L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM event_seria_decoration"));
            Assert.Equal(1, Scalar(path, "SELECT COUNT(*) FROM characters WHERE character_id=71 AND level=86"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_seventy_nine_adds_empty_phantom_progress_and_preserves_existing_state()
    {
        var path = Unversioned.NewPath("phantom-anvil-v79");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE phantom_anvil_progress;
                DROP TABLE event_snorkeling_accounts;
                PRAGMA user_version=79;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO characters(character_id,account_id,name,level) VALUES(71,7,'member',86);
                INSERT INTO event_configuration(event_id,revision,input) VALUES(2208,3,'kept');
                """);

            var migrated = Migrator.Migrate(path, backup: false);

            Assert.Equal((79L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM phantom_anvil_progress"));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM event_snorkeling_accounts"));
            Assert.Equal(1, Scalar(path, "SELECT COUNT(*) FROM characters WHERE character_id=71 AND level=86"));
            Assert.Equal(1, Scalar(path, "SELECT COUNT(*) FROM event_configuration WHERE event_id=2208 AND revision=3 AND input='kept'"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_eighty_adds_snorkeling_progress_and_preserves_phantom_progress()
    {
        var path = Unversioned.NewPath("snorkeling-v80");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE event_snorkeling_accounts;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO phantom_anvil_progress(account_id,season,claim_key,value)
                    VALUES(7,'phantom-season','attendance',3);
                PRAGMA user_version=80;
                """);

            var migrated = Migrator.Migrate(path, backup: false);

            Assert.Equal((80L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM event_snorkeling_accounts"));
            Assert.Equal(3, Scalar(path,
                "SELECT value FROM phantom_anvil_progress WHERE account_id=7 AND season='phantom-season' AND claim_key='attendance'"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_eighty_one_adds_guess_number_progress_and_preserves_snorkeling_progress()
    {
        var path = Unversioned.NewPath("guess-number-v81");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE event_guess_number;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO event_snorkeling_accounts VALUES(7,'summer',100,2,3,1,9,2);
                PRAGMA user_version=81;
                """);

            var migrated = Migrator.Migrate(path, backup: false);

            Assert.Equal((81L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM event_guess_number"));
            Assert.Equal(9, Scalar(path, "SELECT total_dives FROM event_snorkeling_accounts WHERE account_id=7 AND season_id='summer'"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_seventy_five_adds_starter_mail_ledger_without_changing_phoenix_claims()
    {
        var path = Unversioned.NewPath("phoenix-starter-v75");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE event_phoenix_starter_box;
                INSERT INTO event_phoenix_weapon VALUES('phoenix-lab',4,2,99,401000003,9,10,3,2,1,0);
                INSERT INTO event_phoenix_level_rewards VALUES('phoenix-lab',4,3);
                PRAGMA user_version=75;
                """);
            var migrated = Migrator.Migrate(path, backup: false);

            Assert.Equal((75L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM event_phoenix_starter_box"));
            Assert.Equal(3, Scalar(path, "SELECT claimed FROM event_phoenix_level_rewards WHERE account_id=4"));
            Assert.Equal(99, Scalar(path, "SELECT item_uid FROM event_phoenix_weapon WHERE account_id=4"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_sixty_adds_daily_challenge_ledgers_and_preserves_existing_entries()
    {
        var path = Unversioned.NewPath("daily-challenges-v60");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE character_daily_challenge_progress_events;
                DROP TABLE character_daily_challenge_periods;
                ALTER TABLE character_relations DROP COLUMN dungeon_id;
                PRAGMA user_version=60;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO characters(character_id,account_id,name,level) VALUES(71,7,'member',86);
                INSERT INTO character_daily_challenges(character_id,group_index,group_id,claimed_at) VALUES(71,2,3,'1234');
                INSERT INTO character_daily_challenge_entries(character_id,group_index,entry_index,track_like_id,value_a,value_b)
                VALUES(71,2,0,14755,1,0);
                """);

            var migrated = Migrator.Migrate(path, backup: false);

            Assert.Equal((60L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM character_daily_challenge_periods"));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM character_daily_challenge_progress_events"));
            Assert.Equal(1, Scalar(path, "SELECT COUNT(*) FROM character_daily_challenges WHERE character_id=71 AND group_index=2 AND claimed_at='1234'"));
            Assert.Equal(1, Scalar(path, "SELECT COUNT(*) FROM character_daily_challenge_entries WHERE character_id=71 AND track_like_id=14755 AND value_b=0"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_fifty_nine_adds_empty_account_hud_settings_and_preserves_existing_settings()
    {
        var path = Unversioned.NewPath("main-hud-v59");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE account_main_hud_settings;
                PRAGMA user_version=59;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO account_settings(account_id,main_game_option) VALUES(7,X'0102');
                """);

            var migrated = Migrator.Migrate(path, backup: false);

            Assert.Equal((59L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM account_main_hud_settings"));
            Assert.Equal(1, Scalar(path, "SELECT COUNT(*) FROM account_settings WHERE account_id=7 AND main_game_option=X'0102'"));
            Assert.Throws<SqliteException>(() => Execute(path, "INSERT INTO account_main_hud_settings VALUES(7, X'01')"));
            Execute(path, "INSERT INTO account_main_hud_settings VALUES(7, zeroblob(164))");
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_fifty_eight_adds_empty_mercenary_expeditions_and_preserves_characters()
    {
        var path = Unversioned.NewPath("mercenary-expeditions-v58");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE character_mercenary_expeditions;
                PRAGMA user_version=58;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO characters(character_id,account_id,name) VALUES(71,7,'member');
                INSERT INTO character_stats(character_id,carried_gold) VALUES(71,897);
                """);

            var migrated = Migrator.Migrate(path, backup: false);

            Assert.Equal((58L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM character_mercenary_expeditions"));
            Assert.Equal(897, Scalar(path, "SELECT carried_gold FROM character_stats WHERE character_id=71"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_fifty_seven_adds_empty_divorce_storage_without_changing_existing_characters()
    {
        var path = Unversioned.NewPath("marriage-divorce-v57");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE marriage_divorce_invitations;
                DROP TABLE marriage_divorce_cooldowns;
                PRAGMA user_version=57;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO characters(character_id,account_id,name,level) VALUES(71,7,'member',85);
                INSERT INTO character_stats(character_id,carried_gold) VALUES(71,2000000);
                """);
            var migrated = Migrator.Migrate(path, backup: false);

            Assert.Equal((57L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM marriage_divorce_invitations"));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM marriage_divorce_cooldowns"));
            Assert.Equal(2_000_000, Scalar(path, "SELECT carried_gold FROM character_stats WHERE character_id=71"));
            Assert.Null(Migrator.Migrate(path).Backup);
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_fifty_six_preserves_favor_and_starts_with_no_dye()
    {
        var path = Unversioned.NewPath("npc-dye-v56");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE character_npc_dye;
                PRAGMA user_version=56;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO characters(character_id,account_id,name) VALUES(71,7,'member');
                INSERT INTO character_npc_favor(character_id,npc_id,points,gifts_used,period_start_utc_ticks)
                VALUES(71,2,40000,3,23);
                """);

            var migrated = Migrator.Migrate(path, backup: false);
            Assert.Equal((56L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM character_npc_dye"));
            Assert.Equal(1, Scalar(path, """
                SELECT COUNT(*) FROM character_npc_favor
                WHERE character_id=71 AND npc_id=2 AND points=40000 AND gifts_used=3 AND period_start_utc_ticks=23;
                """));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_fifty_five_preserves_members_and_starts_without_designated_representatives()
    {
        var path = Unversioned.NewPath("guild-representatives-v55");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE guild_representatives;
                PRAGMA user_version=55;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO characters(character_id,account_id,name) VALUES(71,7,'member');
                INSERT INTO guilds(guild_id,name,name_key,promotion,level,created_at) VALUES(5,'Iris','IRIS','',1,0);
                INSERT INTO guild_members(membership_id,character_id,guild_id,is_leader,joined_at,memo)
                VALUES(17,71,5,1,23,'existing');
                """);

            var migrated = Migrator.Migrate(path, backup: false);
            Assert.Equal((55L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM guild_representatives"));
            Assert.Equal(1, Scalar(path, """
                SELECT COUNT(*) FROM guild_members
                WHERE membership_id=17 AND character_id=71 AND guild_id=5 AND is_leader=1 AND joined_at=23 AND memo='existing'
                """));
            Assert.Null(Migrator.Migrate(path).Backup);
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_fifty_four_resumes_only_a_pending_lock_matched_to_its_equipment_instance()
    {
        var path = Unversioned.NewPath("equipment-unlock-v54");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP INDEX idx_items_equipment_unlock_at;
                ALTER TABLE items DROP COLUMN equipment_unlock_at_utc_ticks;
                PRAGMA user_version=54;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO characters(character_id,account_id,name) VALUES(71,7,'member');
                INSERT INTO items(item_uid,item_core)
                VALUES(101,CAST(X'01'||zeroblob(80)||X'09' AS BLOB)), (102,CAST(X'01'||zeroblob(80)||X'05' AS BLOB)),
                      (103,CAST(X'01'||zeroblob(80)||X'07' AS BLOB));
                INSERT INTO item_slots(owner_scope,owner_id,list_type,slot_index,kind,id,core_uid,count)
                VALUES('character',71,0,9,'world',101,101,1), ('character',71,0,10,'world',102,102,1),
                      ('character',71,0,11,'world',103,103,1);
                INSERT INTO character_item_locks
                VALUES(71,9,0,9,2,3600), (71,6,0,10,2,3600), (71,7,0,11,1,3600);
                """);
            var earliest = DateTimeOffset.UtcNow.AddHours(1).UtcTicks;
            var migrated = Migrator.Migrate(path, backup: false);
            var latest = DateTimeOffset.UtcNow.AddHours(1).UtcTicks;

            Assert.Equal((54L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            var deadline = Scalar(path, "SELECT equipment_unlock_at_utc_ticks FROM items WHERE item_uid=101");
            Assert.InRange(deadline, earliest, latest);
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM items WHERE item_uid IN (102,103) AND equipment_unlock_at_utc_ticks IS NOT NULL"));
            Assert.Equal(3, Scalar(path, "SELECT COUNT(*) FROM character_item_locks"));
            Assert.Null(Migrator.Migrate(path).Backup);
            Assert.Equal(deadline, Scalar(path, "SELECT equipment_unlock_at_utc_ticks FROM items WHERE item_uid=101"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_fifty_adds_empty_npc_favor_storage_and_keeps_characters()
    {
        var path = Unversioned.NewPath("npc-favor-v50");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE character_npc_favor;
                PRAGMA user_version=50;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO characters(character_id,account_id,name,level) VALUES(71,7,'member',20);
                """);
            var migrated = Migrator.Migrate(path, backup: false);
            Assert.Equal((50L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(20, Scalar(path, "SELECT level FROM characters WHERE character_id=71"));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM character_npc_favor"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_forty_nine_adds_timed_effects_and_preserves_legacy_effect_magnitudes()
    {
        var path = Unversioned.NewPath("timed-item-effects-v49");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE character_timed_item_effects;
                PRAGMA user_version=49;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO characters(character_id,account_id,name) VALUES(71,7,'member');
                INSERT INTO character_item_effects(character_id,sort_order,item_id,value) VALUES(71,0,10004687,180);
                """);
            var migrated = Migrator.Migrate(path, backup: false);
            Assert.Equal((49L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(180, Scalar(path, "SELECT value FROM character_item_effects WHERE character_id=71 AND item_id=10004687"));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM character_timed_item_effects"));
            Assert.Null(Migrator.Migrate(path).Backup);
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Theory]
    [InlineData(20)]
    [InlineData(40)]
    public void Guild_branch_recovers_its_position_after_an_interrupted_pvp_upgrade(int guildVersion)
    {
        var path = Unversioned.NewPath($"guild-branch-v{guildVersion}");
        try
        {
            _ = Unversioned.Open(path);
            Execute(path, $"""
                INSERT INTO accounts(account_id,m_id) VALUES(7,'keep');
                INSERT INTO characters(character_id,account_id,name) VALUES(71,7,'member');
                INSERT INTO guilds(guild_id,name,name_key,promotion,created_at,gm_points) VALUES(3,'kept','KEPT','',1,9);
                INSERT INTO guild_members(membership_id,character_id,guild_id,is_leader,joined_at) VALUES(8301,71,3,1,7);
                INSERT INTO guild_gold_donations(guild_id,donor_character_id,donor_name,gold,points,donated_at)
                    VALUES(3,71,X'61',1000,1,7);
                CREATE TABLE character_pvp(character_id INTEGER PRIMARY KEY,pvp_grade INTEGER,pvp_rating_grade INTEGER,
                    skills_initialized INTEGER,pvp_rank_point INTEGER,pvp_stat_a INTEGER,pvp_win_streak INTEGER,pvp_lose_streak INTEGER);
                INSERT INTO character_pvp VALUES(71,5,4,1,0,88,0,0);
                DROP TABLE pvp_colosseum_runs;
                CREATE VIEW pvp_colosseum_runs AS SELECT 1;
                PRAGMA user_version={guildVersion};
                """);

            // Simulate a failure in the last PvP step, after the legacy character_pvp table is gone.
            Assert.Throws<SqliteException>(() => Migrator.Migrate(path, backup: false));
            Assert.Equal(20L, Scalar(path, "PRAGMA user_version"));
            Assert.Equal(0L, Scalar(path, "SELECT COUNT(*) FROM sqlite_schema WHERE name='character_pvp'"));
            Assert.Equal(guildVersion, Scalar(path, "SELECT guild_version FROM migration_guild_branch_resume"));
            Execute(path, "DROP VIEW pvp_colosseum_runs");

            var migrated = Migrator.Migrate(path, backup: false);
            Assert.Equal((20L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(5L, Scalar(path, "SELECT grade FROM character_pvp_record WHERE character_id=71 AND rating_grade=4"));
            Assert.Equal(88L, Scalar(path, "SELECT stat_a FROM character_pvp_legacy WHERE character_id=71"));
            Assert.Equal(9L, Scalar(path, "SELECT gm_points FROM guilds WHERE guild_id=3"));
            // Old v20 still needs its one-time ledger backfill; old v40 has already frozen attribution.
            Assert.Equal(guildVersion == 40 ? 0L : 8301L, Scalar(path,
                "SELECT COALESCE(membership_id,0) FROM guild_gold_donations WHERE donor_character_id=71"));
            Assert.Equal(0L, Scalar(path, "SELECT COUNT(*) FROM sqlite_schema WHERE name='migration_guild_branch_resume'"));
            Assert.Null(Migrator.Migrate(path).Backup);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    [Fact]
    public void Version_twenty_adds_colosseum_state_without_rewriting_existing_accounts()
    {
        var path = Unversioned.NewPath("pvp-colosseum-v20");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE pvp_colosseum_runs;
                PRAGMA user_version=20;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                """);
            var migrated = Migrator.Migrate(path, backup: false);
            Assert.Equal((20L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(1, Scalar(path, "SELECT COUNT(*) FROM accounts WHERE account_id=7"));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM pvp_colosseum_runs"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_eighteen_adds_daily_missions_and_keeps_existing_gp()
    {
        var path = Unversioned.NewPath("pvp-mission-v18");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE pvp_daily_mission_metrics;
                DROP TABLE pvp_daily_missions;
                PRAGMA user_version=18;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO pvp_matches(match_id,room_id,listener_port,channel_env,battle_mode,outcome_kind,winner,
                    records_result,game_day,completed_at)
                VALUES('old-total-match',1,44081,8,8,0,0,1,'2026-11-25',1795564800000);
                INSERT INTO account_pvp_total_match_rating_results
                    (match_id,account_id,season_id,placement_games,gp_before,gp_after,peak_gp)
                VALUES('old-total-match',7,1,1,1000,1020,0);
                """);
            var migrated = Migrator.Migrate(path, backup: false);
            Assert.Equal((18L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(1020, Scalar(path, "SELECT gp_after FROM account_pvp_total_match_rating_results WHERE account_id=7"));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM pvp_daily_missions"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_sixteen_upgrade_preserves_old_match_results_and_starts_an_empty_rating_journal()
    {
        var path = Unversioned.NewPath("pvp-rating-v16");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE IF EXISTS pvp_match_rating_results;
                PRAGMA user_version=16;
                INSERT INTO pvp_matches(match_id,room_id,listener_port,channel_env,battle_mode,outcome_kind,winner,
                    records_result,game_day,completed_at)
                VALUES('old-match',1,44060,8,1,0,0,0,'2026-11-25',1795564800000);
                INSERT INTO pvp_match_results(match_id,character_id,seat,team,outcome,kills,deaths,fled,
                    counts_toward_daily,previous_grade,grade,experience_change,experience,win_streak)
                VALUES('old-match',71,0,0,0,1,0,0,0,7,7,0,1250,0);
                """);

            var migrated = Migrator.Migrate(path, backup: false);
            Assert.Equal((16L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(1, Scalar(path, "SELECT COUNT(*) FROM pvp_match_results WHERE match_id='old-match' AND experience=1250"));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM pvp_match_rating_results"));

            const string insert = """
                PRAGMA foreign_keys=ON;
                INSERT INTO pvp_match_rating_results(match_id,character_id,season_id,placement_games,rp_before,rp_after,peak_rp)
                """;
            Assert.Throws<SqliteException>(() => Execute(path, insert + " VALUES('old-match',72,1,1,1000,1020,0);"));
            Assert.Throws<SqliteException>(() => Execute(path, insert + " VALUES('old-match',71,1,21,1000,1020,0);"));
            Execute(path, insert + " VALUES('old-match',71,1,1,1000,1020,0);");
            Assert.Throws<SqliteException>(() => Execute(path, insert + " VALUES('old-match',71,1,2,1020,1040,0);"));
            Assert.Equal(1020, Scalar(path, "SELECT rp_after FROM pvp_match_rating_results WHERE match_id='old-match' AND character_id=71"));
            Execute(path, "PRAGMA foreign_keys=ON; DELETE FROM pvp_match_results WHERE match_id='old-match';");
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM pvp_match_rating_results"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_seventeen_upgrade_adds_empty_account_gp_journal()
    {
        var path = Unversioned.NewPath("pvp-total-match-rating-v17");
        try
        {
            _ = Unversioned.Open(path);
            var freshShape = ShapeOf(path);
            Execute(path, """
                DROP TABLE account_pvp_total_match_rating_results;
                PRAGMA user_version=17;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO account_pvp_total_match_teams
                    (account_id,name,name_key,first_character_id,second_character_id,third_character_id)
                VALUES(7,'team','TEAM',71,72,73);
                """);
            var migrated = Migrator.Migrate(path, backup: false);
            Assert.Equal((17L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(freshShape, ShapeOf(path));
            Assert.Equal(1, Scalar(path, "SELECT COUNT(*) FROM account_pvp_total_match_teams WHERE account_id=7"));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM account_pvp_total_match_rating_results"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_fifteen_upgrade_adds_empty_total_match_teams_and_preserves_the_roster()
    {
        var path = Unversioned.NewPath("pvp-total-match-v15");
        try
        {
            _ = Unversioned.Open(path);
            Execute(path, """
                DROP TABLE account_pvp_total_match_teams;
                PRAGMA user_version=15;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO characters(character_id,account_id,name,job,grow_type,level,exp,slot_index) VALUES
                    (71,7,'one',1,0,70,0,0),(72,7,'two',2,0,70,0,2),(73,7,'three',3,0,70,0,4);
                """);
            var migrated = Migrator.Migrate(path, backup: false);
            Assert.Equal(15L, migrated.From);
            Assert.Equal(CharacterDatabaseSchema.Version, migrated.To);
            Assert.Equal(3, Scalar(path, "SELECT COUNT(*) FROM characters WHERE account_id=7"));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM account_pvp_total_match_teams"));
            _ = Unversioned.Open(path);
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_47_freezes_existing_membership_attribution_and_preserves_departure_behavior()
    {
        var path = Unversioned.NewPath("guild-identity-v47");
        try
        {
            _ = Unversioned.Open(path);
            Execute(path, """
                DROP VIEW guild_contribution_entries;
                DROP TABLE guild_representatives;
                DROP TABLE guild_members;
                CREATE TABLE guild_members (
                    character_id INTEGER PRIMARY KEY REFERENCES characters(character_id),
                    guild_id INTEGER NOT NULL REFERENCES guilds(guild_id) ON DELETE CASCADE,
                    is_leader INTEGER NOT NULL, joined_at INTEGER NOT NULL, donation_points INTEGER NOT NULL,
                    member_rank INTEGER NOT NULL, memo TEXT NOT NULL);
                ALTER TABLE guild_gold_donations DROP COLUMN membership_id;
                ALTER TABLE guild_monthly_contribution_events DROP COLUMN membership_id;
                ALTER TABLE guild_daily_contributions DROP COLUMN membership_id;
                ALTER TABLE guild_clear_contributions DROP COLUMN membership_id;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'keep');
                INSERT INTO characters(character_id,account_id,name) VALUES(71,7,'member');
                INSERT INTO guilds(guild_id,name,name_key,promotion,created_at) VALUES(3,'guild','GUILD','',1);
                INSERT INTO guild_members VALUES(71,3,1,100,5,4,'original memo');
                INSERT INTO guild_gold_donations(guild_id,donor_character_id,donor_name,gold,points,donated_at)
                    VALUES(3,71,X'61',1000,1,99),(3,71,X'61',2000,2,100),(3,71,X'61',3000,3,101);
                INSERT INTO guild_monthly_contribution_events(guild_id,character_id,character_name,source,event_key,earned_at,points)
                    VALUES(3,71,X'61',2,'day',101,10);
                INSERT INTO guild_daily_contributions(guild_id,character_id,kind,day,earned_at,points) VALUES(3,71,1,1,100,3);
                INSERT INTO guild_clear_contributions(guild_id,character_id,run_id,kind,day,earned_at,points)
                    VALUES(3,71,'run',2,1,99,4);
                INSERT INTO guild_red_packets(guild_id,sender_id,sender_account_id,sender_name,item_id,total_amount,
                    contribution_rate,shares,remaining,shares_left,issued_at,expires_at)
                    VALUES(3,71,7,'member',1,100,50,5,100,5,100,200);
                PRAGMA user_version=47;
                """);
            var migrated = Migrator.Migrate(path, backup: false);
            Assert.Equal((47L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            var id = Scalar(path, "SELECT membership_id FROM guild_members WHERE character_id=71 AND is_leader=1 AND memo='original memo'");
            Assert.True(id > 0);
            Assert.Equal(16, Scalar(path, "SELECT SUM(points) FROM guild_contribution_entries"));
            Assert.Equal(15, Scalar(path, $"SELECT SUM(points) FROM guild_contribution_entries WHERE membership_id={id}"));
            Assert.Equal(id, Scalar(path, "SELECT membership_id FROM guild_daily_contributions"));
            Assert.Equal(1, Scalar(path, "SELECT COUNT(*) FROM guild_clear_contributions WHERE membership_id IS NULL"));
            Assert.Equal(0, Scalar(path, "SELECT sender_departed FROM guild_red_packets"));
            Execute(path, """
                DELETE FROM guild_members WHERE character_id=71;
                INSERT INTO guild_members(character_id,guild_id,is_leader,joined_at) VALUES(71,3,1,100);
                """);
            Assert.NotEqual(id, Scalar(path, "SELECT membership_id FROM guild_members WHERE character_id=71"));
            Assert.Equal(1, Scalar(path, "SELECT sender_departed FROM guild_red_packets"));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM guild_contribution_entries JOIN guild_members USING(membership_id)"));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM pragma_foreign_key_check"));
            Assert.Equal(migrated.To, Migrator.Migrate(path, backup: false).From);
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_46_adds_unset_medal_aura_without_changing_the_guild()
    {
        var path = Unversioned.NewPath("guild-medal-aura-v46");
        try
        {
            _ = Unversioned.Open(path);
            Execute(path, """
                ALTER TABLE guilds DROP COLUMN medal_aura_frame;
                ALTER TABLE guilds DROP COLUMN medal_aura_symbol;
                PRAGMA user_version=46;
                INSERT INTO guilds(guild_id,name,name_key,promotion,created_at,gm_points)
                    VALUES(3,'kept','kept','',1800000000,42);
                """);
            var migrated = Migrator.Migrate(path, backup: false);
            Assert.Equal((46L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(-1, Scalar(path, "SELECT medal_aura_symbol FROM guilds WHERE guild_id=3"));
            Assert.Equal(-1, Scalar(path, "SELECT medal_aura_frame FROM guilds WHERE guild_id=3"));
            Assert.Equal(42, Scalar(path, "SELECT gm_points FROM guilds WHERE guild_id=3"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_45_adds_empty_extensions_and_keeps_dungeon_progress()
    {
        var path = Unversioned.NewPath("guild-extension-v45");
        try
        {
            _ = Unversioned.Open(path);
            Execute(path, """
                DROP TABLE guild_dungeon_extensions;
                PRAGMA user_version=45;
                INSERT INTO guilds(guild_id,name,name_key,promotion,created_at) VALUES(3,'kept','kept','',1800000000);
                INSERT INTO guild_dungeon_progress(guild_id,period_start,style_id,dungeon_id,clear_count)
                    VALUES(3,1800000000,0,8500,100);
                """);
            var migrated = Migrator.Migrate(path, backup: false);
            Assert.Equal((45L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(100, Scalar(path, "SELECT clear_count FROM guild_dungeon_progress WHERE guild_id=3"));
            Assert.Equal(0, Scalar(path, "SELECT count(*) FROM guild_dungeon_extensions"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_43_preserves_dated_donations_in_the_contribution_view()
    {
        var path = Unversioned.NewPath("guild-month-v43");
        try
        {
            _ = Unversioned.Open(path);
            Execute(path, """
                DROP VIEW guild_contribution_entries;
                DROP TABLE guild_monthly_contribution_rewards;
                DROP TABLE guild_monthly_contribution_events;
                PRAGMA user_version=43;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO characters(character_id,account_id,name,job,grow_type,level,exp)
                    VALUES(71,7,'kept',0,0,50,0);
                INSERT INTO guilds(guild_id,name,name_key,promotion,created_at) VALUES(3,'kept','kept','',1800000000);
                INSERT INTO guild_gold_donations(guild_id,donor_character_id,donor_name,gold,points,donated_at)
                    VALUES(3,71,X'6B657074',10000,10,1800000000);
                """);
            var migrated = Migrator.Migrate(path, backup: false);
            Assert.Equal((43L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(10, Scalar(path, "SELECT points FROM guild_contribution_entries WHERE source=3"));
            Assert.Equal(0, Scalar(path, "SELECT count(*) FROM guild_monthly_contribution_rewards"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_42_adds_repeat_bonus_without_mixing_it_with_old_clears()
    {
        var path = Unversioned.NewPath("guild-repeat-v42");
        try
        {
            _ = Unversioned.Open(path);
            Execute(path, """
                DROP TABLE guild_dungeon_repeat_bonus;
                PRAGMA user_version=42;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO characters(character_id,account_id,name,job,grow_type,level,exp) VALUES(71,7,'kept',0,0,50,0);
                INSERT INTO guild_clear_contributions(character_id,run_id,kind,day,earned_at,points)
                VALUES(71,'earlier',1,739000,1800000000,10);
                """);
            var migrated = Migrator.Migrate(path, backup: false);
            Assert.Equal((42L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(10, Scalar(path, "SELECT points FROM guild_clear_contributions WHERE character_id=71"));
            Assert.Equal(0, Scalar(path, "SELECT count(*) FROM guild_dungeon_repeat_bonus"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_41_adds_clear_contributions_and_keeps_daily_rewards()
    {
        var path = Unversioned.NewPath("guild-clear-v41");
        try
        {
            _ = Unversioned.Open(path);
            Execute(path, """
                DROP TABLE guild_clear_contributions;
                PRAGMA user_version=41;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO characters(character_id,account_id,name,job,grow_type,level,exp) VALUES(71,7,'kept',0,0,50,0);
                INSERT INTO guild_daily_contributions(character_id,kind,day,earned_at,points) VALUES(71,1,739000,1800000000,3);
                """);
            var migrated = Migrator.Migrate(path, backup: false);
            Assert.Equal((41L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(3, Scalar(path, "SELECT points FROM guild_daily_contributions WHERE character_id=71"));
            Assert.Equal(0, Scalar(path, "SELECT count(*) FROM guild_clear_contributions"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_40_adds_daily_contributions_and_keeps_red_packets()
    {
        var path = Unversioned.NewPath("guild-daily-v40");
        try
        {
            _ = Unversioned.Open(path);
            Execute(path, """
                DROP TABLE guild_daily_contributions;
                PRAGMA user_version=40;
                INSERT INTO guild_red_packets(guild_id,sender_id,sender_account_id,sender_name,item_id,total_amount,
                    contribution_rate,shares,remaining,shares_left,issued_at,expires_at,settled_at,contribution)
                VALUES(1,71,7,'sender',490003266,5000,80,5,0,0,1,2,2,40);
                """);
            var migrated = Migrator.Migrate(path, backup: false);
            Assert.Equal((40L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(40, Scalar(path, "SELECT contribution FROM guild_red_packets"));
            Assert.Equal(0, Scalar(path, "SELECT count(*) FROM guild_daily_contributions"));
            Assert.Equal(1, Scalar(path, "SELECT count(*) FROM sqlite_master WHERE name='ix_guild_daily_contributions_guild'"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_two_upgrade_adds_activity_state_without_changing_character_fatigue()
    {
        var path = Unversioned.NewPath("activity-v2");
        try
        {
            _ = Unversioned.Open(path);
            Execute(path, """
                DROP TABLE event_activation_state;
                DROP TABLE IF EXISTS fatigue_consumption_settings;
                PRAGMA user_version=2;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO characters(character_id,account_id,name,job,grow_type,level,exp) VALUES(71,7,'kept',0,0,1,0);
                INSERT INTO character_fatigue(character_id,used,consumed_today,updated_at) VALUES(71,25,40,123456);
                """);
            var migrated = Migrator.Migrate(path, backup: false);
            Assert.Equal(2L, migrated.From);
            Assert.Equal(CharacterDatabaseSchema.Version, migrated.To);
            Assert.Equal(25, Scalar(path, "SELECT used FROM character_fatigue WHERE character_id=71"));
            Assert.Equal(40, Scalar(path, "SELECT consumed_today FROM character_fatigue WHERE character_id=71"));
            Assert.Equal(123456, Scalar(path, "SELECT updated_at FROM character_fatigue WHERE character_id=71"));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM sqlite_master WHERE name='fatigue_consumption_settings'"));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM event_activation_state"));
            _ = Unversioned.Open(path);
            Assert.Null(Migrator.Migrate(path, backup: false).Backup);
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_three_upgrade_opens_the_slots_of_characters_that_finished_649_or_650()
    {
        var path = Unversioned.NewPath("slot-expansion-v3");
        try
        {
            _ = Unversioned.Open(path);
            Execute(path, """
                PRAGMA user_version=3;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO characters(character_id,account_id,name,job,grow_type,level,exp,ex_equip_slot_stat) VALUES
                    (71,7,'none',0,0,70,0,0),(72,7,'support',0,0,70,0,0),(73,7,'stone',0,0,70,0,0),
                    (74,7,'both',0,0,70,0,0),(75,7,'kept',0,0,70,0,2),(76,7,'carried',0,0,70,0,0);
                INSERT INTO character_invisible_flags(character_id,slot_index,flag_value) VALUES
                    (71,674,1),(72,649,1),(73,650,1),(74,649,1),(74,650,1),(75,649,1),(76,649,0);
                """);
            var migrated = Migrator.Migrate(path, backup: false);
            Assert.Equal(3L, migrated.From);
            Assert.Equal(CharacterDatabaseSchema.Version, migrated.To);
            Assert.Equal(0, Scalar(path, "SELECT ex_equip_slot_stat FROM characters WHERE character_id=71"));
            Assert.Equal(1, Scalar(path, "SELECT ex_equip_slot_stat FROM characters WHERE character_id=72"));
            Assert.Equal(2, Scalar(path, "SELECT ex_equip_slot_stat FROM characters WHERE character_id=73"));
            Assert.Equal(3, Scalar(path, "SELECT ex_equip_slot_stat FROM characters WHERE character_id=74"));
            Assert.Equal(3, Scalar(path, "SELECT ex_equip_slot_stat FROM characters WHERE character_id=75"));
            Assert.Equal(0, Scalar(path, "SELECT ex_equip_slot_stat FROM characters WHERE character_id=76"));
            Assert.Equal(7, Scalar(path, "SELECT COUNT(*) FROM character_invisible_flags"));
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_four_upgrade_adds_character_relations_and_keeps_the_characters()
    {
        var path = Unversioned.NewPath("relations-v4");
        try
        {
            _ = Unversioned.Open(path);
            Execute(path, """
                DROP TABLE character_relations;
                PRAGMA user_version=4;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO characters(character_id,account_id,name,job,grow_type,level,exp) VALUES
                    (71,7,'first',3,1,61,123),(72,7,'second',4,0,62,456);
                """);
            var migrated = Migrator.Migrate(path, backup: false);
            Assert.Equal(4L, migrated.From);
            Assert.Equal(CharacterDatabaseSchema.Version, migrated.To);
            Assert.Equal(2, Scalar(path, "SELECT COUNT(*) FROM characters"));
            Assert.Equal(123, Scalar(path, "SELECT exp FROM characters WHERE character_id=71 AND name='first' AND level=61"));
            Assert.Equal(1, Scalar(path, "SELECT COUNT(*) FROM sqlite_master WHERE type='index' AND name='ix_character_relations_target'"));
            Execute(path, "INSERT INTO character_relations(owner_id,target_id,kind,created_at) VALUES(71,72,1,1800000000),(72,71,2,1800000001);");
            Assert.Equal(2, Scalar(path, "SELECT COUNT(*) FROM character_relations"));
            _ = Unversioned.Open(path);
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_sixty_one_upgrade_preserves_friend_and_blacklist_rows_and_adds_recent_partner_dungeon()
    {
        var path = Unversioned.NewPath("relations-v61");
        try
        {
            _ = Unversioned.Open(path);
            Execute(path, """
                ALTER TABLE character_relations DROP COLUMN dungeon_id;
                PRAGMA user_version=61;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO characters(character_id,account_id,name,job,grow_type,level,exp) VALUES
                    (71,7,'first',3,1,61,123),(72,7,'second',4,0,62,456);
                INSERT INTO character_relations(owner_id,target_id,kind,created_at) VALUES
                    (71,72,1,1800000000),(71,72,2,1800000001);
                """);

            var migrated = Migrator.Migrate(path, backup: false);
            Assert.Equal((61L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(2, Scalar(path, "SELECT COUNT(*) FROM character_relations WHERE dungeon_id IS NULL"));
            Assert.Equal(1, Scalar(path, "SELECT COUNT(*) FROM character_relations WHERE kind=1 AND created_at=1800000000"));
            Execute(path, "INSERT INTO character_relations(owner_id,target_id,kind,created_at,dungeon_id) VALUES(71,72,3,1800000002,144);");
            Assert.Equal(144, Scalar(path, "SELECT dungeon_id FROM character_relations WHERE kind=3"));
            _ = Unversioned.Open(path);
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }

    [Fact]
    public void Version_six_upgrade_adds_the_auction_tables_and_keeps_every_character()
    {
        var path = Unversioned.NewPath("auction-v6");
        var fresh = Unversioned.NewPath("auction-fresh");
        try
        {
            _ = Unversioned.Open(fresh);
            _ = Unversioned.Open(path);
            // A version 6 database has no auction tables yet.
            Execute(path, """
                DROP TABLE auction_trades;
                DROP TABLE auction_custody;
                DROP TABLE auction_listings;
                PRAGMA user_version=6;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO characters(character_id,account_id,name,job,grow_type,level,exp,slot_index) VALUES
                    (71,7,'first',0,0,86,123,0);
                """);

            var migrated = Migrator.Migrate(path, backup: false);

            Assert.Equal((6L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(3, Scalar(path, "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name LIKE 'auction_%'"));
            Assert.Equal(86, Scalar(path, "SELECT level FROM characters WHERE character_id=71"));
            Assert.Equal(ShapeOf(fresh), ShapeOf(path));
            _ = Unversioned.Open(path);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
            File.Delete(fresh);
        }
    }

    [Fact]
    public void Version_five_upgrade_drops_manage_level_and_keeps_every_character()
    {
        var path = Unversioned.NewPath("adventure-group-v5");
        var fresh = Unversioned.NewPath("adventure-group-fresh");
        try
        {
            _ = Unversioned.Open(fresh);
            _ = Unversioned.Open(path);
            // A version 5 database still has the per-character column nothing ever wrote.
            Execute(path, """
                ALTER TABLE characters ADD COLUMN manage_level INTEGER NOT NULL DEFAULT 0;
                PRAGMA user_version=5;
                INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');
                INSERT INTO characters(character_id,account_id,name,job,grow_type,level,exp,slot_index,manage_level) VALUES
                    (71,7,'first',0,0,86,123,0,0),(72,7,'second',1,0,70,45,1,3);
                """);

            var migrated = Migrator.Migrate(path, backup: false);

            Assert.Equal((5L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));
            Assert.Equal(0, Scalar(path, "SELECT COUNT(*) FROM pragma_table_info('characters') WHERE name='manage_level'"));
            Assert.Equal(2, Scalar(path, "SELECT COUNT(*) FROM characters WHERE account_id=7"));
            Assert.Equal(86, Scalar(path, "SELECT level FROM characters WHERE character_id=71"));
            Assert.Equal(45, Scalar(path, "SELECT exp FROM characters WHERE character_id=72"));
            Assert.Equal(ShapeOf(fresh), ShapeOf(path));
            _ = Unversioned.Open(path);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
            File.Delete(fresh);
        }
    }

    /// <summary>
    /// An unversioned database with what the old server left in it comes out of the tool in
    /// exactly the shape the server builds a new one in.
    /// </summary>
    /// <remarks>
    /// The server only checks the version, so a migration that stamped the version without
    /// reaching the shape would be accepted and fail later on whatever statement met the
    /// difference. This is what holds the two to the same thing.
    /// </remarks>
    [Fact]
    [Trait("Category", "Unit")]
    public void A_migrated_database_has_exactly_the_shape_the_server_builds()
    {
        var fresh = Unversioned.NewPath("fresh");
        var migrated = Unversioned.NewPath("migrated");
        try
        {
            _ = Unversioned.Open(fresh);
            Unversioned.CreateUnstamped(migrated);
            Execute(migrated, """
                CREATE TABLE login_tickets(ticket TEXT PRIMARY KEY);
                CREATE TABLE schema_migrations(name TEXT PRIMARY KEY, applied_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP);
                CREATE TABLE marriage_housing_migrations(version INTEGER PRIMARY KEY, applied_at INTEGER NOT NULL);
                CREATE UNIQUE INDEX idx_item_slots_account_slot ON item_slots(owner_id,slot_index) WHERE owner_scope='account';
                DROP INDEX idx_mailbox_pending_equipment_uid;
                ALTER TABLE mailbox_attachments DROP COLUMN asset_kind;
                ALTER TABLE mailbox_messages ADD COLUMN gold INTEGER NOT NULL DEFAULT 0;
                ALTER TABLE mailbox_recipients ADD COLUMN received_gold_flag INTEGER NOT NULL DEFAULT 0;
                ALTER TABLE characters ADD COLUMN skill_tree_index INTEGER NOT NULL DEFAULT -1;
                ALTER TABLE characters ADD COLUMN appearance_blob BLOB;
                ALTER TABLE accounts ADD COLUMN cube_black INTEGER NOT NULL DEFAULT 0;
                """);

            Unversioned.Migrate(migrated);

            Assert.Equal(ShapeOf(fresh), ShapeOf(migrated));
            Assert.Equal(CharacterDatabaseSchema.Version, Scalar(migrated, "PRAGMA user_version"));
            _ = Unversioned.Open(migrated);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(fresh);
            File.Delete(migrated);
        }
    }

    [Theory]
    [Trait("Category", "Unit")]
    [InlineData(0)]
    [InlineData(CharacterDatabaseSchema.Version + 1)]
    public void The_server_refuses_a_database_in_another_version(int version)
    {
        var path = Unversioned.NewPath("refused");
        try
        {
            Unversioned.CreateUnstamped(path);
            Execute(path, $"PRAGMA user_version={version};");

            var refusal = Assert.Throws<InvalidOperationException>(() => Unversioned.Open(path));
            Assert.Contains("DbMigrate", refusal.Message, StringComparison.Ordinal);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void The_dice_board_upgrade_adds_empty_progress_and_keeps_existing_accounts()
    {
        var path = Unversioned.NewPath("dice-board-v100");
        try
        {
            Unversioned.CreateUnstamped(path);
            Execute(path, """
                DROP TABLE event_dice_board;
                INSERT INTO accounts(account_id, m_id) VALUES(7, 'kept');
                PRAGMA user_version=100;
                """);

            var result = Migrator.Migrate(path, backup: false);
            Assert.Equal((100L, (long)CharacterDatabaseSchema.Version), (result.From, result.To));
            Assert.Equal(1L, Scalar(path, "SELECT COUNT(*) FROM accounts WHERE account_id=7 AND m_id='kept'"));
            Assert.Equal(0L, Scalar(path, "SELECT COUNT(*) FROM event_dice_board"));
            Execute(path, "INSERT INTO event_dice_board VALUES(7, 'initial', 700000, 27, 2, 3, 19, NULL);");
            Assert.Throws<SqliteException>(() => Execute(path, "UPDATE event_dice_board SET position=28;"));
            _ = Unversioned.Open(path);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void The_database_is_backed_up_before_anything_changes_and_a_current_one_is_left_alone()
    {
        var path = Unversioned.NewPath("backup");
        string? backup = null;
        try
        {
            Unversioned.CreateUnstamped(path);
            Execute(path, "INSERT INTO accounts(account_id,m_id) VALUES(7,'kept');");

            var first = Migrator.Migrate(path);
            backup = first.Backup;

            Assert.Equal((0L, (long)CharacterDatabaseSchema.Version), (first.From, first.To));
            Assert.True(File.Exists(backup));
            Assert.Equal(0L, Scalar(backup!, "PRAGMA user_version"));
            Assert.Equal(1L, Scalar(backup!, "SELECT COUNT(*) FROM accounts WHERE m_id='kept'"));

            var again = Migrator.Migrate(path);
            Assert.Null(again.Backup);
            Assert.Equal(again.From, again.To);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
            if (backup is not null) File.Delete(backup);
        }
    }

    /// <summary>Every table's columns, every index and every trigger, in a fixed order.</summary>
    private static string[] ShapeOf(string path)
    {
        using var connection = new SqliteConnection($"Data Source={path}");
        connection.Open();
        var shape = new List<string>();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT m.name||'.'||c.name||':'||c.type||':'||c."notnull"||':'||IFNULL(c.dflt_value,'')||':'||c.pk
            FROM sqlite_master m JOIN pragma_table_info(m.name) c
            WHERE m.type='table' AND m.name NOT LIKE 'sqlite_%'
            UNION ALL
            SELECT m.type||' '||m.name||' on '||m.tbl_name||': '||IFNULL(m.sql,'')
            FROM sqlite_master m WHERE m.type IN ('index','trigger')
            ORDER BY 1;
            """;
        using var reader = command.ExecuteReader();
        while (reader.Read()) shape.Add(reader.GetString(0));
        return [.. shape];
    }

    private static void Execute(string path, string sql)
    {
        using var connection = new SqliteConnection($"Data Source={path}");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static long Scalar(string path, string sql)
    {
        using var connection = new SqliteConnection($"Data Source={path}");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt64(command.ExecuteScalar());
    }
}
