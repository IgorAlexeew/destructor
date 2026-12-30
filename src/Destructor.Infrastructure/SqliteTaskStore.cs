using System.Globalization;
using Destructor.Application;
using Destructor.Domain;
using Microsoft.Data.Sqlite;

namespace Destructor.Infrastructure;

public sealed class SqliteTaskStore(SqliteDatabase database) : ITaskStore
{
    private const string SelectTask = """
        SELECT id, title, notes, list, position, created_at, updated_at, completed_at, icon FROM tasks
        """;

    public TaskPage ReadPage(TaskQuery query) => database.InTransaction(write: false, command =>
    {
        var (revision, sizes) = ReadBoard(command);
        command.CommandText = "SELECT COUNT(*) FROM tasks WHERE completed_at IS NOT NULL;";
        var completed = checked((int)(long)command.ExecuteScalar()!);

        if (query.View == TaskView.Completed)
        {
            command.CommandText = SelectTask +
                " WHERE completed_at IS NOT NULL ORDER BY completed_at DESC, id DESC";
        }
        else
        {
            command.CommandText = SelectTask +
                " WHERE list = $list AND position IS NOT NULL ORDER BY position";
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
        var (revision, sizes) = ReadBoard(command);
        TaskItem? item = null;
        if (id.HasValue)
        {
            command.CommandText = SelectTask + " WHERE id = $id;";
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
        command.CommandText = "UPDATE board SET revision = $next WHERE id = 1 AND revision = $expected;";
        command.Parameters.AddWithValue("$expected", expectedRevision);
        command.Parameters.AddWithValue("$next", revision);
        if (command.ExecuteNonQuery() != 1)
            throw new RevisionConflictException();

        if (previous != current)
        {
            var shifts = PositionShift.ForChange(previous, current).ToArray();
            // SQLite checks uniqueness after each row. Temporarily reserve the
            // affected positions in the negative range inside this transaction.
            foreach (var shift in shifts)
                StageShift(command, shift);

            WriteTask(command, previous, current);

            foreach (var shift in shifts)
                FinishShift(command, shift);
        }

        return revision;
    });

    private static (long Revision, ListSizes Sizes) ReadBoard(SqliteCommand command)
    {
        command.CommandText = """
            SELECT revision,
                (SELECT COUNT(*) FROM tasks WHERE list = 'Required' AND position IS NOT NULL),
                (SELECT COUNT(*) FROM tasks WHERE list = 'Pile' AND position IS NOT NULL)
            FROM board WHERE id = 1;
            """;
        using var reader = command.ExecuteReader();
        if (!reader.Read())
            throw new InvalidOperationException("Не найдена версия списка задач.");

        return (reader.GetInt64(0), new ListSizes(reader.GetInt32(1), reader.GetInt32(2)));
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

    private static void StageShift(SqliteCommand command, PositionShift shift)
    {
        command.Parameters.Clear();
        command.CommandText = """
            UPDATE tasks SET position = -position
            WHERE list = $list AND position BETWEEN $first AND $last;
            """;
        command.Parameters.AddWithValue("$list", shift.List.ToString());
        command.Parameters.AddWithValue("$first", shift.First);
        command.Parameters.AddWithValue("$last", shift.Last);
        command.ExecuteNonQuery();
    }

    private static void FinishShift(SqliteCommand command, PositionShift shift)
    {
        command.Parameters.Clear();
        command.CommandText = """
            UPDATE tasks SET position = -position + $delta
            WHERE list = $list AND position < 0;
            """;
        command.Parameters.AddWithValue("$list", shift.List.ToString());
        command.Parameters.AddWithValue("$delta", shift.Delta);
        command.ExecuteNonQuery();
    }

    private static void WriteTask(SqliteCommand command, TaskItem? previous, TaskItem? current)
    {
        command.Parameters.Clear();
        command.Parameters.AddWithValue("$id", (current ?? previous!).Id.ToString("D"));
        if (current is null)
        {
            command.CommandText = "DELETE FROM tasks WHERE id = $id;";
        }
        else
        {
            command.CommandText = previous is null
                ? """
                  INSERT INTO tasks (id, title, notes, list, position, created_at, updated_at, completed_at, icon)
                  VALUES ($id, $title, $notes, $list, $position, $created, $updated, $completed, $icon);
                  """
                : """
                  UPDATE tasks SET title = $title, notes = $notes, list = $list, position = $position,
                      updated_at = $updated, completed_at = $completed, icon = $icon
                  WHERE id = $id;
                  """;
            if (previous is null)
                command.Parameters.AddWithValue("$created", WriteTime(current.CreatedAt));
            command.Parameters.AddWithValue("$title", current.Text.Title);
            command.Parameters.AddWithValue("$icon", current.Icon.ToString());
            command.Parameters.AddWithValue("$notes", (object?)current.Text.Notes ?? DBNull.Value);
            command.Parameters.AddWithValue("$list", current.List.ToString());
            command.Parameters.AddWithValue("$position", (object?)current.Position ?? DBNull.Value);
            command.Parameters.AddWithValue("$updated", WriteTime(current.UpdatedAt));
            command.Parameters.AddWithValue("$completed", current.CompletedAt is { } time
                ? WriteTime(time) : DBNull.Value);
        }

        if (command.ExecuteNonQuery() != 1)
            throw new InvalidOperationException("Не удалось сохранить изменение задачи.");
    }
}
