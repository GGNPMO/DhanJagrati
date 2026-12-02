/* =====================================================================================
   DhanJagrati  -  Patch 003
   -------------------------------------------------------------------------------------
   PAN number unique per member (Aadhaar is already unique via UQ_Member_Aadhaar).
   Stops with a list of members if duplicate PANs already exist, so they can be corrected first.

       sqlcmd -S <server> -d DhanJagrati -U <login> -C -b -I -i scheema\dhanjagrati_patches\003_unique_pan.sql
   ===================================================================================== */

USE DhanJagrati;
GO
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF NOT EXISTS (SELECT 1 FROM sec.SchemaVersion WHERE Version = '002')
BEGIN
    RAISERROR('Patch 002 must be applied before patch 003.', 16, 1);
    SET NOEXEC ON;
END
GO

IF EXISTS (SELECT 1 FROM sec.SchemaVersion WHERE Version = '003')
BEGIN
    PRINT 'Patch 003 already applied - skipping.';
    SET NOEXEC ON;
END
GO

IF EXISTS (SELECT PanNo FROM loan.Member WHERE PanNo IS NOT NULL GROUP BY PanNo HAVING COUNT(*) > 1)
BEGIN
    SELECT m.PanNo, m.MemberNo, m.MemberName
    FROM loan.Member m
    WHERE m.PanNo IN (SELECT PanNo FROM loan.Member WHERE PanNo IS NOT NULL GROUP BY PanNo HAVING COUNT(*) > 1)
    ORDER BY m.PanNo, m.MemberNo;
    RAISERROR('Duplicate PAN numbers exist (listed above). Correct them in the Member screen, then run this patch again.', 16, 1);
    SET NOEXEC ON;
END
GO

BEGIN TRANSACTION;
GO

CREATE UNIQUE INDEX UQ_Member_Pan ON loan.Member(PanNo) WHERE PanNo IS NOT NULL;
GO

INSERT sec.SchemaVersion (Version, Description) VALUES ('003', N'Unique PAN number per member');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
