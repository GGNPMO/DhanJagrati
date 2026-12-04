using DhanJagrati.Application.Abstractions;

namespace DhanJagrati.Api.Hosting;

/// <summary><see cref="IUserContext"/> from the validated session of the current request.</summary>
public sealed class HttpUserContext(IHttpContextAccessor accessor) : IUserContext
{
    private Infrastructure.Security.SessionInfo Session =>
        (accessor.HttpContext ?? throw new InvalidOperationException("No HTTP request in progress.")).Session();

    public int UserId => Session.UserId;
    public string UserName => Session.UserName;
    public string RoleCode => Session.RoleCode;
    public int BranchId => Session.BranchId;
    public DateOnly BusinessDate => Session.BusinessDate;
}
