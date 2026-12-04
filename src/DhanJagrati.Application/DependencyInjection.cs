using DhanJagrati.Application.Members;
using Microsoft.Extensions.DependencyInjection;

namespace DhanJagrati.Application;

public static class DependencyInjection
{
    /// <summary>Use-case services. Ports (repositories, clock, files, user) come from Infrastructure and the host.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<MemberService>();
        return services;
    }
}
