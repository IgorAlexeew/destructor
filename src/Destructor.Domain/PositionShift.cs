namespace Destructor.Domain;

// Only neighbouring tasks move. The task being changed is written separately.
public readonly record struct PositionShift(TaskList List, int First, int Last, int Delta)
{
    public static IEnumerable<PositionShift> ForChange(TaskItem? previous, TaskItem? current)
    {
        if (previous?.Position is int from && current?.Position is int to && previous.List == current.List)
        {
            if (from < to)
                yield return new(previous.List, from + 1, to, -1);
            else if (from > to)
                yield return new(previous.List, to, from - 1, 1);
            yield break;
        }

        if (previous?.Position is int removed && removed < int.MaxValue)
            yield return new(previous.List, removed + 1, int.MaxValue, -1);

        if (current?.Position is int inserted)
            yield return new(current.List, inserted, int.MaxValue, 1);
    }
}
