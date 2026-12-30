namespace Destructor.Domain;

public sealed class TaskRuleException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}
