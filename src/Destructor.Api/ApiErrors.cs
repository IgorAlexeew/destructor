using Destructor.Api.Tasks;
using Destructor.Application;
using Destructor.Application.Access;
using Destructor.Domain;

namespace Destructor.Api;

internal static class ApiErrors
{
    public static void UseApiErrors(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            try
            {
                await next(context);
            }
            catch (Exception error) when (!context.Response.HasStarted && !context.RequestAborted.IsCancellationRequested)
            {
                var (status, code, message) = error switch
                {
                    MissingRevisionException => (428, "revision_required", error.Message),
                    IdentityRejectedException => (401, "identity_rejected", error.Message),
                    AccountDeniedException => (403, "account_denied", error.Message),
                    IdentityUnavailableException => (503, "identity_unavailable", error.Message),
                    InvalidRevisionException => (400, "invalid_revision", error.Message),
                    RevisionConflictException => (412, "revision_conflict", error.Message),
                    TaskNotFoundException => (404, "task_not_found", error.Message),
                    TaskRuleException rule => (422, rule.Code, rule.Message),
                    InvalidQueryException => (400, "invalid_query", error.Message),
                    BadHttpRequestException bad => (bad.StatusCode, "invalid_request", "Проверьте параметры и формат запроса."),
                    StorageBusyException => (503, "database_busy", error.Message),
                    _ => (500, "server_error", "Сервер не смог обработать запрос.")
                };
                if (status >= 500)
                    app.Logger.LogError(error, "Ошибка при обработке запроса {TraceId}", context.TraceIdentifier);

                context.Response.Clear();
                context.Response.Headers.CacheControl = "no-store";
                context.Response.Headers["Referrer-Policy"] = "no-referrer";
                await Problem(status, code, message).ExecuteAsync(context);
            }
        });

        app.UseStatusCodePages(async status =>
        {
            var code = status.HttpContext.Response.StatusCode;
            var problem = code switch
            {
                401 => Problem(401, "unauthorized", "Войдите через Яндекс ID."),
                429 => Problem(429, "rate_limited", "Слишком много запросов входа. Подождите минуту."),
                404 => Problem(404, "route_not_found", "Адрес не найден."),
                415 => Problem(415, "unsupported_media_type", "Передайте тело запроса в формате JSON."),
                _ => Problem(code, "request_failed", "Не удалось выполнить запрос.")
            };
            await problem.ExecuteAsync(status.HttpContext);
        });
    }

    private static IResult Problem(int status, string code, string message) =>
        Results.Problem(statusCode: status, title: message, extensions: new Dictionary<string, object?> { ["code"] = code });
}
