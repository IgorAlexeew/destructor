namespace Destructor.Application.Access;

public enum ClientDevice { Windows, Android }

public sealed record ExternalAccount(string ClientId, string UserId);

public sealed record DeviceSession(Guid Id, ClientDevice Device, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt);

public sealed record IssuedSession(string AccessToken, DeviceSession Session);

public sealed record AuthenticatedSession(ExternalAccount Account, DeviceSession Session);

public interface IIdentityProvider
{
    string ClientId { get; }
    Task<ExternalAccount> IdentifyAsync(string code, string verifier, CancellationToken cancellationToken);
}

public interface ISessionStore
{
    IssuedSession Issue(ExternalAccount account, DeviceSession session);
    AuthenticatedSession? Find(string clientId, string accessToken, DateTimeOffset now);
    IReadOnlyList<DeviceSession> List(ExternalAccount account, DateTimeOffset now);
    void Revoke(ExternalAccount account, Guid sessionId);
}

public sealed class IdentityRejectedException() : Exception("Не удалось подтвердить вход через Яндекс ID.");

public sealed class AccountDeniedException() : Exception("Вход подтверждён для другого приложения.");

public sealed class IdentityUnavailableException() : Exception("Сервис Яндекс ID временно недоступен.");

public sealed class SessionService(IIdentityProvider provider, ISessionStore sessions, TimeProvider clock)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(90);

    public async Task<IssuedSession> SignInAsync(string code, string verifier,
        ClientDevice device, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(device))
            throw new InvalidQueryException("Неизвестный тип устройства.");

        var account = await provider.IdentifyAsync(code, verifier, cancellationToken);
        if (account.ClientId != provider.ClientId)
            throw new AccountDeniedException();

        var now = clock.GetUtcNow();
        return sessions.Issue(account, new DeviceSession(Guid.NewGuid(), device, now, now + Lifetime));
    }

    public AuthenticatedSession? Authenticate(string accessToken) =>
        sessions.Find(provider.ClientId, accessToken, clock.GetUtcNow());

    public IReadOnlyList<DeviceSession> List(ExternalAccount account) => sessions.List(account, clock.GetUtcNow());

    public void Revoke(ExternalAccount account, Guid sessionId) => sessions.Revoke(account, sessionId);
}
