using DhanJagrati.Api.Hosting;
using DhanJagrati.Application.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace DhanJagrati.Api.Endpoints;

/// <summary>HELP menu: login, change password, select branch.</summary>
public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/auth").WithTags("Auth");

        auth.MapPost("/login", async (LoginRequest request, HttpContext http, AuthService service, CancellationToken ct) =>
        {
            var result = await service.LoginAsync(request, ClientIp(http), ct);
            switch (result.Status)
            {
                case LoginStatus.Missing: return Results.Problem(title: "Enter user name and password.", statusCode: 400);
                case LoginStatus.Locked: return Results.Problem(title: "Account temporarily locked after repeated failed logins. Try again later.", statusCode: 423);
                case LoginStatus.Invalid: return Results.Problem(title: "Invalid user name or password.", statusCode: 401);
            }
            await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, SessionAuth.CreatePrincipal(result.User!, result.SessionId));
            return Results.NoContent();
        }).AllowAnonymous().RequireRateLimiting(Hardening.LoginPolicy);

        var secured = auth.MapGroup("").RequireAuthorization();

        secured.MapPost("/logout", async (HttpContext http, AuthService service, CancellationToken ct) =>
        {
            await service.LogoutAsync(http.Session(), ClientIp(http), ct);
            await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.NoContent();
        });

        secured.MapGet("/me", (HttpContext http, AuthService service, CancellationToken ct) => service.MeAsync(http.Session(), ct));

        secured.MapPost("/change-password", async (ChangePasswordRequest request, HttpContext http, AuthService service, CancellationToken ct) =>
        {
            await service.ChangePasswordAsync(http.Session(), request, ClientIp(http), ct);
            return Results.NoContent();
        });

        secured.MapGet("/branches", (HttpContext http, AuthService service, CancellationToken ct) => service.BranchesAsync(http.Session(), ct))
            .AddEndpointFilter<PasswordChangedFilter>();

        secured.MapPost("/select-branch", async (SelectBranchRequest request, HttpContext http, AuthService service, CancellationToken ct) =>
        {
            await service.SelectBranchAsync(http.Session(), request, ClientIp(http), ct);
            return Results.NoContent();
        }).AddEndpointFilter<PasswordChangedFilter>();
    }

    private static string? ClientIp(HttpContext http) => http.Connection.RemoteIpAddress?.ToString();
}
