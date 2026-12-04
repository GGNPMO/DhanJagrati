using Dapper;
using DhanJagrati.Application.Members;

namespace DhanJagrati.Infrastructure.Members;

/// <summary>SQL Server (Dapper) implementation of <see cref="IMemberRepository"/>. Property names match loan.Member columns.</summary>
public sealed class MemberRepository(DbSession db) : IMemberRepository
{
    /// <summary>Columns written from <see cref="MemberInput"/> (identifiers are code constants).</summary>
    private static readonly string[] Columns =
    [
        "FileNo", "AadhaarNo", "RegistrationDate", "SalutationId", "MemberName", "GuardianRelationId", "GuardianName",
        "MotherName", "Gender", "ReligionId", "DateOfBirth", "MonthlyIncome", "MaritalStatus", "IsSeniorCitizen",
        "IsHandicapped", "IsSpecialCategory", "OccupationId", "PanNo", "BankId", "IfscCode", "BankAccountNo",
        "AddressLine", "PermanentAddress", "VillageId", "CityId", "StateId", "CountryId", "PinCode", "MobileNo",
        "PhoneNo", "Email", "PassportNo", "NomineeName", "NomineeGuardianName", "NomineeDob", "NomineeRelationId",
        "KycAadhaar", "KycVoterId", "KycDrivingLicense", "KycOtherProof", "IdProofNo", "GroupId", "DesignationId", "IsActive", "SocialCategory",
        "AddressProofType", "AddressProofNo", "IdentityProofType"
    ];

    private const string DetailSelect = """
        SELECT m.MemberId AS Id, m.MemberNo, m.BranchId, b.BranchName, m.FileNo, m.AadhaarNo, m.RegistrationDate,
               m.SalutationId, m.MemberName, m.GuardianRelationId, m.GuardianName, m.MotherName, m.Gender, m.ReligionId,
               m.DateOfBirth, m.MonthlyIncome, m.MaritalStatus, m.IsSeniorCitizen, m.IsHandicapped, m.IsSpecialCategory,
               m.OccupationId, m.PanNo, m.BankId, m.IfscCode, m.BankAccountNo, m.AddressLine, m.PermanentAddress,
               m.VillageId, m.CityId, m.StateId, m.CountryId, m.PinCode, m.MobileNo, m.PhoneNo, m.Email, m.PassportNo,
               m.NomineeName, m.NomineeGuardianName, m.NomineeDob, m.NomineeRelationId, rm.MemberNo AS RefMemberNo,
               m.KycAadhaar, m.KycVoterId, m.KycDrivingLicense, m.KycOtherProof, m.IdProofNo, m.GroupId, m.DesignationId,
               CAST(CASE WHEN m.PhotoPath IS NULL THEN 0 ELSE 1 END AS BIT) AS HasPhoto,
               CAST(CASE WHEN m.SignaturePath IS NULL THEN 0 ELSE 1 END AS BIT) AS HasSignature,
               m.IsPhotoVerified, m.IsActive, m.SocialCategory,
               m.AddressProofType, m.AddressProofNo, m.IdentityProofType
        FROM loan.Member m
        JOIN sec.Branch b ON b.BranchId = m.BranchId
        LEFT JOIN loan.Member rm ON rm.MemberId = m.RefMemberId
        """;

    public async Task<IReadOnlyList<MemberListItem>> SearchAsync(int branchId, string? term, CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        return (await c.QueryAsync<MemberListItem>(new CommandDefinition("""
            SELECT TOP (200) m.MemberId AS Id, m.MemberNo, m.FileNo, m.MemberName, m.GuardianName, m.MobileNo,
                   m.AadhaarNo, m.RegistrationDate, m.IsActive
            FROM loan.Member m
            WHERE m.BranchId = @branchId
              AND (@term IS NULL OR m.MemberNo LIKE @like OR m.MemberName LIKE @like OR m.FileNo LIKE @like
                   OR m.MobileNo LIKE @like OR m.AadhaarNo LIKE @like)
            ORDER BY CASE WHEN @term IS NULL THEN m.MemberId END DESC, m.MemberName
            """, new { branchId, term, like = $"%{term}%" }, transaction: tx, cancellationToken: ct))).AsList();
    }

    public async Task<MemberDetail?> GetAsync(int branchId, int id, CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        return await c.QuerySingleOrDefaultAsync<MemberDetail>(new CommandDefinition(
            DetailSelect + " WHERE m.MemberId = @id AND m.BranchId = @branchId", new { id, branchId }, transaction: tx, cancellationToken: ct));
    }

