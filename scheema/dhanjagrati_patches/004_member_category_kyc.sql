/* =====================================================================================
   DhanJagrati  -  Patch 004  (Customer screen corrections)
   -------------------------------------------------------------------------------------
   A. loan.Member.SocialCategory : GENERAL / OBC / SC_ST (replaces the Senior citizen /
      Handicapped / Special check-boxes on the screen; those columns are kept for history).
   B. loan.MemberKycDocument : documents submitted from the application form
      ("Documents Required: any two of the following"), one row per document.
      Existing Aadhaar / Voter ID / Driving licence / Other flags are carried over.

       sqlcmd -S <server> -d DhanJagrati -U <login> -C -b -I -i scheema\dhanjagrati_patches\004_member_category_kyc.sql
   ===================================================================================== */

USE DhanJagrati;
GO
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF NOT EXISTS (SELECT 1 FROM sec.SchemaVersion WHERE Version = '003')
BEGIN
    RAISERROR('Patch 003 must be applied before patch 004.', 16, 1);
    SET NOEXEC ON;
END
GO

IF EXISTS (SELECT 1 FROM sec.SchemaVersion WHERE Version = '004')
BEGIN
    PRINT 'Patch 004 already applied - skipping.';
    SET NOEXEC ON;
END
GO

BEGIN TRANSACTION;
GO

ALTER TABLE loan.Member ADD
    SocialCategory VARCHAR(10) NULL
        CONSTRAINT CK_Member_SocialCategory CHECK (SocialCategory IN ('GENERAL', 'OBC', 'SC_ST'));
GO

CREATE TABLE loan.MemberKycDocument
(
    MemberId        INT          NOT NULL CONSTRAINT FK_MemberKycDocument_Member REFERENCES loan.Member(MemberId) ON DELETE CASCADE,
    DocumentCode    VARCHAR(20)  NOT NULL CONSTRAINT CK_MemberKycDocument_Code CHECK (DocumentCode IN
                    ('PAN', 'VOTER_ID', 'AADHAAR', 'GRAM_PRADHAN', 'KISAN_PASSBOOK', 'ARMS_LICENCE',
                     'ELECTRICITY_BILL', 'RATION_CARD', 'DRIVING_LICENCE', 'PASSPORT', 'BANK_PASSBOOK', 'OTHER')),
    CONSTRAINT PK_MemberKycDocument PRIMARY KEY (MemberId, DocumentCode)
);
GO

INSERT loan.MemberKycDocument (MemberId, DocumentCode)
SELECT MemberId, 'AADHAAR' FROM loan.Member WHERE KycAadhaar = 1
UNION ALL SELECT MemberId, 'VOTER_ID' FROM loan.Member WHERE KycVoterId = 1
UNION ALL SELECT MemberId, 'DRIVING_LICENCE' FROM loan.Member WHERE KycDrivingLicense = 1
UNION ALL SELECT MemberId, 'OTHER' FROM loan.Member WHERE KycOtherProof = 1;
GO

INSERT sec.SchemaVersion (Version, Description) VALUES ('004', N'Member social category and KYC document list');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
