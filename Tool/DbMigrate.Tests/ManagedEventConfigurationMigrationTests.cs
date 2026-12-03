using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace DbMigrate.Tests;

public sealed class ManagedEventConfigurationMigrationTests
{
    [Fact]
    public void Version_sixty_two_replaces_only_activity_configuration_and_clears_applied_state()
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
                DROP TABLE event_configuration;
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
                PRAGMA user_version=62;
                """;
            seed.ExecuteNonQuery();

            var refusal = Assert.Throws<InvalidOperationException>(() => Unversioned.Open(path));
            Assert.Contains("schema version 62 and this server needs 63", refusal.Message);
            var unaffected = UnaffectedRows(connection);

            var result = Migrator.Migrate(path);
            backup = result.Backup;
            Assert.Equal((62L, 63L), (result.From, result.To));
            Assert.True(File.Exists(backup));
            Assert.Equal(63L, Rows(connection, "PRAGMA user_version").Single()[0]);
            Assert.Empty(Rows(connection, "SELECT * FROM event_configuration"));
            Assert.Empty(Rows(connection, "SELECT * FROM event_activation_state"));
            Assert.Equal(new[] { "event_id", "revision", "input", "parameters", "state" },
                Rows(connection, "PRAGMA table_info(event_configuration)").Select(column => column[1]));
            Assert.Equal(new[] { "event_id", "active", "configuration_revision", "applied_at" },
                Rows(connection, "PRAGMA table_info(event_activation_state)").Select(column => column[1]));
            Assert.Equal(unaffected, UnaffectedRows(connection));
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

    private static string[] UnaffectedRows(SqliteConnection connection)
    {
        var schema = Rows(connection, """
            SELECT type,name,tbl_name,sql FROM sqlite_schema
            WHERE tbl_name NOT IN ('event_configuration','event_activation_state')
            ORDER BY type,name
            """);
        var snapshot = schema.Select(row => JsonSerializer.Serialize(row)).ToList();
        foreach (var table in schema.Where(row => (string)row[0]! == "table"))
        {
            var name = (string)table[1]!;
            var quoted = "\"" + name.Replace("\"", "\"\"") + "\"";
            snapshot.Add(JsonSerializer.Serialize(Rows(connection, $"SELECT * FROM {quoted}")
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
