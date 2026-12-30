namespace Destructor.Application.Access;

public enum ClientDevice { Windows, Android }

public sealed record ExternalAccount(string ClientId, string UserId);

public sealed record DeviceSession(Guid Id, ClientDevice Device, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt);

public sealed record IssuedSession(string AccessToken, DeviceSession Session);

public interface IIdentityProvider
{
    Task<ExternalAccount> IdentifyAsync(string code, string verifier, CancellationToken cancellationToken);
}

public interface ISessionStore
{
    IssuedSession Issue(ExternalAccount owner, DeviceSession session);
    DeviceSession? Find(ExternalAccount owner, string accessToken, DateTimeOffset now);
    IReadOnlyList<DeviceSession> List(ExternalAccount owner, DateTimeOffset now);
    void Revoke(ExternalAccount owner, Guid sessionId);
}

public sealed class IdentityRejectedException() : Exception("Не удалось подтвердить вход через Яндекс ID.");

public sealed class AccountDeniedException() : Exception("У этого Яндекс ID нет доступа к задачам.");

public sealed class IdentityUnavailableException() : Exception("Сервис Яндекс ID временно недоступен.");

public sealed class SessionService(ExternalAccount owner, IIdentityProvider provider, ISessionStore sessions, TimeProvider clock)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(90);

    public async Task<IssuedSession> SignInAsync(string code, string verifier,
        ClientDevice device, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(device))
            throw new InvalidQueryException("Неизвестный тип устройства.");

        var account = await provider.IdentifyAsync(code, verifier, cancellationToken);
        if (account != owner)
            throw new AccountDeniedException();

        var now = clock.GetUtcNow();
        return sessions.Issue(owner, new DeviceSession(Guid.NewGuid(), device, now, now + Lifetime));
    }

    public DeviceSession? Authenticate(string accessToken) => sessions.Find(owner, accessToken, clock.GetUtcNow());

    public IReadOnlyList<DeviceSession> List() => sessions.List(owner, clock.GetUtcNow());

    public void Revoke(Guid sessionId) => sessions.Revoke(owner, sessionId);
}
