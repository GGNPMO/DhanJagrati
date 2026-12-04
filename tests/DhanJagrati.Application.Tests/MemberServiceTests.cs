using DhanJagrati.Application.Abstractions;
using DhanJagrati.Application.Common;
using DhanJagrati.Application.Members;
using DhanJagrati.Domain.Common;

namespace DhanJagrati.Application.Tests;

/// <summary>Member use cases tested without a database (in-memory repository).</summary>
public class MemberServiceTests
{
    private static readonly DateOnly Today = new(2026, 12, 4);

    private sealed class FakeUser : IUserContext
    {
        public int UserId => 7;
        public string UserName => "TESTER";
        public string RoleCode => "OPERATOR";
        public int BranchId => 1;
        public DateOnly BusinessDate => new(2026, 12, 1);
    }

    private sealed class FakeClock : IClock
    {
        public DateOnly Today => MemberServiceTests.Today;
    }

    private sealed class FakeFiles : IFileStore
    {
        public List<string> Deleted { get; } = [];
        public Task<string> SaveImageAsync(Stream content, long length, string folder, string prefix, CancellationToken ct) =>
            Task.FromResult($"{folder}/{prefix}.jpg");
        public StoredFile? Open(string? relativePath) => null;
        public void Delete(string? relativePath) { if (relativePath is not null) Deleted.Add(relativePath); }
    }

    private sealed class FakeUnitOfWork : IUnitOfWork, INumberSeries, ITransactionScope
    {
        public Task<ITransactionScope> BeginAsync(CancellationToken ct) => Task.FromResult<ITransactionScope>(this);
        public Task CommitAsync(CancellationToken ct) => Task.CompletedTask;
        public Task RollbackAsync(CancellationToken ct) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        public Task<string> NextAsync(string seriesKey, int branchId, CancellationToken ct) => Task.FromResult("M000000042");
    }

    private sealed class FakeMembers : IMemberRepository
    {
        public List<DuplicateMember> Duplicates { get; } = [];
        public MemberInput? Added { get; private set; }
        public DeleteOutcome DeleteResult { get; set; } = DeleteOutcome.Deleted;

        public Task<IReadOnlyList<MemberListItem>> SearchAsync(int branchId, string? term, CancellationToken ct) => Task.FromResult<IReadOnlyList<MemberListItem>>([]);
        public Task<MemberDetail?> GetAsync(int branchId, int id, CancellationToken ct) => Task.FromResult<MemberDetail?>(new MemberDetail { Id = id });
        public Task<MemberSummary?> FindByNumberAsync(string memberNo, CancellationToken ct) => Task.FromResult<MemberSummary?>(null);
        public Task<int?> NavigateAsync(int branchId, Navigate direction, string? fromMemberNo, CancellationToken ct) => Task.FromResult<int?>(null);
        public Task<IReadOnlyList<DuplicateMember>> FindDuplicatesAsync(string? aadhaarNo, string? panNo, int? excludeId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<DuplicateMember>>(Duplicates.Where(d => d.MemberId != excludeId).ToList());
        public Task<MemberReferenceCheck> CheckReferencesAsync(int branchId, MemberInput input, int? selfId, CancellationToken ct) =>
            Task.FromResult(new MemberReferenceCheck(true, true, true));
        public Task<int> AddAsync(string memberNo, int branchId, int userId, MemberInput input, CancellationToken ct) { Added = input; return Task.FromResult(42); }
        public Task<bool> UpdateAsync(int branchId, int userId, int id, MemberInput input, CancellationToken ct) => Task.FromResult(true);
        public Task<DeleteOutcome> DeleteAsync(int branchId, int id, CancellationToken ct) => Task.FromResult(DeleteResult);
        public Task<string?> GetImagePathAsync(int branchId, int id, MemberImage image, CancellationToken ct) =>
            Task.FromResult<string?>(image == MemberImage.Photo ? "members/1/photo.jpg" : null);
        public Task<(bool Found, string? Previous)> SetImagePathAsync(int branchId, int id, MemberImage image, string path, int userId, CancellationToken ct) =>
            Task.FromResult((true, (string?)"old.jpg"));
        public Task<bool> SetPhotoVerifiedAsync(int branchId, int id, bool verified, int userId, CancellationToken ct) => Task.FromResult(true);
    }

    private static (MemberService Service, FakeMembers Repo, FakeFiles Files) Create()
    {
        var repo = new FakeMembers();
        var files = new FakeFiles();
        return (new MemberService(repo, new FakeUnitOfWork(), new FakeUnitOfWork(), new FakeUser(), new FakeClock(), files), repo, files);
    }

