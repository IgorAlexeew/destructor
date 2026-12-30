using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.OpenApi;

namespace Destructor.Api;

internal static class OpenApiDescription
{
    public static void AddTaskApiDescription(this IServiceCollection services)
    {
        services.AddOpenApi(options =>
        {
            options.AddSchemaTransformer((schema, context, _) =>
            {
                var type = context.JsonTypeInfo.Type;
                if (type.IsEnum)
                {
                    schema.Type = JsonSchemaType.String;
                    schema.Enum = [.. Enum.GetNames(type)
                        .Select(name => JsonValue.Create(JsonNamingPolicy.CamelCase.ConvertName(name))!)];
                }
                return Task.CompletedTask;
            });
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = "Destructor";
                document.Info.Version = "v1";
                document.Servers = [new OpenApiServer { Url = "/" }];
                document.Info.Description = "У каждого аккаунта Яндекса свои задачи, порядок, история и версия списков. " +
                    "Перед изменением прочитайте список и передайте его ETag в If-Match. Позиции начинаются с 1.";
                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                document.Components.SecuritySchemes["Device"] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    Description = "Токен сессии Destructor, выданный после проверки Яндекс ID."
                };
                document.Security =
                [
                    new OpenApiSecurityRequirement
                    {
                        [new OpenApiSecuritySchemeReference("Device", document)] = []
                    }
                ];
                return Task.CompletedTask;
            });
            options.AddOperationTransformer((operation, context, _) =>
            {
                var path = context.Description.RelativePath;
                if (path?.StartsWith("api/v1/auth/", StringComparison.Ordinal) == true)
                {
                    if (path.StartsWith("api/v1/auth/yandex/", StringComparison.Ordinal))
                        operation.Security = [];
                    return Task.CompletedTask;
                }

                if (operation.Responses?.ContainsKey("304") == true)
                {
                    operation.Parameters ??= [];
                    operation.Parameters.Add(new OpenApiParameter
                    {
                        Name = "If-None-Match",
                        In = ParameterLocation.Header,
                        Description = "ETag сохранённого ответа для того же аккаунта, адреса и параметров.",
                        Schema = new OpenApiSchema { Type = JsonSchemaType.String }
                    });
                }

                foreach (var parameter in operation.Parameters?.OfType<OpenApiParameter>() ?? [])
                {
                    if (parameter.Name == "If-Match")
                    {
                        parameter.Required = true;
                        parameter.Description = "Значение ETag прочитанного списка, включая двойные кавычки.";
                    }
                    if (parameter.Schema is not OpenApiSchema schema)
                        continue;
                    switch (parameter.Name)
                    {
                        case "view":
                            schema.Enum = [JsonValue.Create("required"), JsonValue.Create("pile"), JsonValue.Create("completed")];
                            schema.Default = JsonValue.Create("required");
                            break;
                        case "offset":
                            schema.Minimum = "0";
                            break;
                        case "limit":
                            schema.Minimum = "1";
                            schema.Maximum = Application.TaskQuery.MaxLimit.ToString(System.Globalization.CultureInfo.InvariantCulture);
                            break;
                        case "position":
                            schema.Minimum = "1";
                            break;
                    }
                }

                foreach (var (status, response) in operation.Responses ?? [])
                {
                    if (status is not ("200" or "201" or "204" or "304") || response is not OpenApiResponse success)
                        continue;

                    success.Headers ??= new Dictionary<string, IOpenApiHeader>();
                    success.Headers["ETag"] = new OpenApiHeader
                    {
                        Description = "Версия списков текущего аккаунта после операции.",
                        Schema = new OpenApiSchema { Type = JsonSchemaType.String }
                    };
                }
                return Task.CompletedTask;
            });
        });
    }
}
