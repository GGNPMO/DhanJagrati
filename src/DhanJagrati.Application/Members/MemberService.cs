namespace DhanJagrati.Application.Members;

/// <summary>LOAN MASTER > Customer use cases. Works on the signed-in user's branch.</summary>
public sealed class MemberService(IMemberRepository members, IUnitOfWork uow, INumberSeries numbers, IUserContext user, IClock clock, IFileStore files)
{
    public Task<IReadOnlyList<MemberListItem>> SearchAsync(string? search, CancellationToken ct) =>
        members.SearchAsync(user.BranchId, Text.Clean(search), ct);

    public Task<MemberDetail?> GetAsync(int id, CancellationToken ct) => members.GetAsync(user.BranchId, id, ct);

    public Task<MemberSummary?> FindByNumberAsync(string memberNo, CancellationToken ct) =>
        members.FindByNumberAsync(memberNo.Trim().ToUpperInvariant(), ct);

    public Task<int?> NavigateAsync(Navigate direction, string? from, CancellationToken ct) =>
        members.NavigateAsync(user.BranchId, direction, from, ct);

    /// <summary>Early warning while typing: other members (any branch) already holding this Aadhaar / PAN.</summary>
    public Task<IReadOnlyList<DuplicateMember>> FindDuplicatesAsync(string? aadhaarNo, string? panNo, int? excludeId, CancellationToken ct)
    {
        var aadhaar = MemberValidator.NormalizeAadhaar(aadhaarNo);
        var pan = MemberValidator.NormalizePan(panNo);
        return aadhaar is null && pan is null
            ? Task.FromResult<IReadOnlyList<DuplicateMember>>([])
            : members.FindDuplicatesAsync(aadhaar, pan, excludeId, ct);
    }

    public async Task<int> CreateAsync(MemberInput input, CancellationToken ct)
    {
        input.RegistrationDate ??= user.BusinessDate;
        await ValidateAsync(input, null, ct);
        await using var tx = await uow.BeginAsync(ct);
        var id = await members.AddAsync(await numbers.NextAsync("MEMBER", 0, ct), user.BranchId, user.UserId, input, ct);
        await tx.CommitAsync(ct);
        return id;
    }

    public async Task<bool> UpdateAsync(int id, MemberInput input, CancellationToken ct)
    {
        await ValidateAsync(input, id, ct);
        return await members.UpdateAsync(user.BranchId, user.UserId, id, input, ct);
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct)
    {
        var photo = await members.GetImagePathAsync(user.BranchId, id, MemberImage.Photo, ct);
        var signature = await members.GetImagePathAsync(user.BranchId, id, MemberImage.Signature, ct);
        switch (await members.DeleteAsync(user.BranchId, id, ct))
        {
            case DeleteOutcome.NotFound:
                return false;
            case DeleteOutcome.InUse:
                throw new DomainException("This member has loans, accounts or references and cannot be deleted. Mark it inactive instead.", 409);
        }
        files.Delete(photo);
        files.Delete(signature);
        return true;
    }

    public async Task<StoredFile?> OpenImageAsync(int id, MemberImage image, CancellationToken ct) =>
        files.Open(await members.GetImagePathAsync(user.BranchId, id, image, ct));

    /// <summary>Replaces the photo or signature; a new image needs verification again. False when the member is not found.</summary>
    public async Task<bool> UploadImageAsync(int id, MemberImage image, Stream content, long length, CancellationToken ct)
    {
        if (await members.GetAsync(user.BranchId, id, ct) is null) return false;
        var path = await files.SaveImageAsync(content, length, $"members/{id}", image == MemberImage.Signature ? "signature" : "photo", ct);
        var (found, previous) = await members.SetImagePathAsync(user.BranchId, id, image, path, user.UserId, ct);
        files.Delete(found ? previous : path);
        return found;
    }

    /// <summary>"Photo/Sign Verify". False when photo and signature are not both uploaded.</summary>
    public Task<bool> SetPhotoVerifiedAsync(int id, bool verified, CancellationToken ct) =>
        members.SetPhotoVerifiedAsync(user.BranchId, id, verified, user.UserId, ct);

    private async Task ValidateAsync(MemberInput input, int? selfId, CancellationToken ct)
    {
        MemberValidator.Normalize(input);
        var v = MemberValidator.Validate(input, clock.Today);
        if (!v.HasErrors)
        {
            var refs = await members.CheckReferencesAsync(user.BranchId, input, selfId, ct);
            if (!refs.RefMemberExists) v.Add("refMemberNo", "Reference member not found.");
            if (!refs.GroupInBranch) v.Add("groupId", "Group does not belong to this branch.");
            if (!refs.GuardianRelationValid) v.Add("guardianRelationId", "Choose S/O, W/O or D/O.");

            foreach (var d in await members.FindDuplicatesAsync(input.AadhaarNo, input.PanNo, selfId, ct))
                v.Add(d.Field, d.Message);
        }
        v.ThrowIfAny();
    }
}
