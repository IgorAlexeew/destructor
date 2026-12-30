using System.Security.Cryptography;
using System.Text;
using Destructor.Application.Access;
using Microsoft.Data.Sqlite;

namespace Destructor.Infrastructure.Access;

public sealed class SqliteSessionStore(SqliteDatabase database) : ISessionStore
{
    private const string SelectSessions = """
        SELECT id, device, created_at, expires_at FROM device_sessions
        WHERE client_id = $client AND user_id = $owner AND expires_at > $now
        """;

    public IssuedSession Issue(ExternalAccount owner, DeviceSession session) => database.InTransaction(true, command =>
    {
        var token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        command.CommandText = """
            DELETE FROM device_sessions WHERE expires_at <= $created;
            INSERT INTO device_sessions (id, token_hash, client_id, user_id, device, created_at, expires_at)
            VALUES ($id, $hash, $client, $owner, $device, $created, $expires);
            """;
        BindOwner(command, owner);
        command.Parameters.AddWithValue("$id", session.Id.ToString("D"));
        command.Parameters.AddWithValue("$hash", Digest(token));
        command.Parameters.AddWithValue("$device", session.Device.ToString());
        command.Parameters.AddWithValue("$created", session.CreatedAt.UtcTicks);
        command.Parameters.AddWithValue("$expires", session.ExpiresAt.UtcTicks);
        command.ExecuteNonQuery();
        return new IssuedSession(token, session);
    });

    public DeviceSession? Find(ExternalAccount owner, string accessToken, DateTimeOffset now)
    {
        if (accessToken.Length != 64 || !accessToken.All(char.IsAsciiHexDigit))
            return null;

        return database.InTransaction(false, command =>
        {
            command.CommandText = SelectSessions + " AND token_hash = $hash;";
            BindOwner(command, owner);
            command.Parameters.AddWithValue("$now", now.UtcTicks);
            command.Parameters.AddWithValue("$hash", Digest(accessToken));
            using var reader = command.ExecuteReader();
            return reader.Read() ? Read(reader) : null;
        });
    }

    public IReadOnlyList<DeviceSession> List(ExternalAccount owner, DateTimeOffset now) =>
        database.InTransaction(false, command =>
        {
            command.CommandText = SelectSessions + " ORDER BY created_at DESC, id;";
            BindOwner(command, owner);
            command.Parameters.AddWithValue("$now", now.UtcTicks);
            using var reader = command.ExecuteReader();
            var results = new List<DeviceSession>();
            while (reader.Read())
                results.Add(Read(reader));
            return results;
        });

    public void Revoke(ExternalAccount owner, Guid sessionId) => database.InTransaction(true, command =>
    {
        command.CommandText = "DELETE FROM device_sessions WHERE id = $id AND client_id = $client AND user_id = $owner;";
        BindOwner(command, owner);
        command.Parameters.AddWithValue("$id", sessionId.ToString("D"));
        return command.ExecuteNonQuery();
    });

    private static void BindOwner(SqliteCommand command, ExternalAccount owner)
    {
        command.Parameters.AddWithValue("$client", owner.ClientId);
        command.Parameters.AddWithValue("$owner", owner.UserId);
    }

    private static DeviceSession Read(SqliteDataReader row) => new(
        Guid.Parse(row.GetString(0)), Enum.Parse<ClientDevice>(row.GetString(1)),
        new DateTimeOffset(row.GetInt64(2), TimeSpan.Zero), new DateTimeOffset(row.GetInt64(3), TimeSpan.Zero));

    private static byte[] Digest(string token) => SHA256.HashData(Encoding.ASCII.GetBytes(token));
}
