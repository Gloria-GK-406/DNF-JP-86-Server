using Dfo.Server.Persistence.Schema;
using Microsoft.Data.Sqlite;

namespace DbMigrate.Tests;

public sealed class CareerChangeMigrationTests
{
    [Fact]
    public void Version_51_initializes_career_facts_and_preserves_existing_growth_and_favor()
    {
        var path = Unversioned.NewPath("career-change-v51");
        try
        {
            _ = Unversioned.Open(path);
            using (var connection = new SqliteConnection($"Data Source={path}"))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = """
                    ALTER TABLE characters DROP COLUMN paid_career_changes;
                    ALTER TABLE characters DROP COLUMN highest_level;
                    PRAGMA user_version = 51;
                    INSERT INTO accounts(account_id, m_id) VALUES (1, 'career-migration');
                    INSERT INTO characters(character_id, account_id, name, job, grow_type, level, exp, slot_index)
                        VALUES (1, 1, 'original', 0, 17, 55, 1000, 0);
                    INSERT INTO character_npc_favor(character_id,npc_id,points,gifts_used,period_start_utc_ticks)
                        VALUES (1, 2, 200, 3, 638000000000000000);
                    """;
                command.ExecuteNonQuery();
            }

            var result = Migrator.Migrate(path, backup: false);
            Assert.Equal((51L, (long)CharacterDatabaseSchema.Version), (result.From, result.To));
            using var migrated = new SqliteConnection($"Data Source={path}");
            migrated.Open();
            using var read = migrated.CreateCommand();
            read.CommandText = "SELECT level,exp,grow_type,paid_career_changes,highest_level FROM characters WHERE character_id=1";
            using (var row = read.ExecuteReader())
            {
                Assert.True(row.Read());
                Assert.Equal((55, 1000, 17, 0, 55),
                    (row.GetInt32(0), row.GetInt32(1), row.GetInt32(2), row.GetInt32(3), row.GetInt32(4)));
            }
            read.CommandText = "SELECT points,gifts_used,period_start_utc_ticks FROM character_npc_favor WHERE character_id=1 AND npc_id=2";
            using var favor = read.ExecuteReader();
            Assert.True(favor.Read());
            Assert.Equal((200, 3, 638000000000000000L), (favor.GetInt32(0), favor.GetInt32(1), favor.GetInt64(2)));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }
}
