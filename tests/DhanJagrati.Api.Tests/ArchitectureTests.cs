using System.Reflection;

namespace DhanJagrati.Api.Tests;

/// <summary>Guards the Clean Architecture dependency rule: dependencies point inwards only.</summary>
public class ArchitectureTests
{
    private static readonly Assembly Domain = typeof(Domain.Common.DomainException).Assembly;
    private static readonly Assembly Application = typeof(Application.DependencyInjection).Assembly;
    private static readonly Assembly Infrastructure = typeof(Infrastructure.DependencyInjection).Assembly;
    private static readonly Assembly Api = typeof(Program).Assembly;

    private static string[] References(Assembly assembly) => assembly.GetReferencedAssemblies().Select(a => a.Name!).ToArray();

    [Fact]
    public void Domain_depends_on_nothing_in_the_solution_or_on_frameworks()
    {
        var refs = References(Domain);
        Assert.DoesNotContain(refs, r => r.StartsWith("DhanJagrati.", StringComparison.Ordinal));
        Assert.DoesNotContain(refs, r => r.StartsWith("Microsoft.", StringComparison.Ordinal) || r == "Dapper");
    }

    [Fact]
    public void Application_depends_only_on_Domain()
    {
        var refs = References(Application);
        Assert.Contains("DhanJagrati.Domain", refs);
        Assert.DoesNotContain(refs, r => r is "DhanJagrati.Infrastructure" or "DhanJagrati.Api" or "Dapper");
        Assert.DoesNotContain(refs, r => r.StartsWith("Microsoft.Data", StringComparison.Ordinal) || r.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));
    }

    [Fact]
    public void Infrastructure_does_not_depend_on_the_web_host()
    {
        var refs = References(Infrastructure);
        Assert.DoesNotContain(refs, r => r == "DhanJagrati.Api" || r.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));
    }

    [Fact]
    public void Endpoints_use_application_services_not_infrastructure_types()
    {
        var endpointTypes = Api.GetTypes().Where(t => t.Namespace == "DhanJagrati.Api.Endpoints");
        var offenders =
            from type in endpointTypes
            from method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            from parameter in method.GetParameters()
            where parameter.ParameterType.Assembly == Infrastructure
            select $"{type.Name}.{method.Name}({parameter.ParameterType.Name})";
        Assert.Empty(offenders);
    }
}
