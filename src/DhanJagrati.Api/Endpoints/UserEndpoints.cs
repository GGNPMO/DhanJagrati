using DhanJagrati.Api.Hosting;
using DhanJagrati.Application.Security;

namespace DhanJagrati.Api.Endpoints;

/// <summary>User Master (administrators): logins, roles, branch access, password reset.</summary>
public static class UserEndpoints
{
    public static void MapUserEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/users").WithTags("Users")
            .RequireAuthorization()
            .AddEndpointFilter<PasswordChangedFilter>()
            .AddEndpointFilter(new RoleFilter("ADMIN"));

        g.MapGet("", (UserService users, CancellationToken ct) => users.ListAsync(ct));
        g.MapGet("/branches", (UserService users, CancellationToken ct) => users.BranchesAsync(ct));

        g.MapPost("", async (UserInput input, UserService users, CancellationToken ct) =>
        {
            var id = await users.CreateAsync(input, ct);
            return Results.Created($"/api/users/{id}", new { id });
        });

        g.MapPut("/{id:int}", async (int id, UserInput input, UserService users, CancellationToken ct) =>
            await users.UpdateAsync(id, input, ct) ? Results.NoContent() : Results.NotFound());

        g.MapPost("/{id:int}/reset-password", async (int id, ResetPasswordRequest body, HttpContext http, UserService users, CancellationToken ct) =>
            await users.ResetPasswordAsync(id, body, http.Connection.RemoteIpAddress?.ToString(), ct) ? Results.NoContent() : Results.NotFound());
    }
}
