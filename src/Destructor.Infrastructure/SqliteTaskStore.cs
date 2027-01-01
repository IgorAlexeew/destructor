using System.Globalization;
using Destructor.Application;
using Destructor.Application.Access;
using Destructor.Domain;
using Microsoft.Data.Sqlite;

namespace Destructor.Infrastructure;

public sealed class SqliteTaskStore(SqliteDatabase database, ExternalAccount account) : ITaskStore
{
    private const string SelectTask = """
        SELECT id, title, notes, list, position, created_at, updated_at, completed_at,
            CASE WHEN icon = 'None' THEN COALESCE((SELECT name FROM task_icons WHERE task_id = tasks.id), icon)
                 ELSE icon END
        FROM tasks
        WHERE board_id = $board
        """;

    public TaskPage ReadPage(TaskQuery query) => database.InTransaction(write: false, command =>
    {
        var (board, revision, sizes) = ReadBoard(command);
        if (board is null)
            return new TaskPage(0, sizes, 0, []);

        BindBoard(command, board.Value);
        command.CommandText = "SELECT COUNT(*) FROM tasks WHERE board_id = $board AND completed_at IS NOT NULL;";
        var completed = checked((int)(long)command.ExecuteScalar()!);

        if (query.View == TaskView.Completed)
        {
            command.CommandText = SelectTask +
                " AND completed_at IS NOT NULL ORDER BY completed_at DESC, id DESC";
        }
        else
        {
            command.CommandText = SelectTask +
                " AND list = $list AND position IS NOT NULL ORDER BY position";
            command.Parameters.AddWithValue("$list", query.View == TaskView.Required
                ? nameof(TaskList.Required) : nameof(TaskList.Pile));
        }

        command.CommandText += " LIMIT $limit OFFSET $offset;";
        command.Parameters.AddWithValue("$limit", query.Limit);
        command.Parameters.AddWithValue("$offset", query.Offset);

        var items = new List<TaskItem>(query.Limit);
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
                items.Add(ReadTask(reader));
        }
        return new TaskPage(revision, sizes, completed, items);
    });

    public TaskSnapshot ReadSnapshot(Guid? id) => database.InTransaction(write: false, command =>
    {
        var (board, revision, sizes) = ReadBoard(command);
        TaskItem? item = null;
        if (board.HasValue && id.HasValue)
        {
            BindBoard(command, board.Value);
            command.CommandText = SelectTask + " AND id = $id;";
            command.Parameters.AddWithValue("$id", id.Value.ToString("D"));
            using var reader = command.ExecuteReader();
            if (reader.Read())
                item = ReadTask(reader);
        }
        return new TaskSnapshot(revision, sizes, item);
    });

    public long Commit(long expectedRevision, TaskItem? previous, TaskItem? current) => database.InTransaction(write: true, command =>
    {
        var revision = previous == current ? expectedRevision : checked(expectedRevision + 1);
        BindAccount(command);
        if (expectedRevision == 0)
        {
            command.CommandText = """
                INSERT INTO boards (client_id, user_id, revision) VALUES ($client, $user, 0)
                ON CONFLICT (client_id, user_id) DO NOTHING;
                """;
            command.ExecuteNonQuery();
        }

        command.CommandText = """
            UPDATE boards SET revision = $next
            WHERE client_id = $client AND user_id = $user AND revision = $expected
            RETURNING id;
            """;
        command.Parameters.AddWithValue("$expected", expectedRevision);
        command.Parameters.AddWithValue("$next", revision);
        if (command.ExecuteScalar() is not long board)
            throw new RevisionConflictException();

        if (previous != current)
        {
            var shifts = PositionShift.ForChange(previous, current).ToArray();
            // SQLite checks uniqueness after each row. Temporarily reserve the
            // affected positions in the negative range inside this transaction.
            foreach (var shift in shifts)
                StageShift(command, board, shift);

            WriteTask(command, board, previous, current);

            foreach (var shift in shifts)
                FinishShift(command, board, shift);
        }

        return revision;
    });

    private void BindAccount(SqliteCommand command)
    {
        command.Parameters.AddWithValue("$client", account.ClientId);
        command.Parameters.AddWithValue("$user", account.UserId);
    }

    private static void BindBoard(SqliteCommand command, long board)
    {
        command.Parameters.Clear();
        command.Parameters.AddWithValue("$board", board);
    }

    private (long? Board, long Revision, ListSizes Sizes) ReadBoard(SqliteCommand command)
    {
        BindAccount(command);
        command.CommandText = """
            SELECT b.id, b.revision,
                (SELECT COUNT(*) FROM tasks WHERE board_id = b.id AND list = 'Required' AND position IS NOT NULL),
                (SELECT COUNT(*) FROM tasks WHERE board_id = b.id AND list = 'Pile' AND position IS NOT NULL)
            FROM boards b WHERE b.client_id = $client AND b.user_id = $user;
            """;
        using var reader = command.ExecuteReader();
        if (!reader.Read())
            return (null, 0, new ListSizes(0, 0));

        return (reader.GetInt64(0), reader.GetInt64(1), new ListSizes(reader.GetInt32(2), reader.GetInt32(3)));
    }

    private static TaskItem ReadTask(SqliteDataReader row) => TaskItem.Restore(
        Guid.Parse(row.GetString(0)),
        new TaskText(row.GetString(1), row.IsDBNull(2) ? null : row.GetString(2)),
        Enum.Parse<TaskList>(row.GetString(3)),
        row.IsDBNull(4) ? null : row.GetInt32(4),
        ReadTime(row, 5), ReadTime(row, 6), row.IsDBNull(7) ? null : ReadTime(row, 7),
        Enum.Parse<TaskIcon>(row.GetString(8)));

    private static DateTimeOffset ReadTime(SqliteDataReader row, int column) =>
        DateTimeOffset.ParseExact(row.GetString(column), "O", CultureInfo.InvariantCulture);

    private static string WriteTime(DateTimeOffset time) =>
        time.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

    private static void StageShift(SqliteCommand command, long board, PositionShift shift)
    {
        BindBoard(command, board);
        command.CommandText = """
            UPDATE tasks SET position = -position
            WHERE board_id = $board AND list = $list AND position BETWEEN $first AND $last;
            """;
        command.Parameters.AddWithValue("$list", shift.List.ToString());
        command.Parameters.AddWithValue("$first", shift.First);
        command.Parameters.AddWithValue("$last", shift.Last);
        command.ExecuteNonQuery();
    }

    private static void FinishShift(SqliteCommand command, long board, PositionShift shift)
    {
        BindBoard(command, board);
        command.CommandText = """
            UPDATE tasks SET position = -position + $delta
            WHERE board_id = $board AND list = $list AND position < 0;
            """;
        command.Parameters.AddWithValue("$list", shift.List.ToString());
        command.Parameters.AddWithValue("$delta", shift.Delta);
        command.ExecuteNonQuery();
    }

    private static void WriteTask(SqliteCommand command, long board, TaskItem? previous, TaskItem? current)
    {
        BindBoard(command, board);
        command.Parameters.AddWithValue("$id", (current ?? previous!).Id.ToString("D"));
        if (current is null)
        {
            command.CommandText = "DELETE FROM tasks WHERE board_id = $board AND id = $id;";
        }
        else
        {
            command.CommandText = previous is null
                ? """
                  INSERT INTO tasks (id, board_id, title, notes, list, position, created_at, updated_at, completed_at, icon)
                  VALUES ($id, $board, $title, $notes, $list, $position, $created, $updated, $completed, $icon);
                  """
                : """
                  UPDATE tasks SET title = $title, notes = $notes, list = $list, position = $position,
                      updated_at = $updated, completed_at = $completed, icon = $icon
                  WHERE board_id = $board AND id = $id;
                  """;
            if (previous is null)
                command.Parameters.AddWithValue("$created", WriteTime(current.CreatedAt));
            command.Parameters.AddWithValue("$title", current.Text.Title);
            // A rollback shows an ordinary completion circle for icons beyond the original palette.
            var fallback = IsExtended(current.Icon) ? TaskIcon.None : current.Icon;
            command.Parameters.AddWithValue("$icon", fallback.ToString());
            command.Parameters.AddWithValue("$notes", (object?)current.Text.Notes ?? DBNull.Value);
            command.Parameters.AddWithValue("$list", current.List.ToString());
            command.Parameters.AddWithValue("$position", (object?)current.Position ?? DBNull.Value);
            command.Parameters.AddWithValue("$updated", WriteTime(current.UpdatedAt));
            command.Parameters.AddWithValue("$completed", current.CompletedAt is { } time
                ? WriteTime(time) : DBNull.Value);
        }

        if (command.ExecuteNonQuery() != 1)
            throw new InvalidOperationException("Не удалось сохранить изменение задачи.");

        if (current != null && previous?.Icon != current.Icon)
            WriteExtendedIcon(command, current);
    }

    private static bool IsExtended(TaskIcon icon) => icon > TaskIcon.Sail;

    private static void WriteExtendedIcon(SqliteCommand command, TaskItem item)
    {
        command.Parameters.Clear();
        command.Parameters.AddWithValue("$id", item.Id.ToString("D"));
        if (IsExtended(item.Icon))
        {
            command.CommandText = """
                INSERT INTO task_icons(task_id, name) VALUES($id, $name)
                ON CONFLICT(task_id) DO UPDATE SET name = excluded.name;
                """;
            command.Parameters.AddWithValue("$name", item.Icon.ToString());
        }
        else command.CommandText = "DELETE FROM task_icons WHERE task_id = $id;";
        command.ExecuteNonQuery();
    }
}