    public async Task<MemberSummary?> FindByNumberAsync(string memberNo, CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        return await c.QuerySingleOrDefaultAsync<MemberSummary>(new CommandDefinition("""
            SELECT MemberId AS Id, MemberNo, BranchId, MemberName, GuardianName, Gender, DateOfBirth, AddressLine,
                   CityId, StateId, CountryId, PinCode, MobileNo, Email, IsActive
            FROM loan.Member WHERE MemberNo = @memberNo
            """, new { memberNo }, transaction: tx, cancellationToken: ct));
    }

    public async Task<int?> NavigateAsync(int branchId, Navigate direction, string? fromMemberNo, CancellationToken ct)
    {
        var sql = direction switch
        {
            Navigate.First => "SELECT TOP (1) MemberId FROM loan.Member WHERE BranchId = @branchId ORDER BY MemberNo",
            Navigate.Last => "SELECT TOP (1) MemberId FROM loan.Member WHERE BranchId = @branchId ORDER BY MemberNo DESC",
            Navigate.Next => "SELECT TOP (1) MemberId FROM loan.Member WHERE BranchId = @branchId AND MemberNo > @from ORDER BY MemberNo",
            _ => "SELECT TOP (1) MemberId FROM loan.Member WHERE BranchId = @branchId AND MemberNo < @from ORDER BY MemberNo DESC"
        };
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        return await c.ExecuteScalarAsync<int?>(new CommandDefinition(sql, new { branchId, from = fromMemberNo ?? "" }, transaction: tx, cancellationToken: ct));
    }

    public async Task<int> AddAsync(int branchId, int userId, MemberInput input, CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        await using var scope = await db.BeginAsync(ct);
            tx = db.Transaction;
        var memberNo = await SqlGuard.NextNumberAsync(c, tx, "MEMBER", 0, ct);
        var p = new DynamicParameters(input);
        p.AddDynamicParams(new { MemberNo = memberNo, BranchId = branchId, CreatedBy = userId });

        var sql = $"""
            INSERT loan.Member (MemberNo, BranchId, CreatedBy, RefMemberId, {string.Join(", ", Columns)})
            OUTPUT INSERTED.MemberId
            VALUES (@MemberNo, @BranchId, @CreatedBy,
                    (SELECT MemberId FROM loan.Member WHERE MemberNo = @RefMemberNo),
                    {string.Join(", ", Columns.Select(col => "@" + col))})
            """;
        var id = await SqlGuard.RunAsync(() => c.ExecuteScalarAsync<int>(new CommandDefinition(sql, p, transaction: tx, cancellationToken: ct)),
            DuplicateFallback);
        await scope.CommitAsync(ct);
        return id;
    }

    public async Task<bool> UpdateAsync(int branchId, int userId, int id, MemberInput input, CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        var p = new DynamicParameters(input);
        p.AddDynamicParams(new { Id = id, BranchId = branchId, ModifiedBy = userId });
        var sql = $"""
            UPDATE loan.Member
            SET {string.Join(", ", Columns.Select(col => $"{col} = @{col}"))},
                RefMemberId = (SELECT MemberId FROM loan.Member WHERE MemberNo = @RefMemberNo),
                ModifiedAt = SYSUTCDATETIME(), ModifiedBy = @ModifiedBy
            WHERE MemberId = @Id AND BranchId = @BranchId
            """;
        var updated = await SqlGuard.RunAsync(() => c.ExecuteAsync(new CommandDefinition(sql, p, transaction: tx, cancellationToken: ct)), DuplicateFallback);
        return updated > 0;
    }

    /// <summary>Only reached when two users save the same number at the same moment (unique indexes).</summary>
    private const string DuplicateFallback = "This Aadhaar or PAN number is already registered for another member.";

    public async Task<DeleteOutcome> DeleteAsync(int branchId, int id, CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        try
        {
            return await c.ExecuteAsync(new CommandDefinition(
                "DELETE FROM loan.Member WHERE MemberId = @id AND BranchId = @branchId", new { id, branchId }, transaction: tx, cancellationToken: ct)) == 1
                ? DeleteOutcome.Deleted
                : DeleteOutcome.NotFound;
        }
        catch (Microsoft.Data.SqlClient.SqlException ex) when (SqlErrors.IsForeignKeyViolation(ex))
        {
            return DeleteOutcome.InUse;
        }
    }

    private static string ImageColumn(MemberImage image) => image == MemberImage.Signature ? "SignaturePath" : "PhotoPath";

