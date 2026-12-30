namespace Destructor.Domain;

public enum TaskList { Required, Pile }

public sealed record TaskPlacement
{
    public TaskList List { get; }
    public int Position { get; }

    public TaskPlacement(TaskList list, int position)
    {
        if (!Enum.IsDefined(list))
            throw new TaskRuleException("invalid_list", "Выберите один из двух активных списков.");
        if (position < 1)
            throw new TaskRuleException("invalid_position", "Нумерация задач начинается с единицы.");

        List = list;
        Position = position;
    }
}

public readonly record struct ListSizes(int Required, int Pile)
{
    // Position is the final one-based index after removing the moving task.
    public TaskPlacement Place(TaskList list, int? position = null, TaskItem? moving = null)
    {
        var count = list switch
        {
            TaskList.Required => Required,
            TaskList.Pile => Pile,
            _ => throw new TaskRuleException("invalid_list", "Выберите один из двух активных списков.")
        };
        var last = moving?.List == list && moving.Position.HasValue ? count : count + 1;
        if (position > last)
            throw new TaskRuleException("invalid_position", $"Последнее доступное место в списке – {last}.");

        return new TaskPlacement(list, position ?? last);
    }
}
