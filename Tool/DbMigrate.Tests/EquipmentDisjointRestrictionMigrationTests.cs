using Dfo.Server.Persistence.Schema;
using Microsoft.Data.Sqlite;

namespace DbMigrate.Tests;

public sealed class EquipmentDisjointRestrictionMigrationTests
{
    [Fact]
    public void Existing_equipment_preserves_identity_and_defaults_to_unrestricted()
    {
        var path = Unversioned.NewPath("equipment-disjoint-restriction");
        try
        {
            _ = Unversioned.Open(path);
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                ALTER TABLE items DROP COLUMN disjoint_prohibited;
                INSERT INTO items(item_uid,item_core) VALUES(538,zeroblob(82));
                PRAGMA user_version=102;
                """;
            command.ExecuteNonQuery();

            var migrated = Migrator.Migrate(path, backup: false);
            Assert.Equal((102L, (long)CharacterDatabaseSchema.Version), (migrated.From, migrated.To));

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
