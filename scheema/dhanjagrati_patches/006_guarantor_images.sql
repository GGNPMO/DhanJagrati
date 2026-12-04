/* =====================================================================================
   DhanJagrati  -  Patch 006  (Loan application: guarantor photo and signature)
   -------------------------------------------------------------------------------------
   loan.LoanGuarantor.PhotoPath / SignaturePath : relative paths of the uploaded images
   (stored outside the web root, served only through the authorised loan endpoints).

       sqlcmd -S <server> -d DhanJagrati -U <login> -C -b -I -i scheema\dhanjagrati_patches\006_guarantor_images.sql
   ===================================================================================== */

USE DhanJagrati;
GO
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF NOT EXISTS (SELECT 1 FROM sec.SchemaVersion WHERE Version = '005')
BEGIN
    RAISERROR('Patch 005 must be applied before patch 006.', 16, 1);
    SET NOEXEC ON;
END
GO

IF EXISTS (SELECT 1 FROM sec.SchemaVersion WHERE Version = '006')
BEGIN
    PRINT 'Patch 006 already applied - skipping.';
    SET NOEXEC ON;
END
GO

BEGIN TRANSACTION;
GO

ALTER TABLE loan.LoanGuarantor ADD
    PhotoPath       NVARCHAR(400)   NULL,
    SignaturePath   NVARCHAR(400)   NULL;
GO

INSERT sec.SchemaVersion (Version, Description) VALUES ('006', N'Loan guarantor photo and signature');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
