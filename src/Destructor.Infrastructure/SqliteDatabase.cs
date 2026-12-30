using Destructor.Application;
using Microsoft.Data.Sqlite;

namespace Destructor.Infrastructure;

public sealed class SqliteDatabase(string file)
{
    private readonly string connectionString = new SqliteConnectionStringBuilder
    {
        DataSource = Path.GetFullPath(file),
        Mode = SqliteOpenMode.ReadWriteCreate,
        Pooling = false,
        DefaultTimeout = 5,
        ForeignKeys = true
    }.ToString();

    internal SqliteConnection Open()
    {
        var connection = new SqliteConnection(connectionString);
        try
        {
            connection.Open();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    internal T InTransaction<T>(bool write, Func<SqliteCommand, T> operation)
    {
        try
        {
            using var connection = Open();
            using var transaction = connection.BeginTransaction(deferred: !write);
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            var result = operation(command);
            transaction.Commit();
            return result;
        }
        catch (SqliteException error) when (error.SqliteErrorCode is 5 or 6)
        {
            throw new StorageBusyException(error);
        }
    }

    public void Initialize()
    {
        var fileName = new SqliteConnectionStringBuilder(connectionString).DataSource;
        Directory.CreateDirectory(Path.GetDirectoryName(fileName)!);
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA journal_mode = WAL;";
        command.ExecuteNonQuery();

        using var transaction = connection.BeginTransaction(deferred: false);
        command.Transaction = transaction;
        command.CommandText = "PRAGMA user_version;";
        var version = (long)command.ExecuteScalar()!;
        if (version > Migrations.Length)
            throw new InvalidOperationException("Для этой базы данных требуется более новая версия сервера.");

        for (; version < Migrations.Length; version++)
        {
            command.CommandText = Migrations[version];
            command.ExecuteNonQuery();
            command.CommandText = $"PRAGMA user_version = {version + 1};";
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    private static readonly string[] Migrations =
    [
        """
        CREATE TABLE board (
            id INTEGER PRIMARY KEY CHECK (id = 1),
            revision INTEGER NOT NULL CHECK (revision >= 0)
        ) STRICT;
        INSERT INTO board (id, revision) VALUES (1, 0);

        CREATE TABLE tasks (
            id TEXT PRIMARY KEY,
            title TEXT NOT NULL,
            notes TEXT,
            list TEXT NOT NULL CHECK (list IN ('Required', 'Pile')),
            position INTEGER CHECK (position <> 0),
            created_at TEXT NOT NULL,
            updated_at TEXT NOT NULL,
            completed_at TEXT,
            CHECK ((position IS NULL) = (completed_at IS NOT NULL)),
            UNIQUE (list, position)
        ) STRICT;
        CREATE INDEX completed_order ON tasks (completed_at DESC, id DESC)
            WHERE completed_at IS NOT NULL;
        """,
        """
        CREATE TABLE device_sessions (
            id TEXT PRIMARY KEY,
            token_hash BLOB UNIQUE NOT NULL,
            client_id TEXT NOT NULL,
            user_id TEXT NOT NULL,
            device TEXT NOT NULL CHECK (device IN ('Windows', 'Android')),
            created_at INTEGER NOT NULL,
            expires_at INTEGER NOT NULL CHECK (expires_at > created_at)
        ) STRICT;
        CREATE INDEX session_expiry ON device_sessions (expires_at);
        """,
        """
        ALTER TABLE tasks ADD COLUMN icon TEXT NOT NULL DEFAULT 'None';
        """
    ];
}
