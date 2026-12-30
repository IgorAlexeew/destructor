using Destructor.Application;
using Destructor.Domain;

namespace Destructor.Core.Tests;

public sealed class TaskRulesTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);

    private static TaskItem Item(TaskList list = TaskList.Required, int position = 1) =>
        TaskItem.Create(Guid.NewGuid(), new TaskText("Забрать заказ"), new TaskPlacement(list, position), Start);

    [Fact]
    public void NormalizesTextAndPreservesInternalLineBreaksInNotes()
    {
        Assert.Equal("Проверить смету", new TaskText("  Проверить смету  ").Title);
        Assert.Equal("Строка 1\nСтрока 2", new TaskText("A", " Строка 1\r\nСтрока 2 ").Notes);
        Assert.Null(new TaskText("A", " \t ").Notes);
    }

    [Theory]
    [InlineData(null, "title_required")]
    [InlineData("  ", "title_required")]
    [InlineData("a\rb", "title_format")]
    [InlineData("a\u2028b", "title_format")]
    [InlineData("a\0b", "title_format")]
    public void RejectsInvalidTitles(string? title, string code)
    {
        Assert.Equal(code, Assert.Throws<TaskRuleException>(() => new TaskText(title)).Code);
    }

    [Fact]
    public void ChecksBoundariesOfBothTextFields()
    {
        var title = new string('Я', TaskText.TitleLimit);
        var notes = new string('Б', TaskText.NotesLimit);
        Assert.Equal(title, new TaskText(title, notes).Title);
        Assert.Equal("title_too_long", Assert.Throws<TaskRuleException>(() => new TaskText(title + "Я")).Code);
        Assert.Equal("notes_too_long", Assert.Throws<TaskRuleException>(() => new TaskText(title, notes + "Б")).Code);
        Assert.Equal("notes_format", Assert.Throws<TaskRuleException>(() => new TaskText(title, "x\0y")).Code);
    }

    [Fact]
    public void CalculatesFinalPositionsAfterRemovingTheMovingTask()
    {
        var sizes = new ListSizes(3, 5);
        var task = Item();
        Assert.Equal(4, sizes.Place(TaskList.Required).Position);
        Assert.Equal(3, sizes.Place(TaskList.Required, moving: task).Position);
        Assert.Equal(6, sizes.Place(TaskList.Pile, moving: task).Position);
        Assert.Equal(1, sizes.Place(TaskList.Required, 1, task).Position);
        Assert.Throws<TaskRuleException>(() => sizes.Place(TaskList.Required, 4, task));
        Assert.Throws<TaskRuleException>(() => sizes.Place(TaskList.Pile, 7, task));
        Assert.Throws<TaskRuleException>(() => sizes.Place(TaskList.Pile, 0));
        Assert.Throws<TaskRuleException>(() => sizes.Place((TaskList)999));
    }

    [Fact]
    public void CompletionRemembersTheListAndReopeningCanRestoreThePosition()
    {
        var task = Item(TaskList.Pile, 2);
        var done = task.Complete(Start.AddHours(1));
        Assert.Equal(TaskList.Pile, done.List);
        Assert.Null(done.Position);
        Assert.Equal(Start.AddHours(1), done.CompletedAt);
        Assert.Equal("task_completed", Assert.Throws<TaskRuleException>(() => done.Complete(Start)).Code);
        Assert.Throws<TaskRuleException>(() => done.Edit(new TaskText("Другое"), Start));
        Assert.Throws<TaskRuleException>(() => done.Move(new TaskPlacement(TaskList.Required, 1), Start));
        var active = done.Reopen(new ListSizes(2, 4), 2, Start.AddHours(2));
        Assert.Null(active.CompletedAt);
        Assert.Equal(2, active.Position);
        Assert.Equal(TaskList.Pile, active.List);
        Assert.Equal(5, done.Reopen(new ListSizes(2, 4), null, Start.AddHours(2)).Position);
        Assert.Equal("task_active", Assert.Throws<TaskRuleException>(() => task.Reopen(default, null, Start)).Code);
    }

    [Fact]
    public void NoOpsKeepOriginalTimesAndClockAdjustmentsDoNotMoveTimeBackwards()
    {
        var task = Item();
        Assert.Same(task, task.Move(new TaskPlacement(task.List, 1), Start.AddDays(1)));
        Assert.Same(task, task.Edit(task.Text, Start.AddDays(1)));
        Assert.Equal(Start, task.Complete(Start.AddDays(-1)).CompletedAt);
        Assert.Equal(Start, task.Edit(new TaskText("Другое"), Start.AddDays(-1)).UpdatedAt);
    }

    [Fact]
    public void ShiftsOnlyTheAffectedNeighbours()
    {
        var task = Item(TaskList.Required, 3);
        var movedUp = task.Move(new TaskPlacement(TaskList.Required, 1), Start);
        var movedDown = task.Move(new TaskPlacement(TaskList.Required, 5), Start);
        var movedOut = task.Move(new TaskPlacement(TaskList.Pile, 4), Start);
        Assert.Equal([new PositionShift(TaskList.Required, 1, 2, 1)], PositionShift.ForChange(task, movedUp));
        Assert.Equal([new PositionShift(TaskList.Required, 4, 5, -1)], PositionShift.ForChange(task, movedDown));
        Assert.Equal([
            new PositionShift(TaskList.Required, 4, int.MaxValue, -1),
            new PositionShift(TaskList.Pile, 4, int.MaxValue, 1)
        ], PositionShift.ForChange(task, movedOut));
        Assert.Empty(PositionShift.ForChange(task, task.Edit(new TaskText("Другое"), Start)));
        Assert.Empty(PositionShift.ForChange(task.Complete(Start), null));
    }

    [Theory]
    [InlineData(-1, 50)]
    [InlineData(0, -1)]
    [InlineData(0, 0)]
    [InlineData(0, 101)]
    public void RejectsInvalidPageBounds(int offset, int limit)
    {
        Assert.Throws<InvalidQueryException>(() => new TaskQuery(TaskView.Pile, offset, limit));
    }
}
