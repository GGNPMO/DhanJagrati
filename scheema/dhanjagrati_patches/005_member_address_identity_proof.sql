/* =====================================================================================
   DhanJagrati  -  Patch 005  (Customer screen corrections, round 2)
   -------------------------------------------------------------------------------------
   KYC on the customer screen is now two drop-downs, both chosen from the application
   form's document list ("Documents Required: any two of the following"):
       Address proof  -> loan.Member.AddressProofType + AddressProofNo
       Identity proof -> loan.Member.IdentityProofType + IdProofNo (existing column)
   The documents recorded by patch 004 (loan.MemberKycDocument) are carried over and
   that table is dropped.

       sqlcmd -S <server> -d DhanJagrati -U <login> -C -b -I -i scheema\dhanjagrati_patches\005_member_address_identity_proof.sql
   ===================================================================================== */

USE DhanJagrati;
GO
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF NOT EXISTS (SELECT 1 FROM sec.SchemaVersion WHERE Version = '004')
BEGIN
    RAISERROR('Patch 004 must be applied before patch 005.', 16, 1);
    SET NOEXEC ON;
END
GO

IF EXISTS (SELECT 1 FROM sec.SchemaVersion WHERE Version = '005')
BEGIN
    PRINT 'Patch 005 already applied - skipping.';
    SET NOEXEC ON;
END
GO

BEGIN TRANSACTION;
GO

ALTER TABLE loan.Member ADD
    AddressProofType  VARCHAR(20) NULL
        CONSTRAINT CK_Member_AddressProofType CHECK (AddressProofType IN
            ('PAN', 'VOTER_ID', 'AADHAAR', 'GRAM_PRADHAN', 'KISAN_PASSBOOK', 'ARMS_LICENCE',
             'ELECTRICITY_BILL', 'RATION_CARD', 'DRIVING_LICENCE', 'PASSPORT', 'BANK_PASSBOOK', 'OTHER')),
    AddressProofNo    VARCHAR(30) NULL,
    IdentityProofType VARCHAR(20) NULL
        CONSTRAINT CK_Member_IdentityProofType CHECK (IdentityProofType IN
            ('PAN', 'VOTER_ID', 'AADHAAR', 'GRAM_PRADHAN', 'KISAN_PASSBOOK', 'ARMS_LICENCE',
             'ELECTRICITY_BILL', 'RATION_CARD', 'DRIVING_LICENCE', 'PASSPORT', 'BANK_PASSBOOK', 'OTHER'));
GO

/* Carry over: identity proof = first document ticked, address proof = the next one. */
WITH ranked AS (
    SELECT MemberId, DocumentCode,
           ROW_NUMBER() OVER (PARTITION BY MemberId ORDER BY
               CASE DocumentCode WHEN 'AADHAAR' THEN 1 WHEN 'VOTER_ID' THEN 2 WHEN 'PAN' THEN 3 WHEN 'DRIVING_LICENCE' THEN 4 ELSE 9 END,
               DocumentCode) AS rn
    FROM loan.MemberKycDocument
)
UPDATE m
SET IdentityProofType = i.DocumentCode,
    AddressProofType  = a.DocumentCode
FROM loan.Member m
JOIN ranked i ON i.MemberId = m.MemberId AND i.rn = 1
LEFT JOIN ranked a ON a.MemberId = m.MemberId AND a.rn = 2;
GO

DROP TABLE loan.MemberKycDocument;
GO

INSERT sec.SchemaVersion (Version, Description) VALUES ('005', N'Member address / identity proof (replaces MemberKycDocument)');
GO

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
