using Microsoft.Data.Sqlite;

namespace Dfo.Server.Persistence.Schema;

/// <summary>
/// The one place the character database's shape is declared.
/// </summary>
/// <remarks>
/// The server supports exactly one shape, the one written below, and stamps it with
/// <see cref="Version"/> in the database's <c>user_version</c>. A database with no tables is
/// built in that shape and stamped; one stamped with <see cref="Version"/> is used as it is; any
/// other is refused. Bringing an older database up to this shape is not the server's work: it is
/// <c>Tool/DbMigrate</c>, run while the server is stopped, which keeps every step from an older
/// shape to this one. Changing anything declared here therefore means raising
/// <see cref="Version"/> and giving that tool the step that gets there.
///
/// Nothing else declares a table.
/// </remarks>
internal static class CharacterDatabaseSchema
{
    /// <summary>The shape this server reads and writes, as stamped in <c>user_version</c>.</summary>
    public const int Version = 104;

    internal const string PcRoomTimePointDeclaration = """
        CREATE TABLE IF NOT EXISTS event_pcroom_timepoint (
            season_id TEXT NOT NULL,
            account_id INTEGER NOT NULL REFERENCES accounts(account_id) ON DELETE CASCADE,
            day_start INTEGER NOT NULL,
            online_ms INTEGER NOT NULL DEFAULT 0 CHECK(online_ms >= 0),
            credited_until INTEGER NOT NULL DEFAULT 0,
            claimed INTEGER NOT NULL DEFAULT 0 CHECK(claimed BETWEEN 0 AND 15),
            CHECK (day_start <> -1 OR (online_ms = 0 AND credited_until = 0)),
            PRIMARY KEY(season_id, account_id, day_start)
        );
        """;

    internal const string PvpTotalMatchTeamsDeclaration = """
        CREATE TABLE IF NOT EXISTS account_pvp_total_match_teams (
            account_id INTEGER PRIMARY KEY REFERENCES accounts(account_id) ON DELETE CASCADE,
            name TEXT NOT NULL,
            name_key TEXT NOT NULL UNIQUE,
            first_character_id INTEGER NOT NULL,
            second_character_id INTEGER NOT NULL,
            third_character_id INTEGER NOT NULL,
            CHECK (first_character_id <> second_character_id AND first_character_id <> third_character_id
                AND second_character_id <> third_character_id)
        );
        """;

    internal const string PvpMatchRatingResultsDeclaration = """
        CREATE TABLE IF NOT EXISTS pvp_match_rating_results (
            rating_result_id INTEGER PRIMARY KEY,
            match_id TEXT NOT NULL,
            character_id INTEGER NOT NULL,
            season_id INTEGER NOT NULL CHECK (season_id > 0),
            placement_games INTEGER NOT NULL CHECK (placement_games BETWEEN 1 AND 20),
            rp_before INTEGER NOT NULL CHECK (rp_before >= 100),
            rp_after INTEGER NOT NULL CHECK (rp_after >= 100),
            peak_rp INTEGER NOT NULL CHECK (peak_rp >= 0),
            UNIQUE (match_id, character_id),
            FOREIGN KEY (match_id, character_id) REFERENCES pvp_match_results(match_id, character_id) ON DELETE CASCADE
        );
        """;

    internal const string PvpMatchRatingResultsIndexDeclaration = """
        CREATE INDEX IF NOT EXISTS ix_pvp_match_rating_results_latest
        ON pvp_match_rating_results(character_id, season_id, rating_result_id DESC);
        """;

    internal const string PvpTotalMatchRatingResultsDeclaration = """
        CREATE TABLE IF NOT EXISTS account_pvp_total_match_rating_results (
            rating_result_id INTEGER PRIMARY KEY,
            match_id TEXT NOT NULL REFERENCES pvp_matches(match_id) ON DELETE CASCADE,
            account_id INTEGER NOT NULL REFERENCES accounts(account_id) ON DELETE CASCADE,
            season_id INTEGER NOT NULL CHECK (season_id > 0),
            placement_games INTEGER NOT NULL CHECK (placement_games BETWEEN 1 AND 20),
            gp_before INTEGER NOT NULL CHECK (gp_before >= 100),
            gp_after INTEGER NOT NULL CHECK (gp_after >= 100),
            peak_gp INTEGER NOT NULL CHECK (peak_gp >= 0),
            UNIQUE (match_id, account_id)
        );
        """;

    internal const string PvpTotalMatchRatingResultsIndexDeclaration = """
        CREATE INDEX IF NOT EXISTS ix_pvp_total_match_rating_results_latest
        ON account_pvp_total_match_rating_results(account_id, season_id, rating_result_id DESC);
        """;

    internal const string PvpDailyMissionsDeclaration = """
        CREATE TABLE IF NOT EXISTS pvp_daily_missions (
            character_id INTEGER NOT NULL REFERENCES characters(character_id) ON DELETE CASCADE,
            game_day TEXT NOT NULL,
            mission_id INTEGER NOT NULL,
            progress INTEGER NOT NULL CHECK (progress > 0),
            reward_match_id TEXT,
            PRIMARY KEY (character_id, game_day, mission_id)
        );
        """;

    internal const string PvpDailyMissionMetricsDeclaration = """
        CREATE TABLE IF NOT EXISTS pvp_daily_mission_metrics (
            character_id INTEGER NOT NULL REFERENCES characters(character_id) ON DELETE CASCADE,
            game_day TEXT NOT NULL,
            mission_id INTEGER NOT NULL,
            metric INTEGER NOT NULL,
            value INTEGER NOT NULL CHECK (value >= 0),
            PRIMARY KEY (character_id, game_day, mission_id, metric)
        );
        """;

    internal const string PvpColosseumDeclaration = """
        CREATE TABLE IF NOT EXISTS pvp_colosseum_runs (
            run_id TEXT PRIMARY KEY,
            kind INTEGER NOT NULL CHECK(kind IN (0,7)),
            owner_id INTEGER NOT NULL,
            recipient INTEGER NOT NULL REFERENCES characters(character_id) ON DELETE CASCADE,
            entry_day TEXT NOT NULL,
            wins INTEGER NOT NULL CHECK(wins>=0) DEFAULT 0,
            losses INTEGER NOT NULL CHECK(losses>=0) DEFAULT 0,
            prizes TEXT NOT NULL DEFAULT '[]',
            closed INTEGER NOT NULL CHECK(closed IN (0,1)) DEFAULT 0
        );
        """;
    internal const string PvpColosseumIndex = """
        CREATE UNIQUE INDEX IF NOT EXISTS ix_pvp_colosseum_open
        ON pvp_colosseum_runs(kind, owner_id) WHERE closed=0;
        CREATE INDEX IF NOT EXISTS ix_pvp_colosseum_entry_day
        ON pvp_colosseum_runs(kind, owner_id, entry_day);
        """;

    private static readonly string[] Tables = (TableDeclarations + "\n" + PvpTotalMatchTeamsDeclaration + "\n"
        + PvpMatchRatingResultsDeclaration + "\n" + PvpTotalMatchRatingResultsDeclaration + "\n" + PvpDailyMissionsDeclaration
        + "\n" + PvpDailyMissionMetricsDeclaration + "\n" + PvpColosseumDeclaration + "\n" + PcRoomTimePointDeclaration)
        .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static readonly string[] Indexes = (IndexDeclarations + "\n" + PvpMatchRatingResultsIndexDeclaration + "\n"
        + PvpTotalMatchRatingResultsIndexDeclaration + "\n" + PvpColosseumIndex)
        .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>Builds an empty database, or checks that an existing one is in this shape.</summary>
    public static void Ensure(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        using var connection = new SqliteConnection(connectionString);
        connection.Open();
        Ensure(connection);
    }

    /// <summary>The same, on a connection the caller already holds.</summary>
    public static void Ensure(SqliteConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        KeepWritersAndReadersApart(connection);
        if (VersionOf(connection) == Version) return;

        using var transaction = connection.BeginTransaction(deferred: false);
        var version = VersionOf(connection, transaction);
        if (version == Version)
        {
            transaction.Commit();
            return;
        }

        if (version != 0 || !IsEmpty(connection, transaction))
        {
            throw new InvalidOperationException(
                $"The database is at schema version {version} and this server needs {Version}. "
                + "Stop the server, back the database up and run Tool/DbMigrate on it.");
        }

        DeclareTables(connection, transaction);
        DeclareIndexes(connection, transaction);
        DeclareEquipmentUnlockDeadlineIndex(connection, transaction);
        Stamp(connection, transaction, Version);
        transaction.Commit();
    }

    /// <summary>Creates every declared table and trigger that does not exist yet.</summary>
    /// <remarks>Also the migration tool's way of giving an older database the tables it lacks.</remarks>
    internal static void DeclareTables(SqliteConnection connection, SqliteTransaction? transaction)
    {
        Apply(connection, transaction, Tables);
        DeclareEventConfiguration(connection, transaction);
        DeclareDiceBoard(connection, transaction);
        DeclareFishing(connection, transaction);
        DeclareFishingNative(connection, transaction);
        DeclareFatigueRewards(connection, transaction);
        DeclareRecommendedClears(connection, transaction);
        DeclareFarmGrowth(connection, transaction);
        DeclareFourDayChallenge(connection, transaction);
        DeclareBeanstalk(connection, transaction);
        DeclareCardGameProgress(connection, transaction);
        DeclareLuckyBalloon(connection, transaction);
        DeclareHugePumpkin(connection, transaction);
        DeclareHugePumpkinDailyHits(connection, transaction);
        DeclareHotDealPurchases(connection, transaction);
        DeclareSeriaDecoration(connection, transaction);
        DeclareGrowthSupportRewards(connection, transaction);
        DeclarePhoenixWeapon(connection, transaction);
        DeclarePhoenixLevelRewards(connection, transaction);
        DeclarePhoenixStarterBox(connection, transaction);
        DeclarePhoenixUpgradeRewards(connection, transaction);
        DeclarePhoenixClearRewards(connection, transaction);
        DeclareGrowthEquipment(connection, transaction);
        DeclarePhantomAnvilProgress(connection, transaction);
        DeclareSnorkelingAccounts(connection, transaction);
        DeclareGuessNumber(connection, transaction);
        DeclareMahjong(connection, transaction);
        DeclareJewelryBattle(connection, transaction);
        DeclareSlotMachineDays(connection, transaction);
        DeclareAdventurerTraining(connection, transaction);
        DeclareLuckyPickDraws(connection, transaction);
        DeclareLuckyPickDay(connection, transaction);
        DeclareDailyAttendance(connection, transaction);
        DeclareOnTimeRewardOccurrences(connection, transaction);
        DeclareBingoProgress(connection, transaction);
        DeclareBingoNative(connection, transaction);
        DeclarePairPuzzle(connection, transaction);
        DeclareSeriaCommission(connection, transaction);
        DeclareAccountDailyCounters(connection, transaction);
        DeclareMainHudSettings(connection, transaction);
        DeclareConsumableCooldowns(connection, transaction);
        DeclareTimedItemEffects(connection, transaction);
        DeclareNpcFavor(connection, transaction);
        DeclareNpcDye(connection, transaction);
        DeclareMercenaryExpeditions(connection, transaction);
        DeclareDailyChallengePeriods(connection, transaction);
        DeclareTerraRaceStandings(connection, transaction);
        DeclareHotTimeProgress(connection, transaction);
        DeclareCharacterRenames(connection, transaction);
        DeclareMarriageDivorce(connection, transaction);
        DeclareAntonRaidRewards(connection, transaction);
        DeclareGuilds(connection, transaction);
        DeclareGuildRepresentatives(connection, transaction);
        DeclareGuildDonationHistory(connection, transaction);
        DeclareGuildAttendance(connection, transaction);
        DeclareGuildRankSettings(connection, transaction);
        DeclareGuildContents(connection, transaction);
        DeclareGuildVolunteers(connection, transaction);
        DeclareGuildWarehouse(connection, transaction);
        DeclareGuildWarehouseItems(connection, transaction);
        DeclareGuildWarehouseHistory(connection, transaction);
        DeclareGuildBoard(connection, transaction);
        DeclareGuildDungeonProgress(connection, transaction);
        DeclareGuildDungeonExtensions(connection, transaction);
        DeclareGuildDungeonRepeatBonus(connection, transaction);
        DeclareGuildAlliances(connection, transaction);
        DeclareGuildGifts(connection, transaction);
        DeclareGuildRedPackets(connection, transaction);
        DeclareGuildDailyContributions(connection, transaction);
        DeclareGuildClearContributions(connection, transaction);
        DeclareGuildMonthlyContributions(connection, transaction);
        DeclareGuildContributionEntries(connection, transaction);
        Apply(connection, transaction,
            ["CREATE TRIGGER IF NOT EXISTS equipment_rental_item_deleted AFTER DELETE ON items BEGIN DELETE FROM equipment_rental_instances WHERE item_uid=OLD.item_uid; END"]);
    }

    internal static void DeclareHugePumpkin(SqliteConnection connection, SqliteTransaction? transaction) =>
        Apply(connection, transaction,
            ["""
            CREATE TABLE IF NOT EXISTS event_huge_pumpkin(
                season_id TEXT PRIMARY KEY NOT NULL,
                remaining_hp INTEGER NOT NULL CHECK(remaining_hp >= 0)
            );
            """]);

    internal static void DeclareHugePumpkinDailyHits(SqliteConnection connection, SqliteTransaction? transaction) =>
        Apply(connection, transaction,
            ["""
            CREATE TABLE IF NOT EXISTS event_huge_pumpkin_daily_hits(
                season_id TEXT NOT NULL,
                period_day INTEGER NOT NULL,
                character_id INTEGER NOT NULL,
                remaining_hp INTEGER NOT NULL CHECK(remaining_hp >= 0),
                PRIMARY KEY(season_id,period_day,character_id)
            );
            """]);

    // Preserve past sales and used stock when an account or destination character is removed.
    internal static void DeclareHotDealPurchases(SqliteConnection connection, SqliteTransaction? transaction = null) =>
        Apply(connection, transaction,
            ["""
            CREATE TABLE IF NOT EXISTS hot_deal_purchases(
                activation_id TEXT NOT NULL,
                account_id INTEGER NOT NULL,
                game_day INTEGER NOT NULL,
                slot INTEGER NOT NULL CHECK(slot > 0),
                PRIMARY KEY(activation_id,account_id,game_day)
            );
            """, "CREATE INDEX IF NOT EXISTS hot_deal_purchases_by_slot ON hot_deal_purchases(activation_id,slot);"]);

    internal static void DeclarePhoenixWeapon(SqliteConnection connection, SqliteTransaction? transaction = null) =>
        Apply(connection, transaction,
            ["""
            CREATE TABLE IF NOT EXISTS event_phoenix_weapon(
                season_id TEXT NOT NULL,
                account_id INTEGER NOT NULL,
                character_id INTEGER NOT NULL,
                item_uid INTEGER NOT NULL,
                temporary_template INTEGER NOT NULL,
                clears INTEGER NOT NULL CHECK(clears BETWEEN 0 AND 99),
                day INTEGER NOT NULL,
                daily_clears INTEGER NOT NULL CHECK(daily_clears BETWEEN 0 AND 15),
                reinforcements INTEGER NOT NULL CHECK(reinforcements >= 0 AND reinforcements * 3 <= clears),
                permanent INTEGER NOT NULL CHECK(permanent IN (0,1)),
                exchanged INTEGER NOT NULL CHECK(exchanged IN (0,1) AND exchanged <= permanent),
                PRIMARY KEY(season_id,account_id));
            """]);

    internal static void DeclarePhoenixLevelRewards(SqliteConnection connection, SqliteTransaction? transaction = null) =>
        Apply(connection, transaction,
            ["""
            CREATE TABLE IF NOT EXISTS event_phoenix_level_rewards(
                season_id TEXT NOT NULL,
                account_id INTEGER NOT NULL,
                claimed INTEGER NOT NULL CHECK(claimed BETWEEN 1 AND 127),
                PRIMARY KEY(season_id,account_id));
            """]);

    internal static void DeclarePhoenixStarterBox(SqliteConnection connection, SqliteTransaction? transaction = null) =>
        Apply(connection, transaction,
            ["""
            CREATE TABLE IF NOT EXISTS event_phoenix_starter_box(
                season_id TEXT NOT NULL,
                account_id INTEGER NOT NULL,
                character_id INTEGER NOT NULL,
                PRIMARY KEY(season_id,account_id));
            """]);

    internal static void DeclarePhoenixUpgradeRewards(SqliteConnection connection, SqliteTransaction? transaction = null) =>
        Apply(connection, transaction,
            ["""
            CREATE TABLE IF NOT EXISTS event_phoenix_upgrade_rewards(
                season_id TEXT NOT NULL,
                account_id INTEGER NOT NULL,
                status INTEGER NOT NULL CHECK(status IN (1,2)),
                PRIMARY KEY(season_id,account_id));
            """]);

