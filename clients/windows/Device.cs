using System.Net;
using System.Text.Json;

namespace Destructor.Windows;

internal sealed record InitialState(bool SignedIn, bool Pinned, JsonElement? Cache, PanelAppearance Appearance,
    string? Error = null);

internal sealed class Device(DeviceStorage storage, ApiConnection api, Action<Uri> openBrowser) : IDisposable
{
    private readonly SignIn signIn = new(storage, api);
    private readonly SemaphoreSlim operations = new(1, 1);
    private Session? session = storage.Read<Session>();
    public string BrowserPath => storage.BrowserPath;
    public bool Pinned { get; set; }
    public bool Hold { get; set; }

    private InitialState State(string? error = null)
    {
        if (session?.ExpiresAt <= DateTimeOffset.UtcNow)
            Clear();
        var copy = session == null ? null : storage.Read<Snapshot>();
        return new InitialState(session != null, Pinned, copy?.Session == session?.Id ? copy?.Board : null,
            PanelAppearance.Load(storage), error);
    }

    private void Clear()
    {
        session = null;
        storage.Forget<Session>();
        storage.Forget<Snapshot>();
        storage.Forget<PendingLogin>();
    }

    public async Task<InitialState> AuthorizeAsync(string callback)
    {
        await operations.WaitAsync();
        try
        {
            if (session != null) return State();
            try
            {
                var current = await signIn.FinishAsync(callback);
                storage.Save(current);
                session = current;
                return State();
            }
            catch (Exception e) when (e is IOException or InvalidDataException or HttpRequestException or
                OperationCanceledException or JsonException or UnauthorizedAccessException)
            {
                var error = e switch
                {
                    HttpRequestException { StatusCode: HttpStatusCode.Forbidden } => "Яндекс подтвердил вход для другого приложения. Повтори вход в Destructor.",
                    HttpRequestException { StatusCode: HttpStatusCode.TooManyRequests } => "Повтори вход через минуту.",
                    InvalidDataException => "Вход отменён или время ожидания истекло.",
                    _ => "Не удалось войти. Проверь подключение и повтори вход."
                };
                return State(error);
            }
        }
        finally { operations.Release(); }
    }

    public async Task<object?> DispatchAsync(string op, JsonElement value)
    {
        if (op == "hold") { Hold = value.GetProperty("enabled").GetBoolean(); return null; }
        if (op == "pin") { Pinned = value.GetProperty("enabled").GetBoolean(); return null; }
        if (op == "appearance")
        {
            storage.Save(PanelAppearance.Parse(value));
            return null;
        }

        await operations.WaitAsync();
        try
        {
            switch (op)
            {
                case "init": return State();
                case "login" when session == null:
                    openBrowser(signIn.Start());
                    return null;
                case "logout":
                    if (session != null)
                        await api.LogoutAsync(session);
                    Clear();
                    return null;
                case "cache" when session != null:
                    storage.Save(new Snapshot(session.Id, value));
                    return null;
                case "tasks":
                    if (session == null)
                        return new Response(401, null, null);
                    var response = await api.TasksAsync(session, value);
                    if (response.Status == 401)
                        Clear();
                    return response;
                default: throw new InvalidDataException();
            }
        }
        finally { operations.Release(); }
    }

    public void Dispose() => api.Dispose();
}
