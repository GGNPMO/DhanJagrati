using DhanJagrati.Application.Abstractions;
using Microsoft.AspNetCore.Identity;

namespace DhanJagrati.Api.Hosting;

/// <summary><see cref="IPasswordHasher"/> on ASP.NET Core Identity's PBKDF2 hasher.</summary>
public sealed class IdentityPasswordHasher : Application.Abstractions.IPasswordHasher
{
    private sealed class Account;
    private static readonly PasswordHasher<Account> Hasher = new();

    public string Hash(string password) => Hasher.HashPassword(new Account(), password);

    public PasswordCheck Verify(string hash, string password) => Hasher.VerifyHashedPassword(new Account(), hash, password) switch
    {
        PasswordVerificationResult.Success => PasswordCheck.Success,
        PasswordVerificationResult.SuccessRehashNeeded => PasswordCheck.SuccessRehashNeeded,
        _ => PasswordCheck.Failed
    };
}
