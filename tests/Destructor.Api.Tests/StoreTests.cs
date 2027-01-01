using Destructor.Application;
using Destructor.Application.Access;
using Destructor.Domain;
using Destructor.Infrastructure;
using Microsoft.Data.Sqlite;

namespace Destructor.Api.Tests;

public sealed class StoreTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("destructor-storage-");
    private string DatabasePath => Path.Combine(directory.FullName, "tasks.db");

    private static readonly ExternalAccount Account = new("testclient01", "100001");
    private SqliteTaskStore OpenStore() => OpenStore(Account);

    private SqliteTaskStore OpenStore(ExternalAccount account)
    {
        var database = new SqliteDatabase(DatabasePath);
        database.Initialize();
        return new SqliteTaskStore(database, account);
    }

    private object? Execute(string sql)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Pooling = false
        }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    [Theory]
    [InlineData(2, "None")]
    [InlineData(3, "Camera")]
    public void UpgradePreservesLegacyDataInIsolationAndExpiresOldSessions(int version, string expectedIcon)
    {
        Execute("""
            CREATE TABLE board (id INTEGER PRIMARY KEY, revision INTEGER NOT NULL);
            INSERT INTO board VALUES (1, 7);
            CREATE TABLE tasks (id TEXT PRIMARY KEY, title TEXT, notes TEXT, list TEXT, position INTEGER,
                created_at TEXT, updated_at TEXT, completed_at TEXT, UNIQUE (list, position));
            CREATE INDEX completed_order ON tasks (completed_at DESC, id DESC) WHERE completed_at IS NOT NULL;
            INSERT INTO tasks VALUES ('a', 'Фото', 'Отпуск', 'Required', 1, 't1', 't2', NULL);
            INSERT INTO tasks VALUES ('b', 'Книга', NULL, 'Pile', NULL, 't1', 't2', 't2');
            CREATE TABLE device_sessions (id TEXT PRIMARY KEY, client_id TEXT, user_id TEXT, expires_at INTEGER);
            INSERT INTO device_sessions VALUES ('session', 'testclient01', '100001', 999999);
            PRAGMA user_version = 2;
            """);
        if (version == 3)
            Execute("ALTER TABLE tasks ADD COLUMN icon TEXT NOT NULL DEFAULT 'None'; UPDATE tasks SET icon = 'Camera'; PRAGMA user_version = 3;");

        var service = new TaskService(OpenStore(), TimeProvider.System);
        var page = service.Browse(new TaskQuery());
        Assert.Empty(page.Items);
        Assert.Equal(0, page.Completed);
        Assert.Equal(0, page.Revision);
        service.Create(0, "Новая задача", null, TaskList.Required, 1);
        Assert.Equal(0L, Execute("SELECT COUNT(*) FROM device_sessions;"));
        Assert.Equal(7L, Execute("SELECT revision FROM boards WHERE id = 0 AND user_id IS NULL AND client_id IS NULL;"));
        Assert.Equal(expectedIcon, Execute("SELECT icon FROM tasks WHERE board_id = 0 AND title = 'Фото' AND notes = 'Отпуск' AND position = 1;"));
        Assert.Equal("t2", Execute("SELECT completed_at FROM tasks WHERE board_id = 0 AND id = 'b' AND list = 'Pile';"));
        Assert.Equal("Новая задача", Assert.Single(OpenStore().ReadPage(new TaskQuery()).Items).Text.Title);
        Assert.Null(Execute("PRAGMA foreign_key_check;"));
    }

    [Theory]
    [InlineData("testclient01", "100002")]
    [InlineData("testclient02", "100001")]
    public void StorageScopesReadsAndWritesToBothAccountIdentifiers(string clientId, string userId)
    {
        var first = new TaskService(OpenStore(), TimeProvider.System);
        var secondStore = OpenStore(new ExternalAccount(clientId, userId));
        var second = new TaskService(secondStore, TimeProvider.System);
        var a = first.Create(0, "A", null, TaskList.Required, 1);
        var b = second.Create(0, "B", null, TaskList.Required, 1);
        Assert.Null(secondStore.ReadSnapshot(a.Item.Id).Item);
        Assert.Throws<InvalidOperationException>(() => secondStore.Commit(1, a.Item, null));
        Assert.Throws<InvalidOperationException>(() => secondStore.Commit(1, a.Item, a.Item.Complete(DateTimeOffset.UtcNow)));
        Assert.Equal(a, first.Get(a.Item.Id));
        Assert.Equal(b, second.Get(b.Item.Id));
    }

    [Fact]
    public void ExtendedIconsSurviveReopeningAndStayReadableByThePreviousApi()
    {
        var service = new TaskService(OpenStore(), TimeProvider.System);
        var task = service.Create(0, "Приём у врача", null, TaskList.Required, null, TaskIcon.Tooth);
        Assert.Equal("None", Execute("SELECT icon FROM tasks;"));
        Assert.Equal("Tooth", Execute("SELECT name FROM task_icons;"));
        Assert.Equal(4L, Execute("PRAGMA user_version;"));
        var id = task.Item.Id;
        service.Complete(1, id);
        var later = new TaskService(OpenStore(), TimeProvider.System);
        Assert.Equal(TaskIcon.Tooth, later.Reopen(2, id).Item.Icon);
        later.Update(3, id, "Лекарства", null, TaskIcon.Medicine, TaskList.Pile, null);
        Assert.Equal(TaskIcon.Medicine, later.Get(id).Item.Icon);
        later.Update(4, id, "Фото", null, TaskIcon.Camera, TaskList.Pile, null);
        Assert.Equal("Camera", Execute("SELECT icon FROM tasks;"));
        Assert.Equal(0L, Execute("SELECT COUNT(*) FROM task_icons;"));
        later.Update(5, id, "В офис", null, TaskIcon.Briefcase, TaskList.Required, null);
        later.Delete(6, id);
        Assert.Equal(0L, Execute("SELECT COUNT(*) FROM task_icons;"));
    }

    [Fact]
    public void ReopeningADatabaseKeepsTasksHistoryAndRevision()
    {
        var service = new TaskService(OpenStore(), TimeProvider.System);
        var first = service.Create(0, "Первая", "Для телефона", TaskList.Required, null);
        var other = service.Create(1, "Вторая", null, TaskList.Pile, null);
        var done = service.Complete(2, other.Item.Id);

        var reopened = new TaskService(OpenStore(), TimeProvider.System);
        Assert.Equal(3, reopened.Get(first.Item.Id).Revision);
        Assert.Equal(first.Item, reopened.Get(first.Item.Id).Item);
        Assert.Equal(done, reopened.Get(other.Item.Id));
        Assert.Equal(TaskList.Pile, reopened.Reopen(3, other.Item.Id).Item.List);
    }

    [Fact]
    public void ConcurrentCommitAfterReadingCannotOverwriteNewerState()
    {
        var firstStore = OpenStore();
        var secondStore = OpenStore();
        var service = new TaskService(firstStore, TimeProvider.System);
        var task = service.Create(0, "Название", null, TaskList.Required, null).Item;
        var stale = secondStore.ReadSnapshot(task.Id);
        service.Edit(1, task.Id, "Исправлено", null);
        Assert.Throws<RevisionConflictException>(() =>
            secondStore.Commit(stale.Revision, stale.Item, task.Complete(DateTimeOffset.UtcNow)));
        Assert.Equal("Исправлено", service.Get(task.Id).Item.Text.Title);
        Assert.Null(service.Get(task.Id).Item.CompletedAt);
    }

    [Fact]
    public void StorageFailureRollsBackBothOrderingAndRevision()
    {
        var service = new TaskService(OpenStore(), TimeProvider.System);
        var a = service.Create(0, "A", null, TaskList.Required, null).Item;
        var b = service.Create(1, "B", null, TaskList.Required, null).Item;
        Execute("""
            CREATE TRIGGER stop_insert BEFORE INSERT ON tasks
            BEGIN SELECT RAISE(ABORT, 'test rollback'); END;
            """);
        Assert.Throws<SqliteException>(() => service.Create(2, "X", null, TaskList.Required, 1));
        var page = service.Browse(new TaskQuery());
        Assert.Equal(2, page.Revision);
        Assert.Equal([a, b], page.Items);
    }

    [Fact]
    public void RefusesToOpenANewerDatabaseSchema()
    {
        OpenStore();
        Execute("PRAGMA user_version = 9999;");
        Assert.Throws<InvalidOperationException>(OpenStore);
    }

    [Fact]
    public void MixedOperationsMatchIndependentOrderedLists()
    {
        var service = new TaskService(OpenStore(), TimeProvider.System);
        var random = new Random(80731);
        var lists = new[] { new List<Guid>(), new List<Guid>() };
        var done = new List<(Guid Id, int Source)>();
        long revision = 0;

        for (var step = 0; step < 400; step++)
        {
            var target = random.Next(2);
            var active = lists[0].Count + lists[1].Count;
            var operation = active < 3 ? 0 : random.Next(6);
            if (operation == 0 || (operation == 1 && done.Count == 0))
            {
                var index = random.Next(lists[target].Count + 1);
                var result = service.Create(revision, $"Задача {step}", null, (TaskList)target, index + 1);
                lists[target].Insert(index, result.Item.Id);
                revision++;
            }
            else if (operation == 1)
            {
                var which = random.Next(done.Count);
                var (id, source) = done[which];
                done.RemoveAt(which);
                var index = random.Next(lists[source].Count + 1);
                service.Reopen(revision, id, index + 1);
                lists[source].Insert(index, id);
                revision++;
            }
            else
            {
                var source = random.Next(2);
                if (lists[source].Count == 0)
                    source = 1 - source;
                var old = random.Next(lists[source].Count);
                var id = lists[source][old];
                lists[source].RemoveAt(old);
                if (operation == 2)
                {
                    service.Complete(revision, id);
                    done.Add((id, source));
                    revision++;
                }
                else if (operation == 3)
                {
                    service.Delete(revision, id);
                    revision++;
                }
                else
                {
                    var index = random.Next(lists[target].Count + 1);
                    service.Move(revision, id, (TaskList)target, index + 1);
                    lists[target].Insert(index, id);
                    if (target != source || old != index)
                        revision++;
                }
            }

            for (var list = 0; list < 2; list++)
            {
                var page = service.Browse(new TaskQuery((TaskView)list, limit: 100));
                Assert.Equal(revision, page.Revision);
                Assert.Equal(lists[list], page.Items.Select(item => item.Id));
                Assert.Equal(Enumerable.Range(1, page.Items.Count), page.Items.Select(item => item.Position!.Value));
                Assert.Equal(done.Count, page.Completed);
                Assert.Equal(new ListSizes(lists[0].Count, lists[1].Count), page.Sizes);
            }
        }
    }

    public void Dispose() => directory.Delete(recursive: true);
}