    private static MemberInput Valid() => new()
    {
        MemberName = " ram kumar ", Gender = "m", AddressLine = "Agra", SocialCategory = "obc",
        AadhaarNo = "2104 9529 9885", PanNo = "abcde1234f", DateOfBirth = new DateOnly(1990, 5, 10),
        IdentityProofType = "AADHAAR", AddressProofType = "ELECTRICITY_BILL"
    };

    private static async Task<IReadOnlyDictionary<string, string[]>> Errors(Func<Task> action) =>
        (await Assert.ThrowsAsync<ValidationFailedException>(action)).Errors;

    [Fact]
    public async Task Create_normalises_and_defaults_registration_date_to_business_date()
    {
        var (service, repo, _) = Create();
        Assert.Equal(42, await service.CreateAsync(Valid(), default));
        Assert.Equal("RAM KUMAR", repo.Added!.MemberName);
        Assert.Equal("210495299885", repo.Added.AadhaarNo);
        Assert.Equal("ABCDE1234F", repo.Added.PanNo);
        Assert.Equal(new DateOnly(2026, 12, 1), repo.Added.RegistrationDate);
    }

    [Fact]
    public async Task Create_rejects_aadhaar_registered_to_another_member()
    {
        var (service, repo, _) = Create();
        repo.Duplicates.Add(new DuplicateMember { Field = "aadhaarNo", MemberId = 5, MemberNo = "M000000005", MemberName = "SITA", BranchName = "AGRA" });
        var errors = await Errors(() => service.CreateAsync(Valid(), default));
        Assert.Contains("M000000005 - SITA (AGRA branch)", errors["aadhaarNo"][0]);
        Assert.Null(repo.Added);
    }

    [Fact]
    public async Task Update_ignores_the_member_itself_when_checking_duplicates()
    {
        var (service, repo, _) = Create();
        repo.Duplicates.Add(new DuplicateMember { Field = "panNo", MemberId = 5, MemberNo = "M000000005" });
        var input = Valid();
        input.RegistrationDate = new DateOnly(2026, 1, 1);
        Assert.True(await service.UpdateAsync(5, input, default));
    }

    [Fact]
    public async Task Address_and_identity_proof_must_be_two_different_documents()
    {
        var (service, _, _) = Create();
        var input = Valid();
        input.AddressProofType = "AADHAAR";
        Assert.True((await Errors(() => service.CreateAsync(input, default))).ContainsKey("identityProofType"));
    }

    [Fact]
    public async Task Aadhaar_proof_needs_the_aadhaar_number()
    {
        var (service, _, _) = Create();
        var input = Valid();
        input.AadhaarNo = null;
        Assert.True((await Errors(() => service.CreateAsync(input, default))).ContainsKey("aadhaarNo"));
    }

    [Fact]
    public async Task Member_must_be_adult_and_mobile_two_must_be_a_mobile_number()
    {
        var (service, _, _) = Create();
        var input = Valid();
        input.DateOfBirth = Today.AddYears(-17);
        input.PhoneNo = "0562-123456";
        var errors = await Errors(() => service.CreateAsync(input, default));
        Assert.True(errors.ContainsKey("dateOfBirth"));
        Assert.True(errors.ContainsKey("phoneNo"));
    }

    [Fact]
    public async Task Delete_of_member_in_use_is_refused_and_keeps_files()
    {
        var (service, repo, files) = Create();
        repo.DeleteResult = DeleteOutcome.InUse;
        var error = await Assert.ThrowsAsync<DomainException>(() => service.DeleteAsync(1, default));
        Assert.Equal(409, error.StatusCode);
        Assert.Empty(files.Deleted);
    }

    [Fact]
    public async Task Delete_removes_stored_images()
    {
        var (service, _, files) = Create();
        Assert.True(await service.DeleteAsync(1, default));
        Assert.Equal(["members/1/photo.jpg"], files.Deleted);
    }

    [Fact]
    public async Task Uploading_an_image_deletes_the_previous_file()
    {
        var (service, _, files) = Create();
        Assert.True(await service.UploadImageAsync(1, MemberImage.Photo, new MemoryStream([1]), 1, default));
        Assert.Equal(["old.jpg"], files.Deleted);
    }

    [Fact]
    public async Task Duplicate_lookup_without_numbers_does_not_query()
    {
        var (service, repo, _) = Create();
        repo.Duplicates.Add(new DuplicateMember { Field = "panNo", MemberId = 9 });
        Assert.Empty(await service.FindDuplicatesAsync(" ", null, null, default));
    }
}
