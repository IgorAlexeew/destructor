namespace Destructor.Application;

public enum TaskView { Required, Pile, Completed }

public sealed record TaskQuery
{
    public const int DefaultLimit = 50;
    public const int MaxLimit = 100;

    public TaskView View { get; }
    public int Offset { get; }
    public int Limit { get; }

    public TaskQuery(TaskView view = TaskView.Required, int offset = 0, int limit = DefaultLimit)
    {
        if (!Enum.IsDefined(view))
            throw new InvalidQueryException("Выберите список required, pile или completed.");
        if (offset < 0 || limit is < 1 or > MaxLimit)
            throw new InvalidQueryException($"Смещение должно быть неотрицательным, размер страницы – от 1 до {MaxLimit}.");

        View = view;
        Offset = offset;
        Limit = limit;
    }
}
