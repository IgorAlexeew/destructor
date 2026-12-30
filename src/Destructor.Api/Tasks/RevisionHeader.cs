using System.Globalization;
using Microsoft.Net.Http.Headers;

namespace Destructor.Api.Tasks;

internal sealed class MissingRevisionException() : Exception("Передайте ETag прочитанного списка в заголовке If-Match.");

internal sealed class InvalidRevisionException() : Exception("В If-Match нужна одна версия списка в двойных кавычках.");

internal static class RevisionHeader
{
    public static long Require(string? header)
    {
        if (string.IsNullOrWhiteSpace(header))
            throw new MissingRevisionException();

        if (header.Length < 3 || header[0] != '"' || header[^1] != '"'
            || !long.TryParse(header.AsSpan(1, header.Length - 2), NumberStyles.None,
                CultureInfo.InvariantCulture, out var revision) || header != Format(revision))
            throw new InvalidRevisionException();

        return revision;
    }

    public static void Set(HttpResponse response, long revision) =>
        response.Headers.ETag = Format(revision);

    public static bool IsCurrent(HttpRequest request, long revision)
    {
        var tag = new EntityTagHeaderValue(Format(revision));
        return request.GetTypedHeaders().IfNoneMatch?.Any(value =>
            value == EntityTagHeaderValue.Any || value.Compare(tag, useStrongComparison: false)) == true;
    }

    private static string Format(long revision) => FormattableString.Invariant($"\"{revision}\"");
}
