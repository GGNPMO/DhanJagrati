namespace DhanJagrati.Application.Security;

public interface IBranchAccess
{
    /// <summary>Whether the user is allowed to work in / report on the branch (sec.UserBranch).</summary>
    Task<bool> CanAccessAsync(int userId, int branchId, CancellationToken ct);
}

/// <summary>Which branch a report runs for, and whether the signed-in user may see it.</summary>
public sealed class BranchAccessPolicy(IBranchAccess access, IUserContext user)
{
    /// <summary>Accounting reports: null = session branch, 0 = all branches (administrators only). Returns null for all branches.</summary>
    public async Task<int?> AccountReportBranchAsync(int? requested, CancellationToken ct)
    {
        int? branch = requested switch { null => user.BranchId, 0 => null, _ => requested };
        var allowed = branch is null ? user.IsAdmin() : await access.CanAccessAsync(user.UserId, branch.Value, ct);
        if (!allowed) throw new DomainException("You do not have access to this branch (all-branch reports are for administrators).", 403);
        return branch;
    }

    /// <summary>Per-branch reports: null / 0 = session branch; otherwise the user must have access.</summary>
    public async Task<int> SingleBranchAsync(int? requested, CancellationToken ct)
    {
        var branch = requested is null or 0 ? user.BranchId : requested.Value;
        if (!await access.CanAccessAsync(user.UserId, branch, ct)) throw new DomainException("You do not have access to this branch.", 403);
        return branch;
    }
}
