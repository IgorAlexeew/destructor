using Destructor.Domain;

namespace Destructor.Application;

public interface ITaskStore
{
    TaskPage ReadPage(TaskQuery query);
    TaskSnapshot ReadSnapshot(Guid? id);

    // Check the revision again inside the write transaction, then persist both
    // the task and the resulting change in order as a single operation.
    long Commit(long expectedRevision, TaskItem? previous, TaskItem? current);
}

public sealed record TaskSnapshot(long Revision, ListSizes Sizes, TaskItem? Item);

public sealed record TaskPage(long Revision, ListSizes Sizes, int Completed, IReadOnlyList<TaskItem> Items);

public sealed record TaskResult(long Revision, TaskItem Item);
