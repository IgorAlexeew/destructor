using System.Security.Cryptography;
using System.Text.Json;

namespace Destructor.Windows;

internal sealed record UpdatePackage(Version Version, long Size, string Sha256)
{
    internal const int FeedLimit = 8192;
    private const int MaxInstallerSize = 200 * 1024 * 1024;
    private sealed record Envelope(byte[] Payload, byte[] Signature);
    private sealed record Manifest(int Format, UpdatePackage Windows);

    public static UpdatePackage Verify(byte[] description, string publicKey)
    {
        if (description.Length > FeedLimit) throw new InvalidDataException();
        var envelope = JsonSerializer.Deserialize<Envelope>(description, JsonSerializerOptions.Web);
        using var key = RSA.Create();
        key.ImportFromPem(publicKey);
        if (envelope is not { Payload.Length: > 0, Signature.Length: 384 } || key.KeySize != 3072 ||
            !key.VerifyData(envelope.Payload, envelope.Signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
            throw new InvalidDataException("Invalid update signature");
        var manifest = JsonSerializer.Deserialize<Manifest>(envelope.Payload, JsonSerializerOptions.Web);
        if (manifest is not { Format: 1, Windows: { Version.Revision: >= 0, Size: > 0 and <= MaxInstallerSize,
            Sha256.Length: 64 } } || !manifest.Windows.Sha256.All(char.IsAsciiHexDigit))
            throw new InvalidDataException("Invalid Windows update");
        return manifest.Windows;
    }

    public async Task<bool> MatchesAsync(FileStream file, CancellationToken token) =>
        file.Length == Size && Convert.ToHexString(await SHA256.HashDataAsync(file, token).ConfigureAwait(false))
            .Equals(Sha256, StringComparison.OrdinalIgnoreCase);
}

// Only the distribution host is contacted. API sessions and WebView cookies stay separate.
internal sealed class UpdateDownloads(HttpClient client, string directory, string publicKey, Version installed)
{
    internal const string Installer = "destructor-setup-x64.exe";
    public string InstallerPath => Path.Combine(directory, Installer);

    public async Task<UpdatePackage?> FetchAsync(CancellationToken token)
    {
        using var response = await GetAsync("updates.json", token).ConfigureAwait(false);
        await response.Content.LoadIntoBufferAsync(UpdatePackage.FeedLimit, token).ConfigureAwait(false);
        var bytes = await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
        var update = UpdatePackage.Verify(bytes, publicKey);
        Directory.CreateDirectory(directory);
        var partial = InstallerPath + ".part";
        File.Delete(partial);
        if (update.Version <= installed)
        {
            File.Delete(InstallerPath);
            return null;
        }
        if (File.Exists(InstallerPath))
        {
            using var cached = File.OpenRead(InstallerPath);
            if (await update.MatchesAsync(cached, token).ConfigureAwait(false)) return update;
        }

        try
        {
            using var download = await GetAsync(Installer, token).ConfigureAwait(false);
            if (download.Content.Headers.ContentLength is long length && length != update.Size)
                throw new InvalidDataException("Unexpected installer size");
            await using var source = await download.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
            await using (var file = new FileStream(partial, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None,
                             65536, FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                var buffer = new byte[65536];
                int count;
                while ((count = await source.ReadAsync(buffer, token).ConfigureAwait(false)) != 0)
                {
                    if (file.Position + count > update.Size) throw new InvalidDataException();
                    await file.WriteAsync(buffer.AsMemory(0, count), token).ConfigureAwait(false);
                }
                file.Position = 0;
                if (!await update.MatchesAsync(file, token).ConfigureAwait(false))
                    throw new InvalidDataException("Corrupt installer");
            }
            File.Move(partial, InstallerPath, true);
            return update;
        }
        finally { File.Delete(partial); }
    }

    private async Task<HttpResponseMessage> GetAsync(string name, CancellationToken token)
    {
        var response = await client.GetAsync(name, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        if (response.StatusCode == System.Net.HttpStatusCode.OK) return response;
        response.Dispose();
        throw new HttpRequestException("Update request failed");
    }
}
