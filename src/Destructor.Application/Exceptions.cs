namespace Destructor.Application;

public sealed class TaskNotFoundException() : Exception("Задача не найдена.");

public sealed class RevisionConflictException()
    : Exception("Задачи изменились на другом устройстве. Обновите список перед повторной правкой.");

public sealed class InvalidQueryException(string message) : Exception(message);

public sealed class StorageBusyException(Exception innerException)
    : Exception("Хранилище занято. Повторите запрос позже.", innerException);
