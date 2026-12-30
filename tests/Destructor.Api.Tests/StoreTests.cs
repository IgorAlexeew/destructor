using Destructor.Application;
using Destructor.Domain;
using Destructor.Infrastructure;
using Microsoft.Data.Sqlite;

namespace Destructor.Api.Tests;

public sealed class StoreTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("destructor-storage-");
    private string DatabasePath => Path.Combine(directory.FullName, "tasks.db");

    private SqliteTaskStore OpenStore()
    {
        var database = new SqliteDatabase(DatabasePath);
        database.Initialize();
        return new SqliteTaskStore(database);
    }

    private void Execute(string sql)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Pooling = false
        }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    [Fact]
    public void UpgradeAddsIconsWithoutChangingTasksOrBoardRevision()
    {
        var service = new TaskService(OpenStore(), TimeProvider.System);
        var task = service.Create(0, "Прежняя задача", "Текст", TaskList.Required, 1);
        Execute("ALTER TABLE tasks DROP COLUMN icon; PRAGMA user_version = 2;");
        var upgraded = new TaskService(OpenStore(), TimeProvider.System);
        Assert.Equal(task, upgraded.Get(task.Item.Id));
        var saved = upgraded.Update(1, task.Item.Id, "Фото", null, TaskIcon.Camera, TaskList.Pile, null);
        Assert.Equal(saved, new TaskService(OpenStore(), TimeProvider.System).Get(task.Item.Id));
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
