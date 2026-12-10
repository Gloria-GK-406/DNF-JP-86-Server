using Dfo.Server.Persistence.Schema;
using Microsoft.Data.Sqlite;

namespace DbMigrate.Tests;

public sealed class EquipmentDisjointRestrictionMigrationTests
{
    [Theory]
    [InlineData(101)]
    [InlineData(102)]
    public void Existing_equipment_preserves_identity_and_defaults_to_unrestricted(int version)
    {
        var path = Unversioned.NewPath("equipment-disjoint-restriction");
        try
        {
            _ = Unversioned.Open(path);
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = $"""
                ALTER TABLE items DROP COLUMN disjoint_prohibited;
                INSERT INTO items(item_uid,item_core) VALUES(538,zeroblob(82));
                PRAGMA user_version={version};
                """;
            command.ExecuteNonQuery();
            if (version == 101)
            {
                command.CommandText = "DROP TABLE account_daily_counters";
                command.ExecuteNonQuery();
            }

            var migrated = Migrator.Migrate(path, backup: false);
            Assert.Equal(((long)version, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));

            command.CommandText = "SELECT COUNT(*) FROM account_daily_counters";
            Assert.Equal(0L, command.ExecuteScalar());
            command.CommandText = "SELECT disjoint_prohibited FROM items WHERE item_uid=538 AND item_core=zeroblob(82)";
            Assert.Equal(0L, command.ExecuteScalar());
            command.CommandText = "UPDATE items SET disjoint_prohibited=2 WHERE item_uid=538";
            Assert.Throws<SqliteException>(() => command.ExecuteNonQuery());
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }
}