    internal static void DeclarePhoenixClearRewards(SqliteConnection connection, SqliteTransaction? transaction = null) =>
        Apply(connection, transaction,
            ["""
            CREATE TABLE IF NOT EXISTS event_phoenix_clear_rewards(
                season_id TEXT NOT NULL,
                account_id INTEGER NOT NULL,
                reward_day INTEGER NOT NULL,
                claimed INTEGER NOT NULL CHECK((reward_day=0 AND claimed=32) OR (reward_day>0 AND claimed BETWEEN 1 AND 31)),
                PRIMARY KEY(season_id,account_id,reward_day));
            """]);

    internal static void DeclareGrowthEquipment(SqliteConnection connection, SqliteTransaction? transaction = null) =>
        Apply(connection, transaction,
            ["""
            CREATE TABLE IF NOT EXISTS event_growth_equipment(
                season_id TEXT NOT NULL,
                account_id INTEGER NOT NULL,
                character_id INTEGER NOT NULL,
                item_uid INTEGER NOT NULL,
                points INTEGER NOT NULL CHECK(points >= 0),
                day INTEGER NOT NULL,
                daily_clears INTEGER NOT NULL CHECK(daily_clears >= 0),
                reinforced INTEGER NOT NULL CHECK(reinforced IN (0,1)),
                permanent INTEGER NOT NULL CHECK(permanent IN (0,1)),
                PRIMARY KEY(season_id,account_id));
            """]);

    internal static void DeclareGuessNumber(SqliteConnection connection, SqliteTransaction? transaction) =>
        Apply(connection, transaction, ["""
            CREATE TABLE IF NOT EXISTS event_guess_number(
                season_id TEXT NOT NULL, account_id INTEGER NOT NULL REFERENCES accounts(account_id) ON DELETE CASCADE,
                progress TEXT NOT NULL,
                PRIMARY KEY(season_id, account_id));
            """]);

    internal static void DeclareAdventurerTraining(SqliteConnection connection, SqliteTransaction? transaction = null) =>
        Apply(connection, transaction, ["""
            CREATE TABLE IF NOT EXISTS event_adventurer_training (
                account_id INTEGER NOT NULL REFERENCES accounts(account_id) ON DELETE CASCADE,
                season_id TEXT NOT NULL,
                progress TEXT NOT NULL,
                PRIMARY KEY(account_id, season_id)
            );
            """]);

    internal static void DeclareJewelryBattle(SqliteConnection connection, SqliteTransaction? transaction = null) =>
        Apply(connection, transaction,
            ["""
            CREATE TABLE IF NOT EXISTS event_jewelry_battle(
                account_id INTEGER NOT NULL REFERENCES accounts(account_id) ON DELETE CASCADE,
                season_id TEXT NOT NULL,
                progress TEXT NOT NULL,
                PRIMARY KEY (account_id, season_id)
            );
            """]);

    internal static void DeclareTerraRaceStandings(SqliteConnection connection, SqliteTransaction? transaction = null) =>
        Apply(connection, transaction,
        [
            """
            CREATE TABLE IF NOT EXISTS terra_race_best(
                season TEXT NOT NULL,
                character_id INTEGER NOT NULL REFERENCES characters(character_id) ON DELETE CASCADE,
                elapsed_ms INTEGER NOT NULL CHECK(elapsed_ms > 0),
                cleared_at INTEGER NOT NULL,
                PRIMARY KEY(season, character_id))
            """,
            "CREATE INDEX IF NOT EXISTS ix_terra_race_rank ON terra_race_best(season, elapsed_ms, cleared_at, character_id)",
        ]);

    internal static void DeclareRecommendedClears(SqliteConnection connection, SqliteTransaction? transaction = null) =>
        Apply(connection, transaction,
            ["""
            CREATE TABLE IF NOT EXISTS event_recommended_clear_runs(
                season_id TEXT NOT NULL,
                character_id INTEGER NOT NULL REFERENCES characters(character_id) ON DELETE CASCADE,
                day INTEGER NOT NULL,
                run_id TEXT NOT NULL,
                PRIMARY KEY(character_id, run_id)
            );
            CREATE INDEX IF NOT EXISTS ix_event_recommended_clear_period
                ON event_recommended_clear_runs(season_id, character_id, day);
            """]);

    // Kept for schema compatibility only: no runtime code reads or writes the former chat fishing ledger.
    internal static void DeclareFishing(SqliteConnection connection, SqliteTransaction? transaction = null) =>
        Apply(connection, transaction, ["""
            CREATE TABLE IF NOT EXISTS event_fishing_day(
                account_id INTEGER NOT NULL REFERENCES accounts(account_id) ON DELETE CASCADE,
                season_id TEXT NOT NULL,
                day INTEGER NOT NULL,
                bait_claimed INTEGER NOT NULL CHECK(bait_claimed IN (0,1)),
                attempts INTEGER NOT NULL CHECK(attempts >= 0),
                pending TEXT,
                PRIMARY KEY(account_id,season_id,day)
            );
            """]);

    internal static void DeclareFishingNative(SqliteConnection connection, SqliteTransaction? transaction = null) =>
        Apply(connection, transaction,
            ["""
            CREATE TABLE IF NOT EXISTS event_fishing_native_day(
                account_id INTEGER NOT NULL REFERENCES accounts(account_id) ON DELETE CASCADE,
                season_id TEXT NOT NULL,
                day INTEGER NOT NULL,
                progress TEXT NOT NULL,
                PRIMARY KEY(account_id,season_id,day)
            );
            """]);

    internal static void DeclareFatigueRewards(SqliteConnection connection, SqliteTransaction? transaction = null) =>
        Apply(connection, transaction, ["""
            CREATE TABLE IF NOT EXISTS event_fatigue_reward(
              account_id INTEGER NOT NULL REFERENCES accounts(account_id) ON DELETE CASCADE,
              season_id TEXT NOT NULL,
              day INTEGER NOT NULL,
              points INTEGER NOT NULL CHECK(points > 0),
              recipient_id INTEGER,
              PRIMARY KEY(account_id, season_id, day));
            """]);

    internal static void DeclareAccountDailyCounters(SqliteConnection connection, SqliteTransaction? transaction) =>
        Apply(connection, transaction,
            ["""
            CREATE TABLE IF NOT EXISTS account_daily_counters(
                account_id INTEGER NOT NULL REFERENCES accounts(account_id) ON DELETE CASCADE,
                counter_key TEXT NOT NULL,
                period INTEGER NOT NULL,
                value INTEGER NOT NULL CHECK(value >= 0),
                PRIMARY KEY(account_id,counter_key,period));
            """]);

    internal static void DeclareEventConfiguration(SqliteConnection connection, SqliteTransaction? transaction) =>
        Apply(connection, transaction,
            ["""
            CREATE TABLE IF NOT EXISTS event_configuration(
                event_id INTEGER PRIMARY KEY,
                revision INTEGER NOT NULL,
                input TEXT NOT NULL,
                parameters TEXT,
                state TEXT
            );
            """]);

    internal static void DeclareFourDayChallenge(SqliteConnection connection, SqliteTransaction? transaction) =>
        Apply(connection, transaction,
            ["""
            CREATE TABLE IF NOT EXISTS event_four_day_challenge(
                season_id TEXT NOT NULL,
                account_id INTEGER NOT NULL REFERENCES accounts(account_id) ON DELETE CASCADE,
                round_no INTEGER NOT NULL CHECK(round_no BETWEEN 0 AND 6),
                selected INTEGER NOT NULL CHECK(selected BETWEEN 0 AND 7),
                progress INTEGER NOT NULL CHECK(progress>=0),
                claimed INTEGER NOT NULL CHECK(claimed BETWEEN 0 AND 2047),
                PRIMARY KEY(season_id,account_id)
            );
            """]);

    internal static void DeclareCardGameProgress(SqliteConnection connection, SqliteTransaction? transaction = null) =>
        Apply(connection, transaction,
            ["""
            CREATE TABLE IF NOT EXISTS event_card_game(
                account_id INTEGER NOT NULL,
                season_id TEXT NOT NULL,
                progress TEXT NOT NULL,
                PRIMARY KEY(account_id, season_id)
            );
            """]);

    internal static void DeclareBeanstalk(SqliteConnection connection, SqliteTransaction? transaction) =>
        Apply(connection, transaction,
            ["""
            CREATE TABLE IF NOT EXISTS event_beanstalk(
                season_id TEXT NOT NULL,
                character_id INTEGER NOT NULL REFERENCES characters(character_id) ON DELETE CASCADE,
                stage INTEGER NOT NULL CHECK(stage BETWEEN 0 AND 3),
                PRIMARY KEY(season_id,character_id)
            );
            """]);

    internal static void DeclareLuckyBalloon(SqliteConnection connection, SqliteTransaction? transaction = null) =>
        Apply(connection, transaction,
            ["""
            CREATE TABLE IF NOT EXISTS event_lucky_balloon(
                account_id INTEGER NOT NULL REFERENCES accounts(account_id) ON DELETE CASCADE,
                season_id TEXT NOT NULL,
                day_start INTEGER NOT NULL,
                week_start INTEGER NOT NULL,
                daily_clears INTEGER NOT NULL CHECK(daily_clears >= 0),
                weekly_clears INTEGER NOT NULL CHECK(weekly_clears >= 0),
                resets INTEGER NOT NULL CHECK(resets BETWEEN 0 AND 3),
                dart_0 INTEGER NOT NULL CHECK(dart_0 >= 0),
                dart_1 INTEGER NOT NULL CHECK(dart_1 >= 0),
                dart_2 INTEGER NOT NULL CHECK(dart_2 >= 0),
                dart_3 INTEGER NOT NULL CHECK(dart_3 >= 0),
                popped INTEGER NOT NULL,
                PRIMARY KEY(account_id, season_id)
            );
            """]);

    internal static void DeclareGrowthSupportRewards(SqliteConnection connection, SqliteTransaction? transaction = null) =>
        Apply(connection, transaction,
            ["""
            CREATE TABLE IF NOT EXISTS event_growth_support_rewards(
                season_id TEXT NOT NULL,
                account_id INTEGER NOT NULL,
                character_id INTEGER NOT NULL,
                level INTEGER NOT NULL CHECK (level BETWEEN 2 AND 86),
                PRIMARY KEY(season_id,account_id,level)
            );
            """]);

    internal static void DeclarePhantomAnvilProgress(SqliteConnection connection, SqliteTransaction? transaction = null) =>
        Apply(connection, transaction,
            ["""
            CREATE TABLE IF NOT EXISTS phantom_anvil_progress(
                account_id INTEGER NOT NULL REFERENCES accounts(account_id),
                season TEXT NOT NULL,
                claim_key TEXT NOT NULL,
                value INTEGER NOT NULL CHECK(value > 0),
                PRIMARY KEY(account_id, season, claim_key)
            );
            """]);

    internal static void DeclarePairPuzzle(SqliteConnection connection, SqliteTransaction? transaction = null) =>
        Apply(connection, transaction,
            ["""
            CREATE TABLE IF NOT EXISTS event_pair_puzzle(
                season_id TEXT NOT NULL,
                account_id INTEGER NOT NULL,
                day_start INTEGER NOT NULL,
                granted INTEGER NOT NULL CHECK(granted >= 0),
                used INTEGER NOT NULL CHECK(used BETWEEN 0 AND granted),
                points INTEGER NOT NULL CHECK(points BETWEEN 0 AND 65535),
                matched INTEGER NOT NULL CHECK(matched BETWEEN 0 AND 65535),
                login_claimed INTEGER NOT NULL DEFAULT 0 CHECK(login_claimed IN (0, 1)),
                PRIMARY KEY(season_id, account_id)
            );
            """]);

    internal static void DeclareMahjong(SqliteConnection connection, SqliteTransaction? transaction = null) =>
        Apply(connection, transaction,
            ["""
            CREATE TABLE IF NOT EXISTS event_mahjong_day(
                season_id TEXT NOT NULL,
                account_id INTEGER NOT NULL,
                day_start INTEGER NOT NULL,
                state TEXT NOT NULL,
                PRIMARY KEY(season_id,account_id,day_start)
            );
            """]);

    internal static void DeclareLuckyPickDay(SqliteConnection connection, SqliteTransaction? transaction = null) =>
        Apply(connection, transaction,
            ["""
            CREATE TABLE IF NOT EXISTS event_lucky_pick_day(
                season_id TEXT NOT NULL,
                account_id INTEGER NOT NULL REFERENCES accounts(account_id) ON DELETE CASCADE,
                game_day INTEGER NOT NULL,
                logged_in INTEGER NOT NULL CHECK(logged_in IN (0,1)),
                recommended_clears INTEGER NOT NULL CHECK(recommended_clears BETWEEN 0 AND 20),
                PRIMARY KEY(season_id, account_id, game_day)
            );
            """]);

    internal static void DeclareLuckyPickDraws(SqliteConnection connection, SqliteTransaction? transaction = null) =>
        Apply(connection, transaction,
            ["""
            CREATE TABLE IF NOT EXISTS event_lucky_pick_draws(
                season_id TEXT NOT NULL,
                account_id INTEGER NOT NULL REFERENCES accounts(account_id) ON DELETE CASCADE,
                week_start INTEGER NOT NULL,
                cell_key INTEGER NOT NULL CHECK(cell_key BETWEEN 0 AND 99),
                item_id INTEGER NOT NULL CHECK(item_id > 0),
                game_day INTEGER NOT NULL CHECK(game_day BETWEEN week_start AND week_start + 6),
                ordinal INTEGER NOT NULL CHECK(ordinal BETWEEN 1 AND 100),
                misses_after INTEGER NOT NULL CHECK(misses_after BETWEEN 0 AND 69),
                PRIMARY KEY(season_id, account_id, week_start, cell_key),
                UNIQUE(season_id, account_id, week_start, ordinal)
            );
            """]);

    internal static void DeclareSlotMachineDays(SqliteConnection connection, SqliteTransaction? transaction = null) =>
        Apply(connection, transaction,
            ["""
            CREATE TABLE IF NOT EXISTS event_slot_machine_day(
                account_id INTEGER NOT NULL REFERENCES accounts(account_id) ON DELETE CASCADE,
                season_id TEXT NOT NULL,
                game_day INTEGER NOT NULL,
                settled INTEGER NOT NULL CHECK(settled BETWEEN 0 AND 20),
                pending_reels INTEGER CHECK(pending_reels BETWEEN 0 AND 215),
                recommended_clears INTEGER NOT NULL DEFAULT 0 CHECK(recommended_clears BETWEEN 0 AND 24),
                PRIMARY KEY(account_id,season_id,game_day)
            );
            """]);
    internal static void DeclareDailyAttendance(SqliteConnection connection, SqliteTransaction? transaction = null) =>
        Apply(connection, transaction,
            [
                """
                CREATE TABLE IF NOT EXISTS event_attendance_day(
                    event_id INTEGER NOT NULL,
                    season_id TEXT NOT NULL,
                    account_id INTEGER NOT NULL,
                    business_day INTEGER NOT NULL,
                    clears INTEGER NOT NULL,
                    attended INTEGER NOT NULL CHECK(attended IN (0, 1)),
                    PRIMARY KEY(event_id, season_id, account_id, business_day)
                );
                """,
                """
                CREATE TABLE IF NOT EXISTS event_attendance_stage(
                    event_id INTEGER NOT NULL,
                    season_id TEXT NOT NULL,
                    account_id INTEGER NOT NULL,
                    stage INTEGER NOT NULL CHECK(stage BETWEEN 0 AND 2),
                    PRIMARY KEY(event_id, season_id, account_id, stage)
                );
                """,
            ]);
    internal static void DeclareOnTimeRewardOccurrences(SqliteConnection connection, SqliteTransaction? transaction = null) =>
        Apply(connection, transaction,
            ["""
            CREATE TABLE IF NOT EXISTS on_time_reward_occurrences(
                scheduled_at INTEGER PRIMARY KEY,
                recipient_count INTEGER NOT NULL CHECK(recipient_count >= 0)
            );
            """]);
    internal static void DeclareSeriaCommission(SqliteConnection connection, SqliteTransaction? transaction = null) =>
        Apply(connection, transaction,
        [
            """
            CREATE TABLE IF NOT EXISTS seria_commission(
                season_id TEXT NOT NULL,
                account_id INTEGER NOT NULL,
                character_id INTEGER NOT NULL,
                deadline_ms INTEGER NOT NULL,
                completion_item_id INTEGER NOT NULL,
                clears INTEGER NOT NULL CHECK(clears BETWEEN 0 AND 3),
                expiry_acknowledged INTEGER NOT NULL CHECK(expiry_acknowledged IN (0, 1)),
                PRIMARY KEY(season_id, account_id)
            );
            """,
            """
            CREATE TABLE IF NOT EXISTS seria_commission_clear(
                season_id TEXT NOT NULL,
                account_id INTEGER NOT NULL,
                run_id TEXT NOT NULL,
                PRIMARY KEY(season_id, account_id, run_id),
                FOREIGN KEY(season_id, account_id) REFERENCES seria_commission(season_id, account_id) ON DELETE CASCADE
            );
            """,
            """
            CREATE TABLE IF NOT EXISTS seria_commission_draw(
                season_id TEXT NOT NULL,
                account_id INTEGER NOT NULL,
                game_day INTEGER NOT NULL,
                PRIMARY KEY(season_id,account_id)
            );
            """,
        ]);