    public async Task<string?> GetImagePathAsync(int branchId, int id, MemberImage image, CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        return await c.ExecuteScalarAsync<string?>(new CommandDefinition(
            $"SELECT {ImageColumn(image)} FROM loan.Member WHERE MemberId = @id AND BranchId = @branchId",
            new { id, branchId }, transaction: tx, cancellationToken: ct));
    }

    public async Task<(bool Found, string? Previous)> SetImagePathAsync(int branchId, int id, MemberImage image, string path, int userId, CancellationToken ct)
    {
        var column = ImageColumn(image);
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        var previous = await c.QuerySingleOrDefaultAsync<FileChange>(new CommandDefinition($"""
            UPDATE loan.Member SET {column} = @path, IsPhotoVerified = 0, ModifiedAt = SYSUTCDATETIME(), ModifiedBy = @userId
            OUTPUT INSERTED.MemberId, DELETED.{column} AS OldPath
            WHERE MemberId = @id AND BranchId = @branchId
            """, new { id, branchId, path, userId }, transaction: tx, cancellationToken: ct));
        return previous is null ? (false, null) : (true, previous.OldPath);
    }

    private sealed class FileChange
    {
        public int MemberId { get; init; }
        public string? OldPath { get; init; }
    }

    public async Task<bool> SetPhotoVerifiedAsync(int branchId, int id, bool verified, int userId, CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        return await c.ExecuteAsync(new CommandDefinition("""
            UPDATE loan.Member SET IsPhotoVerified = @verified, ModifiedAt = SYSUTCDATETIME(), ModifiedBy = @userId
            WHERE MemberId = @id AND BranchId = @branchId AND (@verified = 0 OR (PhotoPath IS NOT NULL AND SignaturePath IS NOT NULL))
            """, new { id, branchId, verified, userId }, transaction: tx, cancellationToken: ct)) == 1;
    }

    public async Task<MemberReferenceCheck> CheckReferencesAsync(int branchId, MemberInput m, int? selfId, CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        var row = await c.QuerySingleAsync<ReferenceRow>(new CommandDefinition("""
            SELECT
              CAST(CASE WHEN @RefMemberNo IS NULL OR EXISTS (SELECT 1 FROM loan.Member WHERE MemberNo = @RefMemberNo
                                                         AND (@SelfId IS NULL OR MemberId <> @SelfId)) THEN 1 ELSE 0 END AS BIT) AS RefOk,
              CAST(CASE WHEN @GroupId IS NULL OR EXISTS (SELECT 1 FROM mst.MemberGroup WHERE GroupId = @GroupId AND BranchId = @BranchId) THEN 1 ELSE 0 END AS BIT) AS GroupOk,
              CAST(CASE WHEN @GuardianRelationId IS NULL OR EXISTS (SELECT 1 FROM mst.Salutation WHERE SalutationId = @GuardianRelationId AND IsRelation = 1) THEN 1 ELSE 0 END AS BIT) AS GuardianOk
            """, new { m.RefMemberNo, m.GroupId, m.GuardianRelationId, BranchId = branchId, SelfId = selfId }, transaction: tx, cancellationToken: ct));
        return new MemberReferenceCheck(row.RefOk, row.GroupOk, row.GuardianOk);
    }

    private sealed class ReferenceRow
    {
        public bool RefOk { get; init; }
        public bool GroupOk { get; init; }
        public bool GuardianOk { get; init; }
    }

    public async Task<IReadOnlyList<DuplicateMember>> FindDuplicatesAsync(string? aadhaarNo, string? panNo, int? excludeId, CancellationToken ct)
    {
        var c = await db.OpenAsync(ct);
        var tx = db.Transaction;
        var rows = await c.QueryAsync<DuplicateMember>(new CommandDefinition("""
            SELECT 'aadhaarNo' AS Field, m.MemberId, m.MemberNo, m.MemberName, b.BranchName
            FROM loan.Member m JOIN sec.Branch b ON b.BranchId = m.BranchId
            WHERE @aadhaarNo IS NOT NULL AND m.AadhaarNo = @aadhaarNo AND (@excludeId IS NULL OR m.MemberId <> @excludeId)
            UNION ALL
            SELECT 'panNo', m.MemberId, m.MemberNo, m.MemberName, b.BranchName
            FROM loan.Member m JOIN sec.Branch b ON b.BranchId = m.BranchId
            WHERE @panNo IS NOT NULL AND m.PanNo = @panNo AND (@excludeId IS NULL OR m.MemberId <> @excludeId)
            """, new { aadhaarNo, panNo, excludeId }, transaction: tx, cancellationToken: ct));
        return rows.AsList();
    }
}
