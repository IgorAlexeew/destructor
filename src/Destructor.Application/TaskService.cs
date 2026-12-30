using Destructor.Domain;

namespace Destructor.Application;

public sealed class TaskService(ITaskStore store, TimeProvider clock)
{
    public TaskPage Browse(TaskQuery query) => store.ReadPage(query);

    public TaskResult Get(Guid id)
    {
        var snapshot = store.ReadSnapshot(id);
        return new TaskResult(snapshot.Revision, snapshot.Item ?? throw new TaskNotFoundException());
    }

    public TaskResult Create(long revision, string? title, string? notes, TaskList list, int? position,
        TaskIcon icon = TaskIcon.None)
    {
        var snapshot = ReadCurrent(revision, null);
        var text = new TaskText(title, notes);
        var target = snapshot.Sizes.Place(list, position);
        var item = TaskItem.Create(Guid.CreateVersion7(), text, target, clock.GetUtcNow(), icon);
        return new TaskResult(store.Commit(revision, null, item), item);
    }

    public TaskResult Edit(long revision, Guid id, string? title, string? notes) =>
        Change(revision, id, (item, _, now) => item.Edit(new TaskText(title, notes), now));

    public TaskResult Update(long revision, Guid id, string? title, string? notes, TaskIcon icon,
        TaskList list, int? position) =>
        Change(revision, id, (item, sizes, now) =>
        {
            var edited = item.Edit(new TaskText(title, notes), icon, now);
            var target = position ?? (item.List == list ? item.Position : null);
            return edited.Move(sizes.Place(list, target, item), now);
        });

    public TaskResult Move(long revision, Guid id, TaskList list, int? position) =>
        Change(revision, id, (item, sizes, now) => item.Move(sizes.Place(list, position, item), now));

    public TaskResult Complete(long revision, Guid id) =>
        Change(revision, id, (item, _, now) => item.Complete(now));

    public TaskResult Reopen(long revision, Guid id, int? position = null) =>
        Change(revision, id, (item, sizes, now) => item.Reopen(sizes, position, now));

    public long Delete(long revision, Guid id)
    {
        var snapshot = ReadCurrent(revision, id);
        return store.Commit(revision, snapshot.Item ?? throw new TaskNotFoundException(), null);
    }

    private TaskResult Change(long revision, Guid id, Func<TaskItem, ListSizes, DateTimeOffset, TaskItem> apply)
    {
        var snapshot = ReadCurrent(revision, id);
        var previous = snapshot.Item ?? throw new TaskNotFoundException();
        var current = apply(previous, snapshot.Sizes, clock.GetUtcNow());
        return new TaskResult(store.Commit(revision, previous, current), current);
    }

    private TaskSnapshot ReadCurrent(long revision, Guid? id)
    {
        var snapshot = store.ReadSnapshot(id);
        if (snapshot.Revision != revision)
            throw new RevisionConflictException();

        return snapshot;
    }
}
