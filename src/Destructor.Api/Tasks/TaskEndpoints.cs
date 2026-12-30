using Destructor.Application;
using Microsoft.AspNetCore.Mvc;

namespace Destructor.Api.Tasks;

internal static class TaskEndpoints
{
    private const string BaseRoute = "/api/v1/tasks";

    public static void MapTaskEndpoints(this WebApplication app)
    {
        var tasks = app.MapGroup(BaseRoute).WithTags("Задачи").RequireAuthorization();
        tasks.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "private, no-store";
            context.HttpContext.Response.Headers.Vary = "Authorization";
            return await next(context);
        });
        tasks.ProducesProblem(400).ProducesProblem(401).ProducesProblem(503);

        tasks.MapGet("/", Browse).WithName("BrowseTasks")
            .WithSummary("Получить список в ручном порядке или историю по времени выполнения")
            .Produces<PageResponse>().Produces(304);
        tasks.MapGet("/{id:guid}", Get).WithName("GetTask")
            .WithSummary("Получить задачу по идентификатору")
            .Produces<ItemResponse>().Produces(304).ProducesProblem(404);

        var changes = tasks.MapGroup("");
        changes.ProducesProblem(412).ProducesProblem(422).ProducesProblem(428);
        changes.MapPost("/", Create).WithName("CreateTask")
            .WithSummary("Добавить задачу в указанное место или в конец списка")
            .Produces<ItemResponse>(201);

        var existing = changes.MapGroup("/{id:guid}").ProducesProblem(404);
        existing.MapPut("/", Update).WithName("UpdateTask")
            .WithSummary("Сохранить текст, значок и положение задачи одной операцией").Produces<ItemResponse>();
        existing.MapPut("/text", Edit).WithName("EditTaskText")
            .WithSummary("Заменить название и заметку активной задачи").Produces<ItemResponse>();
        existing.MapPut("/placement", Move).WithName("MoveTask")
            .WithSummary("Переставить задачу или перенести её между списками").Produces<ItemResponse>();
        existing.MapPost("/complete", Complete).WithName("CompleteTask")
            .WithSummary("Перенести задачу в выполненные").Produces<ItemResponse>();
        existing.MapPost("/reopen", Reopen).WithName("ReopenTask")
            .WithSummary("Вернуть выполненную задачу в прежний список").Produces<ItemResponse>();
        existing.MapDelete("/", Delete).WithName("DeleteTask")
            .WithSummary("Удалить задачу без возможности восстановления").Produces(204);
    }

    private static IResult Browse(HttpContext context, TaskService tasks,
        string? view = null, int offset = 0, int limit = TaskQuery.DefaultLimit)
    {
        var selected = view switch
        {
            null or "required" => TaskView.Required,
            "pile" => TaskView.Pile,
            "completed" => TaskView.Completed,
            _ => throw new InvalidQueryException("Выберите список required, pile или completed.")
        };
        var query = new TaskQuery(selected, offset, limit);
        var page = tasks.Browse(query);
        RevisionHeader.Set(context.Response, page.Revision);
        if (RevisionHeader.IsCurrent(context.Request, page.Revision))
            return Results.StatusCode(StatusCodes.Status304NotModified);

        var counts = new ListCounts(page.Sizes.Required, page.Sizes.Pile, page.Completed);
        return Results.Ok(new PageResponse(page.Revision, selected, offset, limit, counts,
            page.Items.Select(TaskDto.From).ToArray()));
    }

    private static IResult Get(Guid id, HttpContext context, TaskService tasks)
    {
        var result = tasks.Get(id);
        RevisionHeader.Set(context.Response, result.Revision);
        return RevisionHeader.IsCurrent(context.Request, result.Revision)
            ? Results.StatusCode(StatusCodes.Status304NotModified)
            : Results.Ok(new ItemResponse(result.Revision, TaskDto.From(result.Item)));
    }

    private static IResult Create(CreateTask body, [FromHeader(Name = "If-Match")] string? ifMatch,
        HttpResponse response, TaskService tasks)
    {
        var result = tasks.Create(RevisionHeader.Require(ifMatch), body.Title, body.Notes, body.List, body.Position, body.Icon);
        RevisionHeader.Set(response, result.Revision);
        return Results.Created($"{BaseRoute}/{result.Item.Id:D}", new ItemResponse(result.Revision, TaskDto.From(result.Item)));
    }

    private static IResult Update(Guid id, UpdateTask body, [FromHeader(Name = "If-Match")] string? ifMatch,
        HttpResponse response, TaskService tasks) =>
        Changed(response, tasks.Update(RevisionHeader.Require(ifMatch), id, body.Title, body.Notes,
            body.Icon, body.List, body.Position));

    private static IResult Edit(Guid id, EditText body, [FromHeader(Name = "If-Match")] string? ifMatch,
        HttpResponse response, TaskService tasks) =>
        Changed(response, tasks.Edit(RevisionHeader.Require(ifMatch), id, body.Title, body.Notes));

    private static IResult Move(Guid id, MoveTask body, [FromHeader(Name = "If-Match")] string? ifMatch,
        HttpResponse response, TaskService tasks) =>
        Changed(response, tasks.Move(RevisionHeader.Require(ifMatch), id, body.List, body.Position));

    private static IResult Complete(Guid id, [FromHeader(Name = "If-Match")] string? ifMatch,
        HttpResponse response, TaskService tasks) =>
        Changed(response, tasks.Complete(RevisionHeader.Require(ifMatch), id));

    private static IResult Reopen(Guid id, [FromHeader(Name = "If-Match")] string? ifMatch,
        HttpResponse response, TaskService tasks, int? position = null) =>
        Changed(response, tasks.Reopen(RevisionHeader.Require(ifMatch), id, position));

    private static IResult Delete(Guid id, [FromHeader(Name = "If-Match")] string? ifMatch,
        HttpResponse response, TaskService tasks)
    {
        RevisionHeader.Set(response, tasks.Delete(RevisionHeader.Require(ifMatch), id));
        return Results.NoContent();
    }

    private static IResult Changed(HttpResponse response, TaskResult result)
    {
        RevisionHeader.Set(response, result.Revision);
        return Results.Ok(new ItemResponse(result.Revision, TaskDto.From(result.Item)));
    }
}