    internal static void DeclareMarriageDivorce(SqliteConnection connection, SqliteTransaction? transaction = null)
    {
        Apply(connection, transaction,
        [
            """
            CREATE TABLE IF NOT EXISTS marriage_divorce_invitations(
                relation_id TEXT PRIMARY KEY REFERENCES marriage_relations(id),
                invitation_id TEXT NOT NULL,
                expires_at INTEGER NOT NULL,
                payload_json TEXT NOT NULL
            )
            """,
            "CREATE INDEX IF NOT EXISTS ix_marriage_divorce_expiry ON marriage_divorce_invitations(expires_at)",
            """
            CREATE TABLE IF NOT EXISTS marriage_divorce_cooldowns(
                character_id INTEGER PRIMARY KEY REFERENCES characters(character_id),
                eligible_at INTEGER NOT NULL
            )
            """,
        ]);
    }

    internal static void DeclareConsumableCooldowns(SqliteConnection connection, SqliteTransaction? transaction = null)
    {
        Apply(connection, transaction,
        [
            """
            CREATE TABLE IF NOT EXISTS character_consumable_cooldowns (
                character_id INTEGER NOT NULL REFERENCES characters(character_id) ON DELETE CASCADE,
                is_shared INTEGER NOT NULL CHECK (is_shared IN (0, 1)),
                cooldown_key INTEGER NOT NULL CHECK (cooldown_key > 0),
                item_id INTEGER NOT NULL CHECK (item_id > 0),
                expires_at_utc_ticks INTEGER NOT NULL CHECK (expires_at_utc_ticks > 0),
                PRIMARY KEY (character_id, is_shared, cooldown_key)
            );
            """,
        ]);
    }

