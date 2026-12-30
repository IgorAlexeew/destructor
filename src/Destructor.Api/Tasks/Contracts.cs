using System.ComponentModel.DataAnnotations;
using Destructor.Application;
using Destructor.Domain;

namespace Destructor.Api.Tasks;

public sealed record CreateTask(
    [property: MaxLength(TaskText.TitleLimit)] string Title,
    [property: MaxLength(TaskText.NotesLimit)] string? Notes = null,
    TaskList List = TaskList.Required,
    TaskIcon Icon = TaskIcon.None,
    [property: Range(1, int.MaxValue)] int? Position = null);

public sealed record UpdateTask(
    [property: MaxLength(TaskText.TitleLimit)] string Title,
    [property: System.Text.Json.Serialization.JsonRequired] TaskList List,
    [property: System.Text.Json.Serialization.JsonRequired] TaskIcon Icon,
    [property: MaxLength(TaskText.NotesLimit)] string? Notes = null,
    [property: Range(1, int.MaxValue)] int? Position = null);

public sealed record EditText(
    [property: MaxLength(TaskText.TitleLimit)] string Title,
    [property: MaxLength(TaskText.NotesLimit)] string? Notes = null);

public sealed record MoveTask
{
    public required TaskList List { get; init; }

    [Range(1, int.MaxValue)]
    public int? Position { get; init; }
}

public sealed record TaskDto(Guid Id, string Title, string? Notes, TaskList List, int? Position,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, DateTimeOffset? CompletedAt, TaskIcon Icon)
{
    public static TaskDto From(TaskItem task) => new(task.Id, task.Text.Title, task.Text.Notes, task.List,
        task.Position, task.CreatedAt, task.UpdatedAt, task.CompletedAt, task.Icon);
}

public sealed record ItemResponse(long Revision, TaskDto Item);

public sealed record ListCounts(int Required, int Pile, int Completed);

public sealed record PageResponse(long Revision, TaskView View, int Offset, int Limit,
    ListCounts Counts, IReadOnlyList<TaskDto> Items);
