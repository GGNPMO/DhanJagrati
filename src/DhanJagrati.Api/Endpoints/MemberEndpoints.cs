using DhanJagrati.Api.Hosting;
using DhanJagrati.Application.Common;
using DhanJagrati.Application.Members;

namespace DhanJagrati.Api.Endpoints;

/// <summary>LOAN MASTER > Customer (Member Master Information). HTTP mapping only; rules live in <see cref="MemberService"/>.</summary>
public static class MemberEndpoints
{
    private static readonly string[] EditRoles = ["ADMIN", "MANAGER", "OPERATOR"];
    private static readonly string[] ManagerRoles = ["ADMIN", "MANAGER"];

    public static void MapMemberEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/members").WithTags("Members").RequireAuthorization().AddEndpointFilter<PasswordChangedFilter>();

        g.MapGet("", (string? search, MemberService members, CancellationToken ct) => members.SearchAsync(search, ct));

        g.MapGet("/{id:int}", async (int id, MemberService members, CancellationToken ct) =>
            await members.GetAsync(id, ct) is { } m ? Results.Ok(m) : Results.NotFound());

        g.MapGet("/lookup", async (string memberNo, MemberService members, CancellationToken ct) =>
            await members.FindByNumberAsync(memberNo, ct) is { } m ? Results.Ok(m) : Results.NotFound());

        g.MapGet("/duplicates", (string? aadhaarNo, string? panNo, int? excludeId, MemberService members, CancellationToken ct) =>
            members.FindDuplicatesAsync(aadhaarNo, panNo, excludeId, ct));

        g.MapGet("/navigate", async (Navigate direction, string? from, MemberService members, CancellationToken ct) =>
            await members.NavigateAsync(direction, from, ct) is { } id ? Results.Ok(new { id }) : Results.NotFound());

        g.MapPost("", async (MemberInput input, MemberService members, CancellationToken ct) =>
        {
            var id = await members.CreateAsync(input, ct);
            return Results.Created($"/api/members/{id}", new { id });
        }).AddEndpointFilter(new RoleFilter(EditRoles));

        g.MapPut("/{id:int}", async (int id, MemberInput input, MemberService members, CancellationToken ct) =>
            await members.UpdateAsync(id, input, ct) ? Results.NoContent() : Results.NotFound())
            .AddEndpointFilter(new RoleFilter(EditRoles));

        g.MapDelete("/{id:int}", async (int id, MemberService members, CancellationToken ct) =>
            await members.DeleteAsync(id, ct) ? Results.NoContent() : Results.NotFound())
            .AddEndpointFilter(new RoleFilter(ManagerRoles));

        // ---- Photo / signature ("Photo/Sign Verify") ----
        g.MapGet("/{id:int}/image/{kind}", async (int id, string kind, MemberService members, CancellationToken ct) =>
        {
            if (ParseKind(kind) is not { } image) return Results.NotFound();
            return await members.OpenImageAsync(id, image, ct) is { } f ? Results.File(f.FullPath, f.ContentType) : Results.NotFound();
        });

        g.MapPost("/{id:int}/image/{kind}", async (int id, string kind, IFormFile file, MemberService members, CancellationToken ct) =>
        {
            if (ParseKind(kind) is not { } image) return Results.NotFound();
            await using var content = file.OpenReadStream();
            return await members.UploadImageAsync(id, image, content, file.Length, ct) ? Results.NoContent() : Results.NotFound();
        }).AddEndpointFilter(new RoleFilter(EditRoles)).DisableAntiforgery();

        g.MapPost("/{id:int}/verify-photo", async (int id, VerifyRequest body, MemberService members, CancellationToken ct) =>
            await members.SetPhotoVerifiedAsync(id, body.Verified, ct)
                ? Results.NoContent()
                : Results.Problem(title: "Upload both photo and signature before verifying.", statusCode: 400))
            .AddEndpointFilter(new RoleFilter(ManagerRoles));
    }

    public sealed record VerifyRequest(bool Verified);

    private static MemberImage? ParseKind(string kind) => kind.ToLowerInvariant() switch
    {
        "photo" => MemberImage.Photo,
        "signature" => MemberImage.Signature,
        _ => null
    };
}
