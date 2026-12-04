namespace DhanJagrati.Application.Members;

/// <summary>Persistence port for members; implemented in Infrastructure.</summary>
public interface IMemberRepository
{
    Task<IReadOnlyList<MemberListItem>> SearchAsync(int branchId, string? term, CancellationToken ct);
    Task<MemberDetail?> GetAsync(int branchId, int id, CancellationToken ct);
    /// <summary>Any branch (an advisor may be a member of another branch).</summary>
    Task<MemberSummary?> FindByNumberAsync(string memberNo, CancellationToken ct);
    Task<int?> NavigateAsync(int branchId, Navigate direction, string? fromMemberNo, CancellationToken ct);

    /// <summary>Other members (any branch) holding this Aadhaar / PAN.</summary>
    Task<IReadOnlyList<DuplicateMember>> FindDuplicatesAsync(string? aadhaarNo, string? panNo, int? excludeId, CancellationToken ct);
    Task<MemberReferenceCheck> CheckReferencesAsync(int branchId, MemberInput input, int? selfId, CancellationToken ct);

    /// <summary>Inserts with the next member number; returns the new id.</summary>
    Task<int> AddAsync(int branchId, int userId, MemberInput input, CancellationToken ct);
    Task<bool> UpdateAsync(int branchId, int userId, int id, MemberInput input, CancellationToken ct);
    Task<DeleteOutcome> DeleteAsync(int branchId, int id, CancellationToken ct);

    Task<string?> GetImagePathAsync(int branchId, int id, MemberImage image, CancellationToken ct);
    /// <summary>Stores the new path, clears verification and returns the previous path; Found = false when the member does not exist.</summary>
    Task<(bool Found, string? Previous)> SetImagePathAsync(int branchId, int id, MemberImage image, string path, int userId, CancellationToken ct);
    /// <summary>False when the member is missing or (verifying) photo / signature are not both present.</summary>
    Task<bool> SetPhotoVerifiedAsync(int branchId, int id, bool verified, int userId, CancellationToken ct);
}
