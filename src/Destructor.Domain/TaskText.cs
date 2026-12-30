namespace Destructor.Domain;

public sealed record TaskText
{
    public const int TitleLimit = 200;
    public const int NotesLimit = 8_000;

    public string Title { get; }
    public string? Notes { get; }

    public TaskText(string? title, string? notes = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new TaskRuleException("title_required", "Укажите название задачи.");

        Title = title.Trim();
        if (Title.Length > TitleLimit)
            throw new TaskRuleException("title_too_long", $"Название задачи длиннее {TitleLimit} символов.");
        if (Title.Any(char.IsControl) || Title.IndexOfAny(['\u2028', '\u2029']) >= 0)
            throw new TaskRuleException("title_format", "Название задачи должно занимать одну строку без управляющих символов.");

        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim().ReplaceLineEndings("\n");
        if (Notes?.Length > NotesLimit)
            throw new TaskRuleException("notes_too_long", $"Заметка длиннее {NotesLimit} символов.");
        if (Notes?.Any(c => char.IsControl(c) && c is not ('\n' or '\t')) == true)
            throw new TaskRuleException("notes_format", "В заметке есть недопустимые управляющие символы.");
    }
}