    internal static void DeclareCharacterRenames(SqliteConnection connection, SqliteTransaction? transaction = null)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS character_rename_pending (
                character_id INTEGER PRIMARY KEY REFERENCES characters(character_id) ON DELETE CASCADE,
                space INTEGER NOT NULL,
                slot_index INTEGER NOT NULL CHECK(slot_index >= 0),
                item_id INTEGER NOT NULL CHECK(item_id > 0)
            );
            CREATE TABLE IF NOT EXISTS character_rename_history (
                character_id INTEGER NOT NULL REFERENCES characters(character_id) ON DELETE CASCADE,
                old_name BLOB NOT NULL,
                changed_at INTEGER NOT NULL,
                reserved INTEGER NOT NULL CHECK(reserved IN (0,1))
            );
            CREATE INDEX IF NOT EXISTS ix_character_rename_history_character ON character_rename_history(character_id,changed_at);
            CREATE INDEX IF NOT EXISTS ix_character_rename_history_name ON character_rename_history(old_name,changed_at) WHERE reserved=1;
            """;
        command.ExecuteNonQuery();
    }

    internal static void DeclareEquipmentUnlockDeadlineIndex(SqliteConnection connection, SqliteTransaction transaction) =>
        Apply(connection, transaction,
        [
            "CREATE INDEX IF NOT EXISTS idx_items_equipment_unlock_at ON items(equipment_unlock_at_utc_ticks) WHERE equipment_unlock_at_utc_ticks IS NOT NULL",
        ]);

    internal static void DeclareTimedItemEffects(SqliteConnection connection, SqliteTransaction? transaction = null)
    {
        Apply(connection, transaction,
        [
            """
            CREATE TABLE IF NOT EXISTS character_timed_item_effects (
                character_id INTEGER NOT NULL REFERENCES characters(character_id) ON DELETE CASCADE,
                item_id INTEGER NOT NULL CHECK (item_id > 0),
                expires_at_utc_ticks INTEGER NOT NULL CHECK (expires_at_utc_ticks > 0),
                PRIMARY KEY (character_id, item_id)
            );
            """,
        ]);
    }

    internal static void DeclareNpcFavor(SqliteConnection connection, SqliteTransaction? transaction = null)
    {
        Apply(connection, transaction,
        [
            """
            CREATE TABLE IF NOT EXISTS character_npc_favor (
                character_id INTEGER NOT NULL REFERENCES characters(character_id) ON DELETE CASCADE,
                npc_id INTEGER NOT NULL CHECK (npc_id > 0),
                points INTEGER NOT NULL CHECK (points BETWEEN 0 AND 2147483647),
                gifts_used INTEGER NOT NULL CHECK (gifts_used BETWEEN 1 AND 255),
                period_start_utc_ticks INTEGER NOT NULL CHECK (period_start_utc_ticks > 0),
                PRIMARY KEY (character_id, npc_id)
            );
            """,
        ]);
    }

    internal static void DeclareSnorkelingAccounts(SqliteConnection connection, SqliteTransaction? transaction = null) =>
        Apply(connection, transaction, ["""
            CREATE TABLE IF NOT EXISTS event_snorkeling_accounts (
                account_id INTEGER NOT NULL REFERENCES accounts(account_id) ON DELETE CASCADE,
                season_id TEXT NOT NULL,
                game_day INTEGER NOT NULL,
                dives_today INTEGER NOT NULL CHECK (dives_today BETWEEN 0 AND 6),
                recommended_clears INTEGER NOT NULL CHECK (recommended_clears BETWEEN 0 AND 6),
                ticket_used INTEGER NOT NULL CHECK (ticket_used IN (0, 1)),
                total_dives INTEGER NOT NULL CHECK (total_dives >= dives_today),
                equipment_level INTEGER NOT NULL CHECK (equipment_level BETWEEN 0 AND 4),
                PRIMARY KEY(account_id, season_id)
            );
            """]);

    internal static void DeclareMainHudSettings(SqliteConnection connection, SqliteTransaction? transaction = null)
    {
        Apply(connection, transaction,
        [
            $"""
            CREATE TABLE IF NOT EXISTS account_main_hud_settings (
                account_id INTEGER PRIMARY KEY REFERENCES accounts(account_id) ON DELETE CASCADE,
                payload BLOB NOT NULL CHECK (typeof(payload) = 'blob' AND length(payload) = {Dfo.Server.Data.Accounts.MainHudSettings.PayloadLength})
            );
            """,
        ]);
    }

    internal static void DeclareMercenaryExpeditions(SqliteConnection connection, SqliteTransaction? transaction = null)
    {
        Apply(connection, transaction,
        [
            """
            CREATE TABLE IF NOT EXISTS character_mercenary_expeditions (
                character_id INTEGER PRIMARY KEY REFERENCES characters(character_id) ON DELETE CASCADE,
                account_id INTEGER NOT NULL REFERENCES accounts(account_id) ON DELETE CASCADE,
                level INTEGER NOT NULL CHECK (level > 0),
                area INTEGER NOT NULL CHECK (area BETWEEN 0 AND 254),
                period INTEGER NOT NULL CHECK (period BETWEEN 0 AND 254),
                started_at INTEGER NOT NULL,
                ends_at INTEGER NOT NULL CHECK (ends_at > started_at),
                base_seconds INTEGER NOT NULL CHECK (base_seconds > 0),
                multiplier REAL NOT NULL CHECK (multiplier > 0)
            );
            CREATE INDEX IF NOT EXISTS idx_mercenary_expeditions_account ON character_mercenary_expeditions(account_id);
            """,
        ]);
    }

    // Kept for schema compatibility only: no runtime code reads or writes the former chat board progress.
    internal static void DeclareBingoProgress(SqliteConnection connection, SqliteTransaction? transaction = null)
    {
        Apply(connection, transaction,
        [
            """
            CREATE TABLE IF NOT EXISTS event_bingo_progress (
                account_id INTEGER NOT NULL REFERENCES accounts(account_id) ON DELETE CASCADE,
                season_id TEXT NOT NULL,
                week_day INTEGER NOT NULL,
                board BLOB NOT NULL CHECK(length(board)=9),
                marks INTEGER NOT NULL CHECK(marks BETWEEN 0 AND 511),
                claimed_stages INTEGER NOT NULL CHECK(claimed_stages BETWEEN 0 AND 255),
                game_day INTEGER NOT NULL,
                earned INTEGER NOT NULL CHECK(earned BETWEEN 0 AND 30),
                cubes INTEGER NOT NULL CHECK(cubes BETWEEN 0 AND earned),
                PRIMARY KEY (account_id, season_id, week_day)
            );
            """,
        ]);
    }

    internal static void DeclareBingoNative(SqliteConnection connection, SqliteTransaction? transaction = null)
    {
        Apply(connection, transaction,
        [
            """
            CREATE TABLE IF NOT EXISTS event_bingo_native (
                account_id INTEGER NOT NULL REFERENCES accounts(account_id) ON DELETE CASCADE,
                season_id TEXT NOT NULL,
                week_day INTEGER NOT NULL,
                board_key INTEGER NOT NULL CHECK(board_key BETWEEN 1 AND 31),
                marks BLOB NOT NULL CHECK(length(marks)=81),
                game_day INTEGER NOT NULL,
                awarded INTEGER NOT NULL CHECK(awarded BETWEEN 0 AND 30),
                cleared_runs INTEGER NOT NULL CHECK(cleared_runs BETWEEN 0 AND 100),
                reset_used INTEGER NOT NULL CHECK(reset_used IN (0,1)),
                claimed_through INTEGER NOT NULL CHECK(claimed_through BETWEEN 0 AND 8),
                PRIMARY KEY (account_id, season_id, week_day)
            );
            """,
        ]);
    }

    internal static void DeclareSeriaDecoration(SqliteConnection connection, SqliteTransaction? transaction = null)
    {
        Apply(connection, transaction,
        [
            """
            CREATE TABLE IF NOT EXISTS event_seria_decoration (
                character_id INTEGER NOT NULL REFERENCES characters(character_id) ON DELETE CASCADE,
                season_id TEXT NOT NULL,
                stage INTEGER NOT NULL CHECK(stage BETWEEN 0 AND issued),
                issued INTEGER NOT NULL CHECK(issued BETWEEN 0 AND 9),
                last_grant_day INTEGER NOT NULL,
                PRIMARY KEY(character_id, season_id)
            );
            """,
        ]);
    }

    internal static void DeclareHotTimeProgress(SqliteConnection connection, SqliteTransaction? transaction = null)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS hot_time_progress(
                character_id INTEGER PRIMARY KEY REFERENCES characters(character_id) ON DELETE CASCADE,
                season_id TEXT NOT NULL,
                game_day INTEGER NOT NULL,
                consumed INTEGER NOT NULL CHECK(consumed BETWEEN 1 AND 65536),
                has_attribute_progress INTEGER NOT NULL CHECK(has_attribute_progress IN (0,1))
            );
            """;
        command.ExecuteNonQuery();
    }

    internal static void DeclareFarmGrowth(SqliteConnection connection, SqliteTransaction? transaction = null)
    {
        Apply(connection, transaction,
        [
            """
            CREATE TABLE IF NOT EXISTS event_farm_growth (
                account_id INTEGER NOT NULL REFERENCES accounts(account_id) ON DELETE CASCADE,
                season_id TEXT NOT NULL,
                level INTEGER NOT NULL CHECK(level BETWEEN 1 AND 4),
                score INTEGER NOT NULL CHECK(score>=0),
                timer_seconds INTEGER NOT NULL CHECK(timer_seconds>=0),
                plots BLOB NOT NULL CHECK(length(plots)=8),
                day INTEGER NOT NULL,
                feed_claims INTEGER NOT NULL CHECK(feed_claims BETWEEN 0 AND 18),
                PRIMARY KEY (account_id, season_id)
            );
            """,
        ]);
    }

    internal static void DeclareDiceBoard(SqliteConnection connection, SqliteTransaction? transaction = null)
    {
        Apply(connection, transaction, [
            """
            CREATE TABLE IF NOT EXISTS event_dice_board (
                account_id INTEGER NOT NULL REFERENCES accounts(account_id) ON DELETE CASCADE,
                season_id TEXT NOT NULL,
                game_day INTEGER NOT NULL CHECK(game_day >= 0),
                position INTEGER NOT NULL CHECK(position BETWEEN 0 AND 27),
                laps INTEGER NOT NULL CHECK(laps >= 0),
                used_rolls INTEGER NOT NULL CHECK(used_rolls BETWEEN 0 AND 8),
                turn INTEGER NOT NULL CHECK(turn >= 0),
                bonus_session TEXT,
                PRIMARY KEY (account_id, season_id)
            );
            """,
        ]);
    }

    internal static void DeclareDailyChallengePeriods(SqliteConnection connection, SqliteTransaction? transaction = null)
    {
        Apply(connection, transaction,
        [
            """
            CREATE TABLE IF NOT EXISTS character_daily_challenge_periods (
                character_id INTEGER PRIMARY KEY REFERENCES characters(character_id) ON DELETE CASCADE,
                period_start_utc_ticks INTEGER NOT NULL CHECK (period_start_utc_ticks > 0)
            );
            """,
            """
            CREATE TABLE IF NOT EXISTS character_daily_challenge_progress_events (
                character_id INTEGER NOT NULL REFERENCES character_daily_challenge_periods(character_id) ON DELETE CASCADE,
                source_id TEXT NOT NULL,
                quest_id INTEGER NOT NULL,
                PRIMARY KEY (character_id, source_id, quest_id)
            );
            """,
        ]);
    }

    internal static void DeclareNpcDye(SqliteConnection connection, SqliteTransaction? transaction = null)
    {
        Apply(connection, transaction,
        [
            """
            CREATE TABLE IF NOT EXISTS character_npc_dye (
                character_id INTEGER NOT NULL,
                npc_id INTEGER NOT NULL,
                part INTEGER NOT NULL CHECK (part BETWEEN 0 AND 3),
                palette INTEGER NOT NULL CHECK (palette BETWEEN 0 AND 255),
                PRIMARY KEY (character_id, npc_id, part),
                FOREIGN KEY (character_id, npc_id) REFERENCES character_npc_favor(character_id, npc_id) ON DELETE CASCADE
            );
            """,
        ]);
    }

    internal static void DeclareAntonRaidRewards(SqliteConnection connection, SqliteTransaction? transaction = null)
    {
        Apply(connection, transaction,
        [
            """
            CREATE TABLE IF NOT EXISTS anton_raid_reward_ledger (
                instance TEXT NOT NULL, phase INTEGER NOT NULL,
                character_id INTEGER NOT NULL REFERENCES characters(character_id) ON DELETE CASCADE,
                kind INTEGER NOT NULL, PRIMARY KEY(instance, phase, character_id, kind))
            """,
            """
            CREATE TABLE IF NOT EXISTS anton_raid_quest_periods (
                character_id INTEGER NOT NULL REFERENCES characters(character_id) ON DELETE CASCADE,
                quest_id INTEGER NOT NULL, phase INTEGER NOT NULL, period INTEGER NOT NULL,
                PRIMARY KEY(character_id, quest_id, phase, period))
            """,
        ]);
    }

    internal static void DeclareGuilds(SqliteConnection connection, SqliteTransaction? transaction)
    {
        Apply(connection, transaction,
        [
            """
            CREATE TABLE IF NOT EXISTS guilds (
                guild_id INTEGER PRIMARY KEY AUTOINCREMENT CHECK(guild_id BETWEEN 1 AND 4294967295),
                name TEXT NOT NULL, name_key TEXT NOT NULL UNIQUE,
                promotion TEXT NOT NULL, level INTEGER NOT NULL DEFAULT 1 CHECK(level > 0),
                created_at INTEGER NOT NULL,
                recommended_channel INTEGER NOT NULL DEFAULT 0 CHECK(recommended_channel >= 0),
                gm_points INTEGER NOT NULL DEFAULT 0 CHECK(gm_points BETWEEN 0 AND 2147483647),
                announcement TEXT NOT NULL DEFAULT '',
                mark_id INTEGER NOT NULL DEFAULT 1 CHECK(mark_id BETWEEN 0 AND 15),
                spent_gm_points INTEGER NOT NULL DEFAULT 0 CHECK(spent_gm_points BETWEEN 0 AND 2147483647),
                hall_stage INTEGER NOT NULL DEFAULT 1 CHECK(hall_stage BETWEEN 1 AND 5),
                medal_aura_symbol INTEGER NOT NULL DEFAULT -1 CHECK(medal_aura_symbol BETWEEN -1 AND 2147483647),
                medal_aura_frame INTEGER NOT NULL DEFAULT -1 CHECK(medal_aura_frame BETWEEN -1 AND 2147483647
                    AND (medal_aura_frame = -1) = (medal_aura_symbol = -1)))
            """,
            """
            CREATE TABLE IF NOT EXISTS guild_members (
                membership_id INTEGER PRIMARY KEY AUTOINCREMENT,
                character_id INTEGER NOT NULL UNIQUE REFERENCES characters(character_id),
                guild_id INTEGER NOT NULL REFERENCES guilds(guild_id) ON DELETE CASCADE,
                is_leader INTEGER NOT NULL CHECK(is_leader IN (0,1)), joined_at INTEGER NOT NULL,
                donation_points INTEGER NOT NULL DEFAULT 0 CHECK(donation_points BETWEEN 0 AND 2147483647),
                member_rank INTEGER NOT NULL DEFAULT 4 CHECK(member_rank BETWEEN 2 AND 5),
                memo TEXT NOT NULL DEFAULT '')
            """,
            """
            CREATE TABLE IF NOT EXISTS guild_applications (
                character_id INTEGER PRIMARY KEY REFERENCES characters(character_id),
                guild_id INTEGER NOT NULL REFERENCES guilds(guild_id) ON DELETE CASCADE,
                message TEXT NOT NULL, applied_at INTEGER NOT NULL)
            """,
            "CREATE UNIQUE INDEX IF NOT EXISTS guild_members_one_leader ON guild_members(guild_id) WHERE is_leader=1",
            "CREATE INDEX IF NOT EXISTS guild_members_by_guild ON guild_members(guild_id,character_id)",
            "CREATE INDEX IF NOT EXISTS guild_applications_by_guild ON guild_applications(guild_id,applied_at,character_id)",
        ]);
    }

    internal static void DeclareGuildRepresentatives(SqliteConnection connection, SqliteTransaction? transaction) =>
        Apply(connection, transaction,
        [
            """
            CREATE TABLE IF NOT EXISTS guild_representatives (
                guild_id INTEGER NOT NULL REFERENCES guilds(guild_id) ON DELETE CASCADE,
                account_id INTEGER NOT NULL REFERENCES accounts(account_id),
                membership_id INTEGER NOT NULL UNIQUE REFERENCES guild_members(membership_id) ON DELETE CASCADE,
                PRIMARY KEY(guild_id,account_id))
            """,
        ]);

    internal static void DeclareGuildContents(SqliteConnection connection, SqliteTransaction? transaction)
    {
        Apply(connection, transaction,
        [
            """
            CREATE TABLE IF NOT EXISTS guild_contents (
                guild_id INTEGER NOT NULL REFERENCES guilds(guild_id) ON DELETE CASCADE,
                kind INTEGER NOT NULL CHECK(kind IN (1,2,3,5,7)),
                product_id INTEGER NOT NULL CHECK(product_id BETWEEN 1 AND 4294967295),
                value INTEGER NOT NULL CHECK((kind=2 AND value=0) OR (kind<>2 AND value>0)),
                remaining_uses INTEGER NOT NULL CHECK(remaining_uses BETWEEN 0 AND 2147483647),
                expires_at INTEGER NOT NULL DEFAULT 0 CHECK(expires_at BETWEEN 0 AND 2147483646),
                CHECK((kind IN (1,2,3) AND remaining_uses=0 AND expires_at>0)
                    OR (kind=5 AND remaining_uses=0 AND expires_at=0)
                    OR (kind=7 AND remaining_uses>0 AND expires_at=0)),
                PRIMARY KEY(guild_id,kind))
            """,
            "CREATE INDEX IF NOT EXISTS guild_contents_expiry ON guild_contents(expires_at) WHERE expires_at>0",
        ]);
    }

    internal static void DeclareGuildVolunteers(SqliteConnection connection, SqliteTransaction? transaction)
    {
        Apply(connection, transaction,
        [
            """
            CREATE TABLE IF NOT EXISTS guild_volunteers (
                character_id INTEGER PRIMARY KEY REFERENCES characters(character_id),
                membership_id INTEGER NOT NULL UNIQUE REFERENCES guild_members(membership_id) ON DELETE CASCADE,
                guild_id INTEGER NOT NULL,
                kind INTEGER NOT NULL DEFAULT 2 CHECK(kind=2),
                remaining_rents INTEGER NOT NULL CHECK(remaining_rents BETWEEN 0 AND 255),
                FOREIGN KEY(guild_id,kind) REFERENCES guild_contents(guild_id,kind) ON DELETE CASCADE)
            """,
            "CREATE INDEX IF NOT EXISTS guild_volunteers_by_guild ON guild_volunteers(guild_id,character_id)",
            """
            CREATE TABLE IF NOT EXISTS guild_volunteer_rentals (
                owner_id INTEGER PRIMARY KEY REFERENCES characters(character_id),
                membership_id INTEGER NOT NULL UNIQUE REFERENCES guild_members(membership_id) ON DELETE CASCADE,
                volunteer_id INTEGER NOT NULL REFERENCES guild_volunteers(character_id) ON DELETE CASCADE CHECK(volunteer_id<>owner_id),
                skill_id INTEGER NOT NULL CHECK(skill_id BETWEEN 1 AND 65535),
                remaining_uses INTEGER NOT NULL CHECK(remaining_uses BETWEEN 0 AND 255),
                next_use_at INTEGER NOT NULL DEFAULT 0 CHECK(next_use_at>=0))
            """,
            "CREATE INDEX IF NOT EXISTS guild_volunteer_rentals_by_volunteer ON guild_volunteer_rentals(volunteer_id)",
        ]);
    }

    internal static void DeclareGuildWarehouse(SqliteConnection connection, SqliteTransaction? transaction)
    {
        Apply(connection, transaction,
        [
            """
            CREATE TABLE IF NOT EXISTS guild_warehouse (
                guild_id INTEGER PRIMARY KEY REFERENCES guilds(guild_id) ON DELETE CASCADE,
                capacity INTEGER NOT NULL CHECK(capacity BETWEEN 1 AND 65535))
            """,
        ]);
    }

    internal static void DeclareGuildWarehouseItems(SqliteConnection connection, SqliteTransaction? transaction)
    {
        Apply(connection, transaction,
        [
            """
            CREATE TABLE IF NOT EXISTS guild_warehouse_items (
                guild_id INTEGER NOT NULL REFERENCES guild_warehouse(guild_id) ON DELETE RESTRICT,
                slot_index INTEGER NOT NULL CHECK(slot_index BETWEEN 0 AND 55),
                kind TEXT NOT NULL CHECK(kind IN ('equipment', 'stackable')),
                item_uid INTEGER NOT NULL,
                item_id INTEGER NOT NULL CHECK(item_id > 0),
                item_count INTEGER NOT NULL CHECK(item_count > 0),
                item_core BLOB,
                PRIMARY KEY(guild_id, slot_index),
                CHECK((kind='equipment' AND item_uid > 0 AND item_count=1 AND item_core IS NULL)
                   OR (kind='stackable' AND item_uid=0 AND item_core IS NOT NULL AND length(item_core)=82)))
            """,
            """
            CREATE UNIQUE INDEX IF NOT EXISTS ux_guild_warehouse_equipment
            ON guild_warehouse_items(item_uid) WHERE item_uid > 0
            """,
        ]);
    }

    internal static void DeclareGuildWarehouseHistory(SqliteConnection connection, SqliteTransaction? transaction)
    {
        Apply(connection, transaction,
        [
            """
            CREATE TABLE IF NOT EXISTS guild_warehouse_history (
                id INTEGER PRIMARY KEY,
                guild_id INTEGER NOT NULL REFERENCES guilds(guild_id) ON DELETE CASCADE,
                actor_name BLOB NOT NULL,
                action INTEGER NOT NULL CHECK(action BETWEEN 0 AND 2),
                item_id INTEGER NOT NULL CHECK(item_id > 0),
                item_count INTEGER NOT NULL CHECK(item_count > 0),
                occurred_at INTEGER NOT NULL)
            """,
            "CREATE INDEX IF NOT EXISTS ix_guild_warehouse_history_recent ON guild_warehouse_history(guild_id,id DESC)",
        ]);
    }

    internal static void DeclareGuildDungeonRepeatBonus(SqliteConnection connection, SqliteTransaction? transaction)
        => Apply(connection, transaction,
            ["""
            CREATE TABLE IF NOT EXISTS guild_dungeon_repeat_bonus(
                character_id INTEGER PRIMARY KEY REFERENCES characters(character_id) ON DELETE CASCADE,
                progress INTEGER NOT NULL CHECK(progress>=0 AND progress<100)
            );
            """]);

    internal static void DeclareGuildMonthlyContributions(SqliteConnection connection, SqliteTransaction? transaction)
    {
        Apply(connection, transaction,
        [
            """
            CREATE TABLE IF NOT EXISTS guild_monthly_contribution_events (
                event_id INTEGER PRIMARY KEY, membership_id INTEGER,
                guild_id INTEGER NOT NULL REFERENCES guilds(guild_id) ON DELETE CASCADE,
                character_id INTEGER NOT NULL,
                character_name BLOB NOT NULL,
                source INTEGER NOT NULL CHECK(source IN (2,4,6)),
                event_key TEXT NOT NULL,
                earned_at INTEGER NOT NULL,
                points INTEGER NOT NULL CHECK(points > 0),
                UNIQUE(character_id,event_key)
            );
            CREATE INDEX IF NOT EXISTS ix_guild_monthly_contribution_events_guild
                ON guild_monthly_contribution_events(guild_id,earned_at,event_id);
            CREATE INDEX IF NOT EXISTS ix_guild_monthly_contribution_events_period
                ON guild_monthly_contribution_events(earned_at);
            CREATE INDEX IF NOT EXISTS ix_guild_gold_donations_period ON guild_gold_donations(donated_at);
            """,
            """
            CREATE TABLE IF NOT EXISTS guild_monthly_contribution_rewards (
                period_start INTEGER NOT NULL,
                character_id INTEGER NOT NULL REFERENCES characters(character_id) ON DELETE CASCADE,
                guild_id INTEGER NOT NULL,
                PRIMARY KEY(period_start,character_id)
            );
            """,
        ]);
    }

    internal static void DeclareGuildContributionEntries(SqliteConnection connection, SqliteTransaction? transaction)
    {
        Apply(connection, transaction,
        [
            """
            CREATE VIEW IF NOT EXISTS guild_contribution_entries AS
            SELECT guild_id,donor_character_id AS character_id,donor_name AS character_name,points,
                donated_at AS earned_at,3 AS source,donation_id AS source_id,membership_id
            FROM guild_gold_donations
            UNION ALL
            SELECT guild_id,character_id,character_name,points,earned_at,source,event_id,membership_id
            FROM guild_monthly_contribution_events;
            """,
        ]);
    }

    internal static void DeclareGuildClearContributions(SqliteConnection connection, SqliteTransaction? transaction)
    {
        Apply(connection, transaction,
            ["""
            CREATE TABLE IF NOT EXISTS guild_clear_contributions(
                membership_id INTEGER,
                guild_id INTEGER REFERENCES guilds(guild_id) ON DELETE SET NULL,
                character_id INTEGER NOT NULL REFERENCES characters(character_id) ON DELETE CASCADE,
                run_id TEXT NOT NULL, kind INTEGER NOT NULL CHECK(kind IN (1,2)), day INTEGER NOT NULL,
                earned_at INTEGER NOT NULL, points INTEGER NOT NULL CHECK(points>=0),
                PRIMARY KEY(character_id,run_id)
            );
            CREATE INDEX IF NOT EXISTS ix_guild_clear_contributions_day ON guild_clear_contributions(character_id,kind,day);
            CREATE INDEX IF NOT EXISTS ix_guild_clear_contributions_guild ON guild_clear_contributions(guild_id,character_id) WHERE points>0;
            """]);
    }

    internal static void DeclareGuildDailyContributions(SqliteConnection connection, SqliteTransaction? transaction)
    {
        Apply(connection, transaction,
            ["""
            CREATE TABLE IF NOT EXISTS guild_daily_contributions(
                membership_id INTEGER,
                guild_id INTEGER REFERENCES guilds(guild_id) ON DELETE SET NULL,
                character_id INTEGER NOT NULL REFERENCES characters(character_id) ON DELETE CASCADE,
                kind INTEGER NOT NULL CHECK(kind IN (1,2)), day INTEGER NOT NULL,
                earned_at INTEGER NOT NULL, points INTEGER NOT NULL CHECK(points>0),
                PRIMARY KEY(character_id,kind,day)
            );
            CREATE INDEX IF NOT EXISTS ix_guild_daily_contributions_guild ON guild_daily_contributions(guild_id,character_id);
            """]);
    }

    internal static void DeclareGuildRedPackets(SqliteConnection connection, SqliteTransaction? transaction)
        => Apply(connection, transaction, ["""
            CREATE TABLE IF NOT EXISTS guild_red_packet_purchases(
                character_id INTEGER NOT NULL REFERENCES characters(character_id) ON DELETE CASCADE,
                day INTEGER NOT NULL, amount INTEGER NOT NULL CHECK(amount > 0),
                PRIMARY KEY(character_id,day)
            );
            CREATE TABLE IF NOT EXISTS guild_red_packets(
                packet_id INTEGER PRIMARY KEY AUTOINCREMENT CHECK(packet_id BETWEEN 1 AND 2147483647),
                guild_id INTEGER NOT NULL, sender_id INTEGER NOT NULL, sender_account_id INTEGER NOT NULL,
                sender_name TEXT NOT NULL, item_id INTEGER NOT NULL CHECK(item_id > 0),
                total_amount INTEGER NOT NULL CHECK(total_amount >= shares),
                contribution_rate INTEGER NOT NULL CHECK(contribution_rate BETWEEN 1 AND 100),
                shares INTEGER NOT NULL CHECK(shares BETWEEN 5 AND 30),
                remaining INTEGER NOT NULL CHECK(remaining BETWEEN 0 AND total_amount),
                shares_left INTEGER NOT NULL CHECK(shares_left BETWEEN 0 AND shares),
                issued_at INTEGER NOT NULL, expires_at INTEGER NOT NULL CHECK(expires_at > issued_at),
                sender_departed INTEGER NOT NULL DEFAULT 0 CHECK(sender_departed IN (0,1)),
                settled_at INTEGER, refunded INTEGER NOT NULL DEFAULT 0 CHECK(refunded BETWEEN 0 AND remaining),
                contribution INTEGER NOT NULL DEFAULT 0 CHECK(contribution >= 0),
                CHECK((remaining=0 AND shares_left=0) OR (shares_left>0 AND remaining>=shares_left))
            );
            CREATE INDEX IF NOT EXISTS ix_guild_red_packets_guild ON guild_red_packets(guild_id,settled_at,packet_id);
            CREATE INDEX IF NOT EXISTS ix_guild_red_packets_due ON guild_red_packets(expires_at,packet_id) WHERE settled_at IS NULL;
            CREATE TABLE IF NOT EXISTS guild_red_packet_claims(
                packet_id INTEGER NOT NULL REFERENCES guild_red_packets(packet_id),
                account_id INTEGER NOT NULL, character_id INTEGER NOT NULL, character_name TEXT NOT NULL,
                amount INTEGER NOT NULL CHECK(amount > 0), taken_at INTEGER NOT NULL, day INTEGER NOT NULL,
                PRIMARY KEY(packet_id,account_id)
            );
            CREATE INDEX IF NOT EXISTS ix_guild_red_packet_claims_day ON guild_red_packet_claims(account_id,day);
            CREATE TRIGGER IF NOT EXISTS guild_red_packets_mark_departure
            AFTER DELETE ON guild_members BEGIN
                UPDATE guild_red_packets SET sender_departed=1
                WHERE guild_id=OLD.guild_id AND sender_id=OLD.character_id;
            END;
            """]);

    internal static void DeclareGuildGifts(SqliteConnection connection, SqliteTransaction? transaction)
    {
        Apply(connection, transaction,
        [
            """
            CREATE TABLE IF NOT EXISTS guild_gifts (
                sender_id INTEGER NOT NULL CHECK(sender_id BETWEEN 1 AND 4294967295),
                sender_name TEXT NOT NULL,
                recipient_id INTEGER NOT NULL CHECK(recipient_id BETWEEN 1 AND 4294967295),
                recipient_name TEXT NOT NULL,
                sent_day INTEGER NOT NULL,
                sent_at INTEGER NOT NULL CHECK(sent_at BETWEEN 1 AND 4294967295),
                product_id INTEGER NOT NULL CHECK(product_id BETWEEN 1 AND 65535),
                kind INTEGER NOT NULL CHECK(kind IN (1,3)),
                content_value INTEGER NOT NULL CHECK(content_value>0),
                duration_days INTEGER NOT NULL CHECK(duration_days>0),
                price INTEGER NOT NULL CHECK(price>0),
                claimed_at INTEGER NULL,
                voided INTEGER NOT NULL DEFAULT 0 CHECK(voided IN (0,1)),
                PRIMARY KEY(sender_id,recipient_id,sent_day),
                UNIQUE(sender_id,recipient_id,sent_at),
                CHECK(sender_id<>recipient_id))
            """,
            "CREATE INDEX IF NOT EXISTS guild_gifts_by_recipient ON guild_gifts(recipient_id,voided,claimed_at,sent_at)",
            """
            CREATE TRIGGER IF NOT EXISTS guild_gifts_recipient_disbanded AFTER DELETE ON guilds
            BEGIN
                UPDATE guild_gifts SET voided=1
                WHERE recipient_id=OLD.guild_id AND claimed_at IS NULL AND voided=0;
            END
            """
        ]);
    }

    internal static void DeclareGuildAlliances(SqliteConnection connection, SqliteTransaction? transaction)
    {
        Apply(connection, transaction,
        [
            """
            CREATE TABLE IF NOT EXISTS guild_alliance_applications (
                sender_id INTEGER NOT NULL REFERENCES guilds(guild_id) ON DELETE CASCADE,
                target_id INTEGER NOT NULL REFERENCES guilds(guild_id) ON DELETE CASCADE,
                message TEXT NOT NULL,
                applied_at INTEGER NOT NULL,
                PRIMARY KEY(sender_id,target_id),
                CHECK(sender_id<>target_id))
            """,
            "CREATE INDEX IF NOT EXISTS guild_alliance_applications_by_target ON guild_alliance_applications(target_id,applied_at,sender_id)",
            """
            CREATE TABLE IF NOT EXISTS guild_alliances (
                first_id INTEGER NOT NULL REFERENCES guilds(guild_id) ON DELETE CASCADE,
                second_id INTEGER NOT NULL REFERENCES guilds(guild_id) ON DELETE CASCADE,
                PRIMARY KEY(first_id),
                UNIQUE(second_id),
                CHECK(first_id<second_id))
            """,
            """
            CREATE TRIGGER IF NOT EXISTS guild_alliance_one_peer BEFORE INSERT ON guild_alliances
            WHEN EXISTS (SELECT 1 FROM guild_alliances
                         WHERE first_id IN (NEW.first_id,NEW.second_id) OR second_id IN (NEW.first_id,NEW.second_id))
            BEGIN SELECT RAISE(ABORT, 'guild already allied'); END
            """
        ]);
    }

    internal static void DeclareGuildBoard(SqliteConnection connection, SqliteTransaction? transaction)
    {
        Apply(connection, transaction,
        [
            """
            CREATE TABLE IF NOT EXISTS guild_board_posts (
                id INTEGER PRIMARY KEY AUTOINCREMENT CHECK(id BETWEEN 1 AND 2147483647),
                guild_id INTEGER NOT NULL REFERENCES guilds(guild_id) ON DELETE CASCADE,
                author_character_id INTEGER NOT NULL,
                author_name BLOB NOT NULL,
                author_job INTEGER NOT NULL CHECK(author_job BETWEEN 0 AND 255),
                author_is_leader INTEGER NOT NULL CHECK(author_is_leader IN (0, 1)),
                text TEXT NOT NULL,
                posted_at INTEGER NOT NULL)
            """,
            "CREATE INDEX IF NOT EXISTS ix_guild_board_posts_recent ON guild_board_posts(guild_id,id DESC)",
        ]);
    }

    internal static void DeclareGuildDungeonExtensions(SqliteConnection connection, SqliteTransaction? transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS guild_dungeon_extensions(
                guild_id INTEGER NOT NULL REFERENCES guilds(guild_id) ON DELETE CASCADE,
                period_start INTEGER NOT NULL,
                reset_at INTEGER NOT NULL CHECK(reset_at > period_start),
                PRIMARY KEY(guild_id,period_start))
            """;
        command.ExecuteNonQuery();
    }

    internal static void DeclareGuildDungeonProgress(SqliteConnection connection, SqliteTransaction? transaction)
    {
        Apply(connection, transaction,
        [
            """
            CREATE TABLE IF NOT EXISTS guild_dungeon_progress (
                guild_id INTEGER NOT NULL REFERENCES guilds(guild_id) ON DELETE CASCADE,
                period_start INTEGER NOT NULL, style_id INTEGER NOT NULL CHECK(style_id >= 0),
                dungeon_id INTEGER NOT NULL CHECK(dungeon_id > 0),
                clear_count INTEGER NOT NULL CHECK(clear_count BETWEEN 1 AND 2147483647),
                PRIMARY KEY(guild_id, period_start, style_id, dungeon_id))
            """,
            """
            CREATE TABLE IF NOT EXISTS guild_dungeon_clears (
                run_id TEXT NOT NULL, character_id INTEGER NOT NULL REFERENCES characters(character_id) ON DELETE CASCADE,
                guild_id INTEGER NOT NULL REFERENCES guilds(guild_id) ON DELETE CASCADE,
                period_start INTEGER NOT NULL, style_id INTEGER NOT NULL CHECK(style_id >= 0),
                dungeon_id INTEGER NOT NULL CHECK(dungeon_id > 0), contribution INTEGER NOT NULL CHECK(contribution >= 0),
                PRIMARY KEY(run_id, character_id))
            """,
            """
            CREATE INDEX IF NOT EXISTS ix_guild_dungeon_clears_guild ON guild_dungeon_clears(guild_id, character_id)
            """,
        ]);
    }

    internal static void DeclareGuildRankSettings(SqliteConnection connection, SqliteTransaction? transaction)
    {
        Apply(connection, transaction,
        [
            """
            CREATE TABLE IF NOT EXISTS guild_rank_settings (
                guild_id INTEGER NOT NULL REFERENCES guilds(guild_id) ON DELETE CASCADE,
                rank INTEGER NOT NULL CHECK(rank BETWEEN 1 AND 5),
                permission_mask INTEGER CHECK(permission_mask BETWEEN 0 AND 65535),
                name TEXT,
                CHECK(permission_mask IS NOT NULL OR name IS NOT NULL),
                PRIMARY KEY(guild_id, rank))
            """,
        ]);
    }

    internal static void DeclareGuildAttendance(SqliteConnection connection, SqliteTransaction? transaction)
    {
        Apply(connection, transaction,
        [
            """
            CREATE TABLE IF NOT EXISTS guild_attendance (
                guild_id INTEGER NOT NULL REFERENCES guilds(guild_id) ON DELETE CASCADE,
                day INTEGER NOT NULL,
                character_id INTEGER NOT NULL REFERENCES characters(character_id) ON DELETE CASCADE,
                PRIMARY KEY (guild_id, day, character_id))
            """,
        ]);
    }

    internal static void DeclareGuildDonationHistory(SqliteConnection connection, SqliteTransaction? transaction)
    {
        Apply(connection, transaction,
        [
            """
            CREATE TABLE IF NOT EXISTS guild_gold_donations (
                donation_id INTEGER PRIMARY KEY, membership_id INTEGER,
                guild_id INTEGER NOT NULL REFERENCES guilds(guild_id) ON DELETE CASCADE,
                donor_character_id INTEGER NOT NULL, donor_name BLOB NOT NULL,
                gold INTEGER NOT NULL CHECK(gold > 0), points INTEGER NOT NULL CHECK(points > 0),
                donated_at INTEGER NOT NULL)
            """,
            """
            CREATE INDEX IF NOT EXISTS guild_gold_donations_recent
                ON guild_gold_donations(guild_id, donated_at DESC, donation_id DESC)
            """,
        ]);
    }

    /// <summary>Creates every declared index that does not exist yet.</summary>
    /// <remarks>
    /// Separate from the tables because an index names columns, and on an older database the
    /// migration tool has to add those columns before the index can be made.
    /// </remarks>
    internal static void DeclareIndexes(SqliteConnection connection, SqliteTransaction? transaction) =>
        Apply(connection, transaction, Indexes);

    /// <summary>The shape a database says it is in; zero for one never stamped.</summary>
    internal static long VersionOf(SqliteConnection connection, SqliteTransaction? transaction = null)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "PRAGMA user_version;";
        return (long)command.ExecuteScalar()!;
    }

    internal static void Stamp(SqliteConnection connection, SqliteTransaction? transaction, int version)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"PRAGMA user_version={version};";
        command.ExecuteNonQuery();
    }

    private static bool IsEmpty(SqliteConnection connection, SqliteTransaction transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%';";
        return (long)command.ExecuteScalar()! == 0;
    }

    /// <summary>
    /// How the database keeps what is being written apart from what is being read.
    /// </summary>
    /// <remarks>
    /// Set here because it is a property of the database file rather than of any connection: once
    /// applied it stays, and this is the one place that decides what the file looks like.
    ///
    /// It is what makes a use case able to read several tables as one question. Under the default
    /// journal, a reader holds the file until it finishes, so anyone wanting to write during a
    /// long read is refused rather than delayed. Here a reader sees the database as it stood when
    /// it began and a writer carries on regardless -- which is the whole point of giving reads a
    /// transaction of their own.
    ///
    /// The answer is read back rather than discarded. Asking for this mode is a request the
    /// database may decline, and a declined one leaves everything working except the guarantee it
    /// was asked for: reads would go back to being able to see a change land in the middle of
    /// them, with nothing anywhere saying so.
    /// </remarks>
    private static void KeepWritersAndReadersApart(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA journal_mode=WAL;";
        var mode = command.ExecuteScalar() as string;
        if (!string.Equals(mode, "wal", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"This database answered '{mode}' when asked to keep writers and readers apart, "
                + "so a use case reading several tables could not see one moment.");
        }
    }

    private static void Apply(SqliteConnection connection, SqliteTransaction? transaction, string[] statements)
    {
        foreach (var statement in statements)
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = statement;
            command.ExecuteNonQuery();
        }
    }

    /// <remarks>
    /// The order is the one the database reported and carries no meaning.
    ///
    /// <c>item_slots</c> is the one declaration here that was not read back out of a database,
    /// because no database has ever had it. It says where a thing is -- which owner's which
    /// container's which position, holding what, and how many -- and it says it the same way for
    /// a thing that has an identity of its own and for a pile that has none. Which of the two a
    /// row is saying is <c>kind</c>: <c>world</c> means <c>id</c> names a row of <c>items</c> and
    /// there is exactly one of it, <c>template</c> means <c>id</c> names an archive template and
    /// <c>count</c> says how many.
    ///
    /// <c>core_uid</c> is beside them because a pile keeps a row of <c>items</c> too -- the
    /// eighty-two bytes it is sent to the client as are not reconstructible from a template number
    /// and a count -- and <c>id</c> for a pile names the template rather than that row. So the
    /// position names its row outright: for a thing with an identity the two are the same number,
    /// which the table holds them to, and for a pile <c>core_uid</c> is the only thing that says
    /// which row is the pile's. It is what makes a row nothing points at answerable in one
    /// condition, and what lets a position be emptied without a position column to find its row by.
    ///
    /// <b><c>items</c> no longer says where anything is.</b> The four columns that used to --
    /// <c>owner_scope</c>, <c>owner_id</c>, <c>list_type</c>, <c>slot_index</c> -- are gone, and so
    /// is the uniqueness over them. A thing's row is what it is; where it is, is a row of
    /// <c>item_slots</c> naming it, and there is exactly one place that answers that question now.
    ///
    /// <c>items</c> grew the eight columns a contract creature carries beyond its core, named the
    /// way the avatar's are: the row is the thing, and what a thing of that kind carries are
    /// columns of it. They are absent on every row that is not one.
    ///
    /// <c>item_uid</c> is now bounded. It is the value a creature's identity goes on the wire as,
    /// and that field is a signed 32-bit integer, so a database able to hand out a larger one
    /// would be handing out an identity the server cannot say. The bound is on the column that
    /// allocates it rather than on a caller, because allocation is the only place one is made.
    /// </remarks>
    private const string TableDeclarations = """
        CREATE TABLE IF NOT EXISTS darkelf_ruins_progress (
            character_id INTEGER PRIMARY KEY REFERENCES characters(character_id) ON DELETE CASCADE,
            revision INTEGER NOT NULL DEFAULT 0, license INTEGER NOT NULL DEFAULT 1, clears INTEGER NOT NULL DEFAULT 0,
            day TEXT NOT NULL DEFAULT '0001-01-01', entries INTEGER NOT NULL DEFAULT 0,
            month TEXT NOT NULL DEFAULT '0001-01-01', monthly_entries INTEGER NOT NULL DEFAULT 0,
            guardians INTEGER NOT NULL DEFAULT 0
        );
        CREATE TABLE IF NOT EXISTS darkelf_ruins_rewards (
            character_id INTEGER NOT NULL REFERENCES characters(character_id) ON DELETE CASCADE,
            run_id TEXT NOT NULL, reward_json TEXT NOT NULL,
            claimed INTEGER NOT NULL DEFAULT 0, presentation_stage INTEGER NOT NULL DEFAULT 0,
            PRIMARY KEY(character_id,run_id)
        );
        CREATE TABLE IF NOT EXISTS marriage_quest_bindings (
            character_id INTEGER NOT NULL, quest_id INTEGER NOT NULL,
            proposal_id TEXT NOT NULL REFERENCES marriage_proposals(id), accepted_at INTEGER NOT NULL,
            PRIMARY KEY(character_id,quest_id)
        );
        CREATE TABLE IF NOT EXISTS marriage_trial_clears (
            character_id INTEGER NOT NULL, quest_id INTEGER NOT NULL,
            proposal_id TEXT NOT NULL REFERENCES marriage_proposals(id), run_id TEXT NOT NULL,
            PRIMARY KEY(character_id,quest_id,proposal_id,run_id)
        );
        CREATE TABLE IF NOT EXISTS marriage_proposals (
            id TEXT PRIMARY KEY, payload_json TEXT NOT NULL, state INTEGER NOT NULL CHECK(state BETWEEN 0 AND 3),
            revision INTEGER NOT NULL, created_at INTEGER NOT NULL, response INTEGER
        );
        CREATE TABLE IF NOT EXISTS marriage_proposal_participants (
            proposal_id TEXT NOT NULL REFERENCES marriage_proposals(id), role INTEGER NOT NULL CHECK(role IN(0,1)),
            character_id INTEGER NOT NULL, active INTEGER NOT NULL CHECK(active IN(0,1)),
            PRIMARY KEY(proposal_id,role), UNIQUE(proposal_id,character_id)
        );
        CREATE TABLE IF NOT EXISTS marriage_ceremonies (
            id TEXT PRIMARY KEY,
            relation_id TEXT NOT NULL REFERENCES marriage_proposals(id),
            partner_character_id INTEGER NOT NULL,
            payload_json TEXT NOT NULL,
            tier INTEGER NOT NULL CHECK(tier=0),
            wait_index INTEGER NOT NULL CHECK(wait_index BETWEEN 0 AND 2),
            state INTEGER NOT NULL CHECK(state BETWEEN 0 AND 3),
            revision INTEGER NOT NULL CHECK(revision>=1),
            created_at INTEGER NOT NULL,
            expires_at INTEGER NOT NULL,
            response INTEGER CHECK(response BETWEEN 0 AND 2)
        );
        CREATE UNIQUE INDEX IF NOT EXISTS ux_marriage_ceremonies_active_relation
            ON marriage_ceremonies(relation_id) WHERE state IN (0,1);
        CREATE TABLE IF NOT EXISTS marriage_weddings (
            ceremony_id TEXT PRIMARY KEY REFERENCES marriage_ceremonies(id),
            relation_id TEXT NOT NULL REFERENCES marriage_proposals(id),payload_json TEXT NOT NULL,
            phase INTEGER NOT NULL CHECK(phase BETWEEN 0 AND 2),paid_gold INTEGER NOT NULL CHECK(paid_gold>=0),
            completed_at INTEGER NOT NULL DEFAULT 0
        );
        CREATE UNIQUE INDEX IF NOT EXISTS ux_marriage_weddings_married ON marriage_weddings(relation_id) WHERE phase=1;
        CREATE TABLE IF NOT EXISTS marriage_wedding_guests (
            ceremony_id TEXT NOT NULL REFERENCES marriage_weddings(ceremony_id),guest_character_id INTEGER NOT NULL,
            inviter_character_id INTEGER NOT NULL,context_key INTEGER NOT NULL,gold INTEGER NOT NULL CHECK(gold>=0),
            PRIMARY KEY(ceremony_id,guest_character_id)
        );
        CREATE TABLE IF NOT EXISTS marriage_guest_comments (
            id INTEGER PRIMARY KEY AUTOINCREMENT,relation_id TEXT NOT NULL REFERENCES marriage_proposals(id),
            author_id INTEGER NOT NULL,author_name BLOB NOT NULL,sort_key INTEGER NOT NULL,text BLOB NOT NULL CHECK(length(text) BETWEEN 1 AND 20)
        );
        CREATE INDEX IF NOT EXISTS ix_marriage_guest_comments_relation ON marriage_guest_comments(relation_id,sort_key);
        CREATE TABLE IF NOT EXISTS marriage_wedding_cleanup (
            ceremony_id TEXT NOT NULL REFERENCES marriage_weddings(ceremony_id),
            character_id INTEGER NOT NULL,payload_json TEXT NOT NULL,
            PRIMARY KEY(ceremony_id,character_id)
        );
        CREATE TABLE IF NOT EXISTS marriage_church_rooms (
            token INTEGER PRIMARY KEY AUTOINCREMENT,
            ceremony_id TEXT NOT NULL UNIQUE REFERENCES marriage_ceremonies(id),
            channel_id INTEGER NOT NULL CHECK(channel_id>0),
            town_id INTEGER NOT NULL CHECK(town_id BETWEEN 0 AND 255),
            area_id INTEGER NOT NULL CHECK(area_id BETWEEN 12 AND 62),
            prepared_at INTEGER NOT NULL,ready_until INTEGER NOT NULL,
            UNIQUE(channel_id,town_id,area_id)
        );
        CREATE TABLE IF NOT EXISTS marriage_church_admissions (
            ceremony_id TEXT NOT NULL REFERENCES marriage_church_rooms(ceremony_id),
            character_id INTEGER NOT NULL,PRIMARY KEY(ceremony_id,character_id)
        );
        CREATE TABLE IF NOT EXISTS marriage_relations (
            id TEXT PRIMARY KEY REFERENCES marriage_proposals(id),
            stage INTEGER NOT NULL CHECK(stage BETWEEN 0 AND 15),
            revision INTEGER NOT NULL CHECK(revision>=1),
            stage_since INTEGER NOT NULL,
            ceremony_id TEXT REFERENCES marriage_ceremonies(id),
            married_at INTEGER,
            CHECK((stage IN (2,3,4)) = (ceremony_id IS NOT NULL))
        );
        CREATE TABLE IF NOT EXISTS marriage_points_migration_audit(relation_id TEXT PRIMARY KEY,shared_points INTEGER NOT NULL,first_points INTEGER NOT NULL,second_points INTEGER NOT NULL);
        CREATE TABLE IF NOT EXISTS marriage_personal_points(relation_id TEXT NOT NULL REFERENCES marriage_relations(id),character_id INTEGER NOT NULL,points INTEGER NOT NULL CHECK(points BETWEEN 0 AND 999),revision INTEGER NOT NULL DEFAULT 1,PRIMARY KEY(relation_id,character_id));
        CREATE TABLE IF NOT EXISTS marriage_daily_points(character_id INTEGER NOT NULL,period INTEGER NOT NULL,PRIMARY KEY(character_id,period));
        CREATE TABLE IF NOT EXISTS marriage_ring_state(relation_id TEXT PRIMARY KEY REFERENCES marriage_relations(id),level INTEGER NOT NULL CHECK(level BETWEEN 0 AND 5));
        CREATE TABLE IF NOT EXISTS marriage_capsules(
            relation_id TEXT NOT NULL REFERENCES marriage_relations(id), character_id INTEGER NOT NULL REFERENCES characters(character_id),
            energy INTEGER NOT NULL CHECK(energy>=0), owned INTEGER NOT NULL CHECK(owned BETWEEN 0 AND 255),
            pending INTEGER NOT NULL CHECK(pending BETWEEN 0 AND 255), PRIMARY KEY(relation_id,character_id));
        CREATE TABLE IF NOT EXISTS marriage_capsule_clears(
            character_id INTEGER NOT NULL REFERENCES characters(character_id),run_id TEXT NOT NULL,
            relation_id TEXT NOT NULL REFERENCES marriage_relations(id),PRIMARY KEY(character_id,run_id));
        CREATE TABLE IF NOT EXISTS marriage_housing_rooms(couple_no INTEGER PRIMARY KEY AUTOINCREMENT,relation_id TEXT NOT NULL UNIQUE REFERENCES marriage_relations(id));
        CREATE TABLE IF NOT EXISTS marriage_housing_storage(relation_id TEXT NOT NULL REFERENCES marriage_relations(id),slot INTEGER NOT NULL CHECK(slot BETWEEN 0 AND 39),item_id INTEGER NOT NULL,count INTEGER NOT NULL CHECK(count>0),PRIMARY KEY(relation_id,slot));
        CREATE TABLE IF NOT EXISTS marriage_housing_placements(relation_id TEXT NOT NULL REFERENCES marriage_relations(id),slot INTEGER NOT NULL CHECK(slot BETWEEN 0 AND 27),item_id INTEGER NOT NULL,PRIMARY KEY(relation_id,slot));
        CREATE TABLE IF NOT EXISTS marriage_housing_trees(relation_id TEXT PRIMARY KEY REFERENCES marriage_relations(id),payload_json TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS marriage_housing_harvests(planting_id TEXT NOT NULL,round INTEGER NOT NULL,payload_json TEXT NOT NULL,PRIMARY KEY(planting_id,round));
        CREATE TABLE IF NOT EXISTS sao_tower_progress(season TEXT PRIMARY KEY,round INTEGER NOT NULL CHECK(round>=1),next_floor INTEGER NOT NULL CHECK(next_floor BETWEEN 1 AND 100),revision INTEGER NOT NULL CHECK(revision>=0));
        CREATE TABLE IF NOT EXISTS southern_dale_daily_quest(character_id INTEGER NOT NULL REFERENCES characters(character_id) ON DELETE CASCADE,period TEXT NOT NULL,PRIMARY KEY(character_id,period));
        CREATE TABLE IF NOT EXISTS southern_dale_clear_rewards(run_id TEXT NOT NULL,character_id INTEGER NOT NULL REFERENCES characters(character_id) ON DELETE CASCADE,PRIMARY KEY(run_id,character_id));
        CREATE TABLE IF NOT EXISTS sao_first_clears(season TEXT NOT NULL,round INTEGER NOT NULL,floor INTEGER NOT NULL,run_id TEXT NOT NULL UNIQUE,PRIMARY KEY(season,round,floor));
        CREATE TABLE IF NOT EXISTS sao_first_clear_rewards(run_id TEXT NOT NULL,character_id INTEGER NOT NULL,item_id INTEGER NOT NULL,PRIMARY KEY(run_id,character_id),FOREIGN KEY(run_id) REFERENCES sao_first_clears(run_id));
        CREATE TABLE IF NOT EXISTS character_guardian_altar (
            character_id INTEGER PRIMARY KEY REFERENCES characters(character_id) ON DELETE CASCADE,
            revision INTEGER NOT NULL CHECK(revision>=0),state_json TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS guardian_altar_settlements (
            character_id INTEGER NOT NULL REFERENCES characters(character_id) ON DELETE CASCADE,
            run_id TEXT NOT NULL,round INTEGER NOT NULL CHECK(round>=0),PRIMARY KEY(character_id,run_id,round)
        );
        CREATE TABLE IF NOT EXISTS character_despair_tower (
            character_id INTEGER PRIMARY KEY REFERENCES characters(character_id) ON DELETE CASCADE,
            highest_cleared_floor INTEGER NOT NULL CHECK(highest_cleared_floor BETWEEN 1 AND 100),
            last_clear_run TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS character_mirror_quests(
            character_id INTEGER NOT NULL, run_id TEXT NOT NULL, state_json TEXT NOT NULL,
            PRIMARY KEY(character_id,run_id), FOREIGN KEY(character_id) REFERENCES characters(character_id));
        CREATE TABLE IF NOT EXISTS character_mirror_daily(
            character_id INTEGER NOT NULL, day TEXT NOT NULL, entries INTEGER NOT NULL DEFAULT 0,
            clears INTEGER NOT NULL DEFAULT 0, daily_reward_claimed INTEGER NOT NULL DEFAULT 0,
            PRIMARY KEY(character_id,day), FOREIGN KEY(character_id) REFERENCES characters(character_id));
        CREATE TABLE IF NOT EXISTS achievement_consumed_facts(character_id INTEGER NOT NULL,event_id TEXT NOT NULL,PRIMARY KEY(character_id,event_id));
        CREATE TABLE IF NOT EXISTS title_book_unlocks(character_id INTEGER NOT NULL,category INTEGER NOT NULL,slot_index INTEGER NOT NULL,item_id INTEGER NOT NULL,PRIMARY KEY(character_id,category,slot_index));
        CREATE TABLE IF NOT EXISTS account_epic_pieces(account_id INTEGER NOT NULL REFERENCES accounts(account_id),piece_id INTEGER NOT NULL CHECK(piece_id>0),count INTEGER NOT NULL CHECK(count BETWEEN 1 AND 2147483647),PRIMARY KEY(account_id,piece_id));
        CREATE TABLE IF NOT EXISTS domain_events(sequence INTEGER PRIMARY KEY AUTOINCREMENT,event_id TEXT NOT NULL UNIQUE,batch_id TEXT NOT NULL,occurred_at INTEGER NOT NULL,origin_instance_id TEXT NOT NULL,event_type TEXT NOT NULL,schema_version INTEGER NOT NULL CHECK(schema_version>0),payload_json TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS domain_event_deliveries(event_id TEXT NOT NULL REFERENCES domain_events(event_id),subscriber_id TEXT NOT NULL,coalescing_key TEXT,state INTEGER NOT NULL DEFAULT 0 CHECK(state IN(0,1,2)),attempt_count INTEGER NOT NULL DEFAULT 0,next_attempt_at INTEGER NOT NULL,processed_at INTEGER,last_error TEXT NOT NULL DEFAULT '',PRIMARY KEY(event_id,subscriber_id));
        CREATE TABLE IF NOT EXISTS gm_administrators (id INTEGER PRIMARY KEY AUTOINCREMENT,login_name TEXT NOT NULL UNIQUE,password_record TEXT NOT NULL,enabled INTEGER NOT NULL,permissions INTEGER NOT NULL);
        CREATE TABLE IF NOT EXISTS gm_sessions (token_hash TEXT PRIMARY KEY,administrator_id INTEGER NOT NULL,expires_at INTEGER NOT NULL);
        CREATE TABLE IF NOT EXISTS gm_audit (operation_id TEXT PRIMARY KEY,occurred_at INTEGER NOT NULL,action TEXT NOT NULL,administrator_id INTEGER,administrator_name TEXT,target TEXT NOT NULL,outcome TEXT NOT NULL,reason TEXT NOT NULL,actor_kind TEXT NOT NULL DEFAULT 'gm',account_id INTEGER);
        CREATE TABLE IF NOT EXISTS gm_mail_drafts (administrator_id INTEGER PRIMARY KEY,document TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS gm_mail_templates (administrator_id INTEGER NOT NULL,id TEXT NOT NULL,name TEXT NOT NULL,document TEXT NOT NULL,PRIMARY KEY(administrator_id,id),UNIQUE(administrator_id,name));
        CREATE TABLE IF NOT EXISTS gm_mail_operations (administrator_id INTEGER NOT NULL,request_id TEXT NOT NULL,payload_hash TEXT NOT NULL,committed_at INTEGER NOT NULL,receipt TEXT NOT NULL,PRIMARY KEY(administrator_id,request_id));
        CREATE TABLE IF NOT EXISTS player_portal_settings(id INTEGER PRIMARY KEY CHECK(id=1),enabled INTEGER NOT NULL CHECK(enabled IN(0,1)),cera_enabled INTEGER NOT NULL CHECK(cera_enabled IN(0,1)),mail_enabled INTEGER NOT NULL CHECK(mail_enabled IN(0,1)),cera_per_grant INTEGER NOT NULL CHECK(cera_per_grant>=0),cera_per_day INTEGER NOT NULL CHECK(cera_per_day>=0),token_cera_per_grant INTEGER NOT NULL CHECK(token_cera_per_grant>=0),token_cera_per_day INTEGER NOT NULL CHECK(token_cera_per_day>=0),mail_gold_per_mail INTEGER NOT NULL CHECK(mail_gold_per_mail>=0),mails_per_day INTEGER NOT NULL CHECK(mails_per_day>=0),revision INTEGER NOT NULL CHECK(revision>=1));
        CREATE TABLE IF NOT EXISTS player_portal_sessions(token_hash TEXT PRIMARY KEY,account_id INTEGER NOT NULL,created_at INTEGER NOT NULL,expires_at INTEGER NOT NULL);
        CREATE TABLE IF NOT EXISTS player_portal_operations(account_id INTEGER NOT NULL,request_id TEXT NOT NULL,kind TEXT NOT NULL CHECK(kind IN('cera','mail')),currency TEXT,amount INTEGER NOT NULL CHECK(amount>=0),payload_hash TEXT NOT NULL,receipt_json TEXT NOT NULL,period_day TEXT NOT NULL,committed_at INTEGER NOT NULL,PRIMARY KEY(account_id,request_id));
        CREATE TABLE IF NOT EXISTS character_relations(owner_id INTEGER NOT NULL REFERENCES characters(character_id) ON DELETE CASCADE,target_id INTEGER NOT NULL REFERENCES characters(character_id) ON DELETE CASCADE,kind INTEGER NOT NULL CHECK(kind BETWEEN 1 AND 255),created_at INTEGER NOT NULL,dungeon_id INTEGER,PRIMARY KEY(owner_id,kind,target_id),CHECK(owner_id<>target_id));
        CREATE INDEX IF NOT EXISTS ix_character_relations_target ON character_relations(target_id,kind);
        CREATE TABLE IF NOT EXISTS auction_listings(listing_id INTEGER PRIMARY KEY AUTOINCREMENT,market INTEGER NOT NULL CHECK(market IN(0,1)),state INTEGER NOT NULL CHECK(state BETWEEN 0 AND 3),seller_character_id INTEGER NOT NULL,seller_account_id INTEGER NOT NULL,seller_name BLOB NOT NULL,item_id INTEGER NOT NULL CHECK(item_id>0),quantity_initial INTEGER NOT NULL CHECK(quantity_initial>0),gold_amount INTEGER NOT NULL DEFAULT 0 CHECK(gold_amount>=0),start_price INTEGER CHECK(start_price>0),buyout_price INTEGER CHECK(buyout_price>0),unit_price INTEGER CHECK(unit_price>0),current_bid INTEGER CHECK(current_bid>0),top_bidder_character_id INTEGER,top_bidder_account_id INTEGER,deposit INTEGER NOT NULL DEFAULT 0 CHECK(deposit>=0),fee_rate_bp INTEGER NOT NULL CHECK(fee_rate_bp BETWEEN 0 AND 10000),created_at INTEGER NOT NULL,expires_at INTEGER NOT NULL,closed_at INTEGER,display_core BLOB,quantity_at_close INTEGER CHECK(quantity_at_close>=0 AND quantity_at_close<=quantity_initial AND (state<>0 OR quantity_at_close IS NULL)),CHECK(start_price IS NOT NULL OR buyout_price IS NOT NULL),CHECK((current_bid IS NULL)=(top_bidder_character_id IS NULL)));
        CREATE INDEX IF NOT EXISTS ix_auction_listings_due ON auction_listings(state,expires_at);
        CREATE INDEX IF NOT EXISTS ix_auction_listings_seller ON auction_listings(seller_character_id,state);
        CREATE INDEX IF NOT EXISTS ix_auction_listings_bidder ON auction_listings(top_bidder_character_id,state);
        CREATE INDEX IF NOT EXISTS ix_auction_listings_item ON auction_listings(market,state,item_id);
        CREATE TABLE IF NOT EXISTS auction_custody(listing_id INTEGER PRIMARY KEY REFERENCES auction_listings(listing_id),kind TEXT NOT NULL CHECK(kind IN('equipment','stackable')),item_uid INTEGER NOT NULL DEFAULT 0,item_id INTEGER NOT NULL,item_count INTEGER NOT NULL CHECK(item_count>0),item_core BLOB,CHECK(kind='stackable' OR (item_uid>0 AND item_count=1)),CHECK(kind='equipment' OR (item_uid=0 AND item_core IS NOT NULL)));
        CREATE UNIQUE INDEX IF NOT EXISTS ux_auction_custody_equipment ON auction_custody(item_uid) WHERE kind='equipment';
        CREATE TABLE IF NOT EXISTS auction_trades(trade_id INTEGER PRIMARY KEY AUTOINCREMENT,listing_id INTEGER NOT NULL,market INTEGER NOT NULL,item_id INTEGER NOT NULL,quantity INTEGER NOT NULL CHECK(quantity>0),price INTEGER NOT NULL CHECK(price>0),fee INTEGER NOT NULL CHECK(fee>=0),seller_character_id INTEGER NOT NULL,buyer_character_id INTEGER NOT NULL,settled_at INTEGER NOT NULL);
        CREATE INDEX IF NOT EXISTS ix_auction_trades_item ON auction_trades(market,item_id,settled_at);
        CREATE TABLE IF NOT EXISTS private_store_custody(owner_id INTEGER NOT NULL,display_slot INTEGER NOT NULL CHECK(display_slot BETWEEN 0 AND 13),unit_price INTEGER NOT NULL CHECK(unit_price>0),kind TEXT NOT NULL CHECK(kind IN('equipment','stackable')),item_uid INTEGER NOT NULL DEFAULT 0,item_id INTEGER NOT NULL,item_count INTEGER NOT NULL CHECK(item_count>0),item_core BLOB,PRIMARY KEY(owner_id,display_slot),CHECK(kind='stackable' OR (item_uid>0 AND item_count=1)),CHECK(kind='equipment' OR (item_uid=0 AND item_core IS NOT NULL)));
        CREATE UNIQUE INDEX IF NOT EXISTS ux_private_store_custody_equipment ON private_store_custody(item_uid) WHERE kind='equipment';
        CREATE TABLE IF NOT EXISTS event_activation_state(event_id INTEGER PRIMARY KEY,active INTEGER NOT NULL CHECK(active IN(0,1)),configuration_revision INTEGER NOT NULL,applied_at INTEGER NOT NULL);
        CREATE TABLE IF NOT EXISTS event_joust_schedule(id INTEGER PRIMARY KEY CHECK(id=1),revision INTEGER NOT NULL,input TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS event_joust_round(round_id TEXT PRIMARY KEY,starts_at INTEGER NOT NULL,ends_at INTEGER NOT NULL,settled INTEGER NOT NULL,input TEXT NOT NULL);
        CREATE INDEX IF NOT EXISTS ix_joust_round_time ON event_joust_round(starts_at DESC);
        CREATE TABLE IF NOT EXISTS event_joust_bet(character_id INTEGER NOT NULL,request_id TEXT NOT NULL,round_id TEXT NOT NULL REFERENCES event_joust_round(round_id),input TEXT NOT NULL,PRIMARY KEY(character_id,request_id));
        CREATE INDEX IF NOT EXISTS ix_joust_bet_round ON event_joust_bet(round_id);
        CREATE TABLE IF NOT EXISTS event_joust_result (
            result_index INTEGER PRIMARY KEY AUTOINCREMENT,
            round_id TEXT NOT NULL UNIQUE REFERENCES event_joust_round(round_id),
            starts_at INTEGER NOT NULL, winner_index INTEGER NOT NULL CHECK(winner_index BETWEEN 0 AND 11),
            odds TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS event_joust_knight_statistics (
            knight_index INTEGER PRIMARY KEY CHECK(knight_index BETWEEN 0 AND 11),
            wins INTEGER NOT NULL CHECK(typeof(wins)='integer' AND wins>=0),
            losses INTEGER NOT NULL CHECK(typeof(losses)='integer' AND losses>=0),
            championships INTEGER NOT NULL CHECK(typeof(championships)='integer' AND championships>=0));
        CREATE TABLE IF NOT EXISTS event_joust_statistics_round (
            round_id TEXT PRIMARY KEY REFERENCES event_joust_round(round_id));
        CREATE TABLE IF NOT EXISTS event_attendance_week(event_id INTEGER NOT NULL,season_id TEXT NOT NULL,account_id INTEGER NOT NULL,week_start INTEGER NOT NULL,clears INTEGER NOT NULL,attendance_no INTEGER NOT NULL,PRIMARY KEY(event_id,season_id,account_id,week_start));
        CREATE UNIQUE INDEX IF NOT EXISTS ux_event_attendance_claim ON event_attendance_week(event_id,season_id,account_id,attendance_no) WHERE attendance_no>0;
        CREATE TABLE IF NOT EXISTS event_consumed_runs(event_id INTEGER NOT NULL,season_id TEXT NOT NULL,account_id INTEGER NOT NULL,run_id TEXT NOT NULL,PRIMARY KEY(event_id,season_id,account_id,run_id));
        CREATE TABLE IF NOT EXISTS daily_refill_settings(id INTEGER PRIMARY KEY CHECK(id=1),revision INTEGER NOT NULL,input TEXT NOT NULL,updated_at INTEGER NOT NULL,updated_by TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS initialization_settings(kind TEXT PRIMARY KEY CHECK(kind IN ('account','character')),revision INTEGER NOT NULL,input TEXT NOT NULL,updated_at INTEGER NOT NULL,updated_by TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS gm_cera_operations (administrator_id INTEGER NOT NULL,request_id TEXT NOT NULL,payload_hash TEXT NOT NULL,committed_at INTEGER NOT NULL,receipt TEXT NOT NULL,PRIMARY KEY(administrator_id,request_id));
        CREATE TABLE IF NOT EXISTS notice_states (
            owner_type INTEGER NOT NULL CHECK(owner_type IN (0,1)),
            owner_id INTEGER NOT NULL CHECK(owner_id > 0),
            notice_group INTEGER NOT NULL CHECK(notice_group IN (0,1)),
            notice_id INTEGER NOT NULL CHECK(notice_id BETWEEN 0 AND 127),
            PRIMARY KEY(owner_type,owner_id,notice_group,notice_id)
        );
        CREATE TABLE IF NOT EXISTS npc_shop_purchase_counts (
            owner_scope TEXT NOT NULL CHECK(owner_scope IN ('account', 'character')),
            owner_id INTEGER NOT NULL CHECK(owner_id > 0),
            npc_id INTEGER NOT NULL CHECK(npc_id > 0),
            item_id INTEGER NOT NULL CHECK(item_id > 0),
            period TEXT NOT NULL,
            count INTEGER NOT NULL CHECK(count >= 0),
            PRIMARY KEY(owner_scope, owner_id, npc_id, item_id, period)
        );
        CREATE TABLE IF NOT EXISTS items ( item_uid INTEGER PRIMARY KEY AUTOINCREMENT CONSTRAINT world_identity_fits_the_wire CHECK (item_uid BETWEEN 1 AND 2147483647), item_core BLOB NOT NULL CHECK (length(item_core) = 82), created_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP, updated_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP, avatar_expire_date INTEGER, avatar_clear_id INTEGER, avatar_jewel_socket BLOB CHECK (avatar_jewel_socket IS NULL OR length(avatar_jewel_socket) = 30), avatar_color1 INTEGER, avatar_color2 INTEGER, avatar_delete_date INTEGER, creature_field04 INTEGER, creature_mode_flag INTEGER, creature_progress_value INTEGER, creature_mode1_field0a INTEGER, creature_mode1_field0b INTEGER, creature_field_after_value INTEGER, creature_text BLOB, creature_tail_flag INTEGER , is_mirror INTEGER NOT NULL DEFAULT 0 CHECK(is_mirror IN (0,1)), mirror_source_uid INTEGER, appearance_item_id INTEGER CHECK(appearance_item_id >= 0), guardian_gem_keys INTEGER NOT NULL DEFAULT 0, equipment_unlock_at_utc_ticks INTEGER CHECK (equipment_unlock_at_utc_ticks > 0), disjoint_prohibited INTEGER NOT NULL DEFAULT 0 CHECK (disjoint_prohibited IN (0,1)));
        CREATE TABLE IF NOT EXISTS item_slots ( owner_scope TEXT NOT NULL CHECK (owner_scope IN ('character', 'account')), owner_id INTEGER NOT NULL, list_type INTEGER NOT NULL, slot_index INTEGER NOT NULL, kind TEXT NOT NULL CHECK (kind IN ('world', 'template')), id INTEGER NOT NULL, core_uid INTEGER NOT NULL, count INTEGER NOT NULL, UNIQUE(owner_scope, owner_id, list_type, slot_index), CONSTRAINT slot_count_is_positive CHECK (count > 0), CONSTRAINT world_slot_holds_exactly_one CHECK (kind <> 'world' OR count = 1), CONSTRAINT world_slot_names_its_own_row CHECK (kind <> 'world' OR core_uid = id) );
        CREATE TABLE IF NOT EXISTS lucky_star_clear_rewards(run_id TEXT NOT NULL,character_id INTEGER NOT NULL,PRIMARY KEY(run_id,character_id));
        CREATE TABLE IF NOT EXISTS equipment_rental_instances(character_id INTEGER NOT NULL,item_uid INTEGER NOT NULL REFERENCES items(item_uid) ON DELETE CASCADE,template_id INTEGER NOT NULL,PRIMARY KEY(character_id,item_uid));
        CREATE TABLE IF NOT EXISTS character_rentals ( character_id INTEGER NOT NULL, item_id INTEGER NOT NULL, inventory_template_id INTEGER NOT NULL DEFAULT 0, expire_time INTEGER NOT NULL, PRIMARY KEY (character_id, item_id) );
        CREATE TABLE IF NOT EXISTS character_item_cooldowns ( character_id INTEGER NOT NULL, sort_order INTEGER NOT NULL, item_id INTEGER NOT NULL, value INTEGER NOT NULL, PRIMARY KEY (character_id, sort_order) );
        CREATE TABLE IF NOT EXISTS character_item_effects ( character_id INTEGER NOT NULL, sort_order INTEGER NOT NULL, item_id INTEGER NOT NULL, value INTEGER NOT NULL, PRIMARY KEY (character_id, sort_order) );
        CREATE TABLE IF NOT EXISTS account_cargo_state ( account_id INTEGER PRIMARY KEY, selection_key INTEGER NOT NULL DEFAULT 0, value32 INTEGER NOT NULL DEFAULT 0, updated_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP );
        CREATE TABLE IF NOT EXISTS account_increase_chance_lottery_progress(account_id INTEGER NOT NULL,item_template_id INTEGER NOT NULL,reward_index INTEGER NOT NULL,PRIMARY KEY(account_id,item_template_id,reward_index));
        CREATE TABLE IF NOT EXISTS account_premiums(account_id INTEGER NOT NULL,premium_type INTEGER NOT NULL,end_time INTEGER NOT NULL DEFAULT 0,updated_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,PRIMARY KEY(account_id,premium_type));
        CREATE TABLE IF NOT EXISTS account_purchase_restrictions(account_id INTEGER NOT NULL,restriction_id INTEGER NOT NULL CHECK(restriction_id>0),end_time INTEGER NOT NULL CHECK(end_time BETWEEN 1 AND 2147439600),PRIMARY KEY(account_id,restriction_id));
        CREATE TABLE IF NOT EXISTS account_hotkey_options(account_id INTEGER NOT NULL,key_type INTEGER NOT NULL CHECK(key_type BETWEEN 0 AND 255),payload BLOB NOT NULL CHECK(length(payload)<=65536),PRIMARY KEY(account_id,key_type));
        CREATE TABLE IF NOT EXISTS account_settings(account_id INTEGER PRIMARY KEY,main_game_option BLOB,quickchat_bank0 BLOB,quickchat_bank1 BLOB,hotkey_key_type INTEGER NOT NULL DEFAULT 0,hotkey_slots BLOB);
        CREATE TABLE IF NOT EXISTS accounts ( account_id INTEGER PRIMARY KEY AUTOINCREMENT, m_id TEXT NOT NULL UNIQUE, password_hash TEXT NOT NULL DEFAULT '', last_login_ip TEXT NOT NULL DEFAULT '', last_login_at TEXT, created_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP , cera INTEGER NOT NULL DEFAULT 0, token_cera INTEGER NOT NULL DEFAULT 0, happy_token_cera INTEGER NOT NULL DEFAULT 0, lucky_star INTEGER NOT NULL DEFAULT 0, honor_exp INTEGER NOT NULL DEFAULT 0, growth_capsule_exp INTEGER NOT NULL DEFAULT 0, seria_luck_value INTEGER NOT NULL DEFAULT 0, extra_character_slots INTEGER NOT NULL DEFAULT 0 CHECK(extra_character_slots BETWEEN 0 AND 8));
        CREATE TABLE IF NOT EXISTS character_achievement_complete(character_id INTEGER, sort_order INTEGER, achievement_id INTEGER, p1 INTEGER, p2 INTEGER, p3 INTEGER, p4 INTEGER, PRIMARY KEY(character_id,achievement_id));
        CREATE TABLE IF NOT EXISTS character_active_quests(character_id INTEGER, slot INTEGER, quest_id INTEGER, trigger_value INTEGER NOT NULL DEFAULT 0, PRIMARY KEY(character_id,slot));
        CREATE TABLE IF NOT EXISTS character_quest_acceptance_times(character_id INTEGER NOT NULL,slot INTEGER NOT NULL,accepted_at_ticks INTEGER NOT NULL,PRIMARY KEY(character_id,slot));
        CREATE TABLE IF NOT EXISTS character_buy_restrict_items(character_id INTEGER NOT NULL,sort_order INTEGER NOT NULL,entry_id INTEGER NOT NULL,sentinel_or_value INTEGER NOT NULL,flag INTEGER NOT NULL,PRIMARY KEY(character_id,sort_order));
        CREATE TABLE IF NOT EXISTS character_collectbox_slots(character_id INTEGER, box_index INTEGER, slot_index INTEGER, item_id INTEGER, PRIMARY KEY(character_id,box_index,slot_index));
        CREATE TABLE IF NOT EXISTS character_condition ( action_byte INTEGER NOT NULL DEFAULT 0, aura_flag INTEGER NOT NULL DEFAULT 0, black_count INTEGER NOT NULL DEFAULT 0, champion_break_key_id INTEGER NOT NULL DEFAULT 0, champion_break_mode INTEGER NOT NULL DEFAULT 0, champion_break_value INTEGER NOT NULL DEFAULT 0, channel_display_mode INTEGER NOT NULL DEFAULT 0, channel_type INTEGER NOT NULL DEFAULT 0, chaos_point INTEGER NOT NULL DEFAULT 0, character_id INTEGER PRIMARY KEY, chat_ban_end_time INTEGER NOT NULL DEFAULT 0, costume_flag INTEGER NOT NULL DEFAULT 0, creature_buffer BLOB, creature_field1 INTEGER NOT NULL DEFAULT 0, creature_field2 INTEGER NOT NULL DEFAULT 0, creature_field3 INTEGER NOT NULL DEFAULT 0, creature_field4 INTEGER NOT NULL DEFAULT 0, crystal_cube_grade INTEGER NOT NULL DEFAULT 255, crystal_cube_type INTEGER NOT NULL DEFAULT 0, dimension_flag1 INTEGER NOT NULL DEFAULT 0, dimension_flag2 INTEGER NOT NULL DEFAULT 0, dimension_flag3 INTEGER NOT NULL DEFAULT 0, dimension_flag4 INTEGER NOT NULL DEFAULT 0, disguise_kind INTEGER NOT NULL DEFAULT 0, emotion_index INTEGER NOT NULL DEFAULT 0, fatigue_display_update INTEGER NOT NULL DEFAULT 0, fatigue_penalty INTEGER NOT NULL DEFAULT 0, fatigue_update INTEGER NOT NULL DEFAULT 0, hardcore_death_count INTEGER NOT NULL DEFAULT 0, is_disguised INTEGER NOT NULL DEFAULT 0, is_event_character INTEGER NOT NULL DEFAULT 0, is_hardcore_dead INTEGER NOT NULL DEFAULT 0, is_hardcore_mode INTEGER NOT NULL DEFAULT 0, is_premium_pc_room INTEGER NOT NULL DEFAULT 0, is_private_store INTEGER NOT NULL DEFAULT 0, is_return_user INTEGER NOT NULL DEFAULT 0, link_slot_enabled INTEGER NOT NULL DEFAULT 0, link_type_a INTEGER NOT NULL DEFAULT 0, link_type_b INTEGER NOT NULL DEFAULT 0, mood_value INTEGER NOT NULL DEFAULT 0, pc_room_id INTEGER NOT NULL DEFAULT 65537, pc_room_state INTEGER, pet_display_flag INTEGER NOT NULL DEFAULT 0, return_user_flag INTEGER NOT NULL DEFAULT 1, server_group_id INTEGER NOT NULL DEFAULT 0, stamina INTEGER NOT NULL DEFAULT 0, title_display_flag INTEGER NOT NULL DEFAULT 0, trailing_byte INTEGER NOT NULL DEFAULT 0 );
        CREATE TABLE IF NOT EXISTS character_collectbox_state ( character_id INTEGER PRIMARY KEY, selected_box_index INTEGER NOT NULL CHECK(selected_box_index BETWEEN 1 AND 255) );
        CREATE TABLE IF NOT EXISTS character_container_state ( character_id INTEGER NOT NULL, list_type INTEGER NOT NULL, list_param16 INTEGER NOT NULL DEFAULT 0, PRIMARY KEY (character_id, list_type) );
        CREATE TABLE IF NOT EXISTS character_daily_challenge_entries(character_id INTEGER, group_index INTEGER, entry_index INTEGER, track_like_id INTEGER, value_a INTEGER, value_b INTEGER, PRIMARY KEY(character_id,group_index,entry_index));
        CREATE TABLE IF NOT EXISTS character_daily_challenge_tail_ids(character_id INTEGER, sort_order INTEGER, id_value INTEGER, PRIMARY KEY(character_id,sort_order));
        CREATE TABLE IF NOT EXISTS character_daily_challenges ( character_id INTEGER, group_index INTEGER, group_id INTEGER, claimed_at TEXT, PRIMARY KEY(character_id,group_index) );
        CREATE TABLE IF NOT EXISTS character_fatigue(character_id INTEGER PRIMARY KEY, used INTEGER NOT NULL CHECK(used>=0), consumed_today INTEGER NOT NULL CHECK(consumed_today>=0), updated_at INTEGER NOT NULL);
        CREATE TABLE IF NOT EXISTS character_daily_counters(character_id INTEGER, counter_key TEXT, period TEXT, value INTEGER, last_consumed_at INTEGER, PRIMARY KEY(character_id,counter_key));
        CREATE TABLE IF NOT EXISTS character_daily_schedule_states(character_id INTEGER, sort_order INTEGER, param_a INTEGER, mode_or_state INTEGER, content_id INTEGER, param_b INTEGER, PRIMARY KEY(character_id,sort_order));
        CREATE TABLE IF NOT EXISTS character_dark_knight_combo_skill_pages(character_id INTEGER, page_index INTEGER, body BLOB NOT NULL, PRIMARY KEY(character_id,page_index));
        CREATE TABLE IF NOT EXISTS character_dimensions(character_id INTEGER, sort_order INTEGER, dim_key INTEGER, val1 INTEGER, val2 INTEGER, PRIMARY KEY(character_id,sort_order));
        CREATE TABLE IF NOT EXISTS character_dungeon_permissions(character_id INTEGER, sort_order INTEGER, dungeon_id INTEGER, clear_state INTEGER, PRIMARY KEY(character_id,sort_order));
        CREATE TABLE IF NOT EXISTS account_dungeon_permissions(account_id INTEGER NOT NULL, dungeon_id INTEGER NOT NULL, clear_state INTEGER NOT NULL, PRIMARY KEY(account_id,dungeon_id));
        CREATE TABLE IF NOT EXISTS character_expert_job ( character_id INTEGER PRIMARY KEY, disjoint_machine_endurance INTEGER NOT NULL DEFAULT 0, disjoint_machine_grade INTEGER NOT NULL DEFAULT 0, enchanter_endurance INTEGER NOT NULL DEFAULT 0, expert_job_exp INTEGER NOT NULL DEFAULT 0, expert_job_type INTEGER NOT NULL DEFAULT 0, giveup_count INTEGER NOT NULL DEFAULT 0 );
        CREATE TABLE IF NOT EXISTS character_expert_job_recipes(character_id INTEGER, recipe_id INTEGER, PRIMARY KEY(character_id,recipe_id));
        CREATE TABLE IF NOT EXISTS character_growth_weapon_stages(character_id INTEGER, sort_order INTEGER, stage_id INTEGER, PRIMARY KEY(character_id,sort_order));
        CREATE TABLE IF NOT EXISTS character_hotkey_slots(character_id INTEGER, slot_index INTEGER, hotkey_value INTEGER, PRIMARY KEY(character_id,slot_index));
        CREATE TABLE IF NOT EXISTS character_invisible_flags ( character_id INTEGER, slot_index INTEGER, flag_value INTEGER, PRIMARY KEY(character_id,slot_index) );
        CREATE TABLE IF NOT EXISTS character_item_locks ( character_id INTEGER NOT NULL, equipment_lock_id INTEGER NOT NULL, inventory_list_type INTEGER NOT NULL, slot INTEGER NOT NULL, state INTEGER NOT NULL, remaining_seconds INTEGER, PRIMARY KEY (character_id, equipment_lock_id) );
        CREATE TABLE IF NOT EXISTS character_knight_shield_deck(character_id INTEGER, slot_index INTEGER, shield_item_id INTEGER, PRIMARY KEY(character_id,slot_index));
        CREATE TABLE IF NOT EXISTS character_mercenary_support(owner_character_id INTEGER NOT NULL,slot INTEGER NOT NULL,support_character_id INTEGER NOT NULL,skill_id INTEGER NOT NULL,striker_skill_id INTEGER NOT NULL DEFAULT 0,updated_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,PRIMARY KEY(owner_character_id,slot));
        CREATE TABLE IF NOT EXISTS character_pvp_record ( character_id INTEGER PRIMARY KEY, grade INTEGER NOT NULL DEFAULT 0, rating_grade INTEGER NOT NULL DEFAULT 0, grade_experience INTEGER CHECK (grade_experience >= 0), win INTEGER NOT NULL DEFAULT 0 CHECK (win >= 0), lose INTEGER NOT NULL DEFAULT 0 CHECK (lose >= 0), draw INTEGER NOT NULL DEFAULT 0 CHECK (draw >= 0), win_streak INTEGER NOT NULL DEFAULT 0 CHECK (win_streak >= 0), peak_win_streak INTEGER NOT NULL DEFAULT 0 CHECK (peak_win_streak >= win_streak), FOREIGN KEY (character_id) REFERENCES characters(character_id) ON DELETE CASCADE );
        CREATE TABLE IF NOT EXISTS character_pvp_skill_state ( character_id INTEGER PRIMARY KEY, skills_initialized INTEGER NOT NULL DEFAULT 0, active_skill_build INTEGER NOT NULL DEFAULT 0 CHECK (active_skill_build IN (0, 1)), FOREIGN KEY (character_id) REFERENCES characters(character_id) ON DELETE CASCADE );
        CREATE TABLE IF NOT EXISTS character_pvp_legacy ( character_id INTEGER PRIMARY KEY, rank_point INTEGER NOT NULL, stat_a INTEGER NOT NULL, win_streak INTEGER NOT NULL, lose_streak INTEGER NOT NULL );
        CREATE TABLE IF NOT EXISTS pvp_matches ( match_id TEXT PRIMARY KEY, room_id INTEGER NOT NULL, listener_port INTEGER NOT NULL, channel_env INTEGER, battle_mode INTEGER NOT NULL, outcome_kind INTEGER NOT NULL CHECK (outcome_kind IN (0, 1, 2)), winner INTEGER, records_result INTEGER NOT NULL CHECK (records_result IN (0, 1)), game_day TEXT NOT NULL, completed_at INTEGER NOT NULL, CHECK (outcome_kind <> 2 OR records_result = 0) );
        CREATE TABLE IF NOT EXISTS pvp_match_results ( match_id TEXT NOT NULL REFERENCES pvp_matches(match_id), character_id INTEGER NOT NULL, seat INTEGER NOT NULL, team INTEGER NOT NULL, outcome INTEGER NOT NULL CHECK (outcome IN (0, 1, 2)), kills INTEGER NOT NULL CHECK (kills >= 0), deaths INTEGER NOT NULL CHECK (deaths >= 0), fled INTEGER NOT NULL CHECK (fled IN (0, 1)), counts_toward_daily INTEGER NOT NULL CHECK (counts_toward_daily IN (0, 1)), previous_grade INTEGER NOT NULL, grade INTEGER NOT NULL, experience_change INTEGER NOT NULL, experience INTEGER NOT NULL CHECK (experience >= 0), win_streak INTEGER NOT NULL CHECK (win_streak >= 0), PRIMARY KEY (match_id, character_id), CHECK (fled = 0 OR outcome = 1) );
        CREATE TABLE IF NOT EXISTS character_pvp_missions(character_id INTEGER, sort_order INTEGER, mission_id INTEGER, progress_value INTEGER, PRIMARY KEY(character_id,sort_order));
        CREATE TABLE IF NOT EXISTS character_skill_builds(character_id INTEGER NOT NULL,build_id INTEGER NOT NULL CHECK(build_id >= 0),unlocked INTEGER NOT NULL CHECK(unlocked IN (0,1)),PRIMARY KEY(character_id,build_id),FOREIGN KEY(character_id) REFERENCES characters(character_id) ON DELETE CASCADE);
        CREATE TABLE IF NOT EXISTS character_skills ( character_id INTEGER NOT NULL, mode TEXT NOT NULL CHECK (mode IN ('pve', 'pvp')), page_index INTEGER NOT NULL, slot INTEGER NOT NULL, skill_id INTEGER NOT NULL, level INTEGER NOT NULL, extra_values BLOB, PRIMARY KEY (character_id, mode, page_index, slot), UNIQUE (character_id, mode, page_index, skill_id), CHECK (mode <> 'pvp' OR page_index BETWEEN 0 AND 1), FOREIGN KEY (character_id) REFERENCES characters(character_id) ON DELETE CASCADE );
        CREATE TABLE IF NOT EXISTS character_quest_notify_selections(character_id INTEGER, slot_index INTEGER, quest_id INTEGER, PRIMARY KEY(character_id,slot_index));
        CREATE TABLE IF NOT EXISTS character_settings ( character_id INTEGER PRIMARY KEY, character_option_blob BLOB, user_state_bits INTEGER NOT NULL DEFAULT 3 );
        CREATE TABLE IF NOT EXISTS character_stats ( auction_gold_limit INTEGER NOT NULL DEFAULT 0, carried_gold INTEGER NOT NULL DEFAULT 0, character_id INTEGER PRIMARY KEY, current_hp_mp_percent INTEGER NOT NULL DEFAULT 0, equip_list_trailing INTEGER NOT NULL DEFAULT 0, equipped_creature_level INTEGER NOT NULL DEFAULT 0, flag_byte INTEGER NOT NULL DEFAULT 0, gold_carry_limit INTEGER NOT NULL DEFAULT 0, progress1 INTEGER NOT NULL DEFAULT 0, progress2 INTEGER NOT NULL DEFAULT 0, quest_shop_count INTEGER NOT NULL DEFAULT 0, server_timestamp INTEGER NOT NULL DEFAULT 0, stat_attack_speed INTEGER NOT NULL DEFAULT 0, stat_cast_speed INTEGER NOT NULL DEFAULT 0, stat_dark_resistance INTEGER NOT NULL DEFAULT 0, stat_fire_resistance INTEGER NOT NULL DEFAULT 0, stat_hit_recovery INTEGER NOT NULL DEFAULT 0, stat_hp_max INTEGER NOT NULL DEFAULT 0, stat_hp_regen_speed INTEGER NOT NULL DEFAULT 0, stat_inventory_limit INTEGER NOT NULL DEFAULT 0, stat_jump_power INTEGER NOT NULL DEFAULT 0, stat_light_resistance INTEGER NOT NULL DEFAULT 0, stat_magical_attack INTEGER NOT NULL DEFAULT 0, stat_magical_defense INTEGER NOT NULL DEFAULT 0, stat_move_speed INTEGER NOT NULL DEFAULT 0, stat_mp_max INTEGER NOT NULL DEFAULT 0, stat_mp_regen_speed INTEGER NOT NULL DEFAULT 0, stat_physical_attack INTEGER NOT NULL DEFAULT 0, stat_physical_defense INTEGER NOT NULL DEFAULT 0, stat_water_resistance INTEGER NOT NULL DEFAULT 0, stat_weight INTEGER NOT NULL DEFAULT 0 );
        CREATE TABLE IF NOT EXISTS characters ( account_id INTEGER NOT NULL, area_id INTEGER NOT NULL DEFAULT 0, area_state INTEGER NOT NULL DEFAULT 3, aura_skin_slot INTEGER NOT NULL DEFAULT 0, bonus_sp INTEGER NOT NULL DEFAULT 0, bonus_tp INTEGER NOT NULL DEFAULT 0, character_id INTEGER PRIMARY KEY, clone_title_item_id INTEGER NOT NULL DEFAULT 0, created_at INTEGER NOT NULL DEFAULT 0, delete_flag INTEGER NOT NULL DEFAULT 0, direction INTEGER NOT NULL DEFAULT 5, ex_equip_slot_stat INTEGER NOT NULL DEFAULT 0, exp INTEGER NOT NULL DEFAULT 0, grow_type INTEGER NOT NULL DEFAULT 0, guild_level INTEGER NOT NULL DEFAULT 0, guild_power_war INTEGER NOT NULL DEFAULT 0, job INTEGER NOT NULL DEFAULT 0, level INTEGER NOT NULL DEFAULT 1, name TEXT NOT NULL, name_bytes BLOB, name_tag_expire_time INTEGER NOT NULL DEFAULT 0, name_tag_item_id INTEGER NOT NULL DEFAULT 0, pos_x INTEGER NOT NULL DEFAULT 0, pos_y INTEGER NOT NULL DEFAULT 0, slot_index INTEGER NOT NULL DEFAULT 0, town_id INTEGER NOT NULL DEFAULT 0, user_state INTEGER NOT NULL DEFAULT 0, tutorial_completed INTEGER NOT NULL DEFAULT 0, last_inn_town_id INTEGER NOT NULL DEFAULT 0, active_skill_build INTEGER, paid_career_changes INTEGER NOT NULL DEFAULT 0 CHECK(paid_career_changes BETWEEN 0 AND 2147483647), highest_level INTEGER NOT NULL DEFAULT 1 CHECK(highest_level >= 1) );
        CREATE TABLE IF NOT EXISTS dungeon_persistent_effect_outbox( source_event_id TEXT NOT NULL, effect_kind TEXT NOT NULL, effect_scope INTEGER NOT NULL, scope_target INTEGER NOT NULL, character_id INTEGER NOT NULL, account_id INTEGER NOT NULL, payload_version INTEGER NOT NULL DEFAULT 1, payload_json TEXT NOT NULL DEFAULT '{}', state INTEGER NOT NULL DEFAULT 0, lease_id TEXT, lease_owner TEXT, lease_expires_at INTEGER NOT NULL DEFAULT 0, attempt_count INTEGER NOT NULL DEFAULT 0, last_error TEXT NOT NULL DEFAULT '', result_version INTEGER, result_json TEXT, created_at INTEGER NOT NULL DEFAULT 0, updated_at INTEGER NOT NULL DEFAULT 0, committed_at INTEGER, PRIMARY KEY(source_event_id,effect_kind,effect_scope,scope_target));
        CREATE TABLE IF NOT EXISTS mailbox_attachments( attachment_id INTEGER PRIMARY KEY AUTOINCREMENT, message_id INTEGER NOT NULL, ordinal INTEGER NOT NULL DEFAULT 0, item_type INTEGER NOT NULL DEFAULT 0, source_list_type INTEGER NOT NULL DEFAULT 0, source_slot_index INTEGER NOT NULL DEFAULT 0, source_item_uid INTEGER NOT NULL DEFAULT 0, item_template_id INTEGER NOT NULL, item_kind TEXT NOT NULL DEFAULT 'unknown', item_count INTEGER NOT NULL DEFAULT 1, instance_value INTEGER NOT NULL DEFAULT 0, durability INTEGER NOT NULL DEFAULT 0, seal_flag INTEGER NOT NULL DEFAULT 0, option_value INTEGER NOT NULL DEFAULT 0, expire_time INTEGER NOT NULL DEFAULT 0, marker_16 INTEGER NOT NULL DEFAULT -1, pet_serial_or_handle INTEGER NOT NULL DEFAULT 0, item_core BLOB, detail_json TEXT NOT NULL DEFAULT '', asset_kind TEXT NOT NULL DEFAULT 'legacy', claimed_flag INTEGER NOT NULL DEFAULT 0, gold_amount INTEGER NOT NULL DEFAULT 0);
        CREATE TABLE IF NOT EXISTS mailbox_messages( message_id INTEGER PRIMARY KEY AUTOINCREMENT, sender_character_id INTEGER NOT NULL DEFAULT 0, sender_name TEXT NOT NULL DEFAULT '', receiver_character_id INTEGER NOT NULL, title TEXT NOT NULL DEFAULT '', body TEXT NOT NULL DEFAULT '', mail_type INTEGER NOT NULL DEFAULT 0, source_protocol INTEGER NOT NULL DEFAULT 0, created_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP, unlimited_flag INTEGER NOT NULL DEFAULT 0, expire_at TEXT NOT NULL DEFAULT '9999-12-31 23:59:59', deleted_by_sender INTEGER NOT NULL DEFAULT 0, delivery_key TEXT NOT NULL DEFAULT '');
        CREATE TABLE IF NOT EXISTS mailbox_recipients( recipient_id INTEGER PRIMARY KEY AUTOINCREMENT, message_id INTEGER NOT NULL, character_id INTEGER NOT NULL, folder INTEGER NOT NULL DEFAULT 0, read_flag INTEGER NOT NULL DEFAULT 0, saved_flag INTEGER NOT NULL DEFAULT 0, deleted_flag INTEGER NOT NULL DEFAULT 0, created_at TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP, UNIQUE(message_id,character_id,folder));
        """;

    private const string IndexDeclarations = """
        CREATE UNIQUE INDEX IF NOT EXISTS ux_marriage_proposal_character ON marriage_proposal_participants(character_id) WHERE active=1;
        CREATE INDEX IF NOT EXISTS ix_domain_delivery_due ON domain_event_deliveries(subscriber_id,state,next_attempt_at,event_id);
        CREATE INDEX IF NOT EXISTS ix_domain_delivery_coalescing ON domain_event_deliveries(subscriber_id,coalescing_key,state,event_id);
        CREATE INDEX IF NOT EXISTS ix_domain_event_batch ON domain_events(batch_id,event_id);
        CREATE INDEX IF NOT EXISTS ix_gm_audit_time ON gm_audit(occurred_at DESC,operation_id DESC);
        CREATE INDEX IF NOT EXISTS ix_gm_mail_operations_time ON gm_mail_operations(administrator_id,committed_at DESC,request_id DESC);
        CREATE INDEX IF NOT EXISTS ix_gm_cera_operations_time ON gm_cera_operations(administrator_id,committed_at DESC,request_id DESC);
        CREATE INDEX IF NOT EXISTS ix_gm_sessions_expiry ON gm_sessions(expires_at);
        CREATE INDEX IF NOT EXISTS ix_player_portal_sessions_account ON player_portal_sessions(account_id);
        CREATE INDEX IF NOT EXISTS ix_player_portal_sessions_expiry ON player_portal_sessions(expires_at);
        CREATE INDEX IF NOT EXISTS ix_player_portal_operations_usage ON player_portal_operations(account_id,kind,period_day);
        CREATE INDEX IF NOT EXISTS ix_player_portal_operations_time ON player_portal_operations(account_id,committed_at DESC,request_id DESC);
        CREATE INDEX IF NOT EXISTS ix_pvp_match_results_character ON pvp_match_results(character_id);
        CREATE INDEX IF NOT EXISTS idx_item_slots_core ON item_slots(core_uid);
        CREATE INDEX IF NOT EXISTS idx_characters_account ON characters(account_id, delete_flag, slot_index);
        CREATE UNIQUE INDEX IF NOT EXISTS idx_mailbox_pending_equipment_uid ON mailbox_attachments(source_item_uid) WHERE asset_kind='equipment' AND claimed_flag=0 AND source_item_uid>0;
        """;

}
