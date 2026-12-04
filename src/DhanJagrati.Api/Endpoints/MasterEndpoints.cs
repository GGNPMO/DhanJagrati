using System.Text.Json;
using DhanJagrati.Api.Hosting;
using DhanJagrati.Application.Masters;

namespace DhanJagrati.Api.Endpoints;

/// <summary>MASTER menu: one set of CRUD endpoints for every master schema.</summary>
public static class MasterEndpoints
{
    public static void MapMasterEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/masters/{entity}")
            .WithTags("Masters")
            .RequireAuthorization()
            .AddEndpointFilter<PasswordChangedFilter>();

        group.MapGet("", async (string entity, int? parentId, string? search, bool? activeOnly, MasterService masters, CancellationToken ct) =>
            await masters.ListAsync(entity, parentId, search, activeOnly ?? false, ct) is { } rows ? Results.Ok(rows) : Results.NotFound());

        group.MapGet("/{id:int}", async (string entity, int id, MasterService masters, CancellationToken ct) =>
            await masters.GetAsync(entity, id, ct) is (true, { } row) ? Results.Ok(row) : Results.NotFound());

        group.MapPost("", async (string entity, Dictionary<string, JsonElement> body, MasterService masters, CancellationToken ct) =>
            await masters.CreateAsync(entity, body, ct) is var (key, id) ? Results.Created($"/api/masters/{key}/{id}", new { id }) : Results.NotFound());

        group.MapPut("/{id:int}", async (string entity, int id, Dictionary<string, JsonElement> body, MasterService masters, CancellationToken ct) =>
            await masters.UpdateAsync(entity, id, body, ct) == true ? Results.NoContent() : Results.NotFound());

        group.MapDelete("/{id:int}", async (string entity, int id, MasterService masters, CancellationToken ct) =>
            await masters.DeleteAsync(entity, id, ct) == true ? Results.NoContent() : Results.NotFound());
    }
}
