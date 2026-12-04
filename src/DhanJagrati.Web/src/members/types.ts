export interface MemberDetail {
  id: number
  memberNo: string
  branchId: number
  branchName: string
  fileNo: string | null
  aadhaarNo: string | null
  registrationDate: string
  salutationId: number | null
  memberName: string
  guardianRelationId: number | null
  guardianName: string | null
  motherName: string | null
  gender: string
  religionId: number | null
  dateOfBirth: string | null
  monthlyIncome: number | null
  maritalStatus: string | null
  isSeniorCitizen: boolean
  isHandicapped: boolean
  isSpecialCategory: boolean
  occupationId: number | null
  panNo: string | null
  bankId: number | null
  ifscCode: string | null
  bankAccountNo: string | null
  addressLine: string
  permanentAddress: string | null
  villageId: number | null
  cityId: number | null
  stateId: number | null
  countryId: number | null
  pinCode: string | null
  mobileNo: string | null
  phoneNo: string | null
  email: string | null
  passportNo: string | null
  nomineeName: string | null
  nomineeGuardianName: string | null
  nomineeDob: string | null
  nomineeRelationId: number | null
  refMemberNo: string | null
  kycAadhaar: boolean
  kycVoterId: boolean
  kycDrivingLicense: boolean
  kycOtherProof: boolean
  idProofNo: string | null
  groupId: number | null
  designationId: number | null
  hasPhoto: boolean
  hasSignature: boolean
  isPhotoVerified: boolean
  isActive: boolean
  socialCategory: 'GENERAL' | 'OBC' | 'SC_ST' | null
  addressProofType: string | null
  addressProofNo: string | null
  identityProofType: string | null
}

/** Another member already registered with the same Aadhaar / PAN. */
export interface DuplicateMember {
  field: 'aadhaarNo' | 'panNo'
  memberId: number
  memberNo: string
  memberName: string
  branchName: string
}

/** Documents listed on the application form ("Documents Required: any two of the following"). */
export const kycDocumentChoices = [
  { value: 'PAN', label: 'PAN Card' },
  { value: 'VOTER_ID', label: 'Voter ID Card' },
  { value: 'AADHAAR', label: 'Aadhaar Card' },
  { value: 'GRAM_PRADHAN', label: 'Gram Pradhan Certificate (address)' },
  { value: 'KISAN_PASSBOOK', label: 'Kisan Pass Book' },
  { value: 'ARMS_LICENCE', label: 'Arms Licence' },
  { value: 'ELECTRICITY_BILL', label: 'Electricity Bill' },
  { value: 'RATION_CARD', label: 'Ration Card (with photo)' },
  { value: 'DRIVING_LICENCE', label: 'Driving Licence' },
  { value: 'PASSPORT', label: 'Passport' },
  { value: 'BANK_PASSBOOK', label: 'Bank Pass Book (with photo)' },
  { value: 'OTHER', label: 'Other' },
]

export interface MemberListItem {
  id: number
  memberNo: string
  fileNo: string | null
  memberName: string
  guardianName: string | null
  mobileNo: string | null
  aadhaarNo: string | null
  registrationDate: string
  isActive: boolean
}

export interface MemberSummary {
  id: number
  memberNo: string
  branchId: number
  memberName: string
  guardianName: string | null
  gender: string
  dateOfBirth: string | null
  addressLine: string
  cityId: number | null
  stateId: number | null
  countryId: number | null
  pinCode: string | null
  mobileNo: string | null
  email: string | null
  isActive: boolean
  hasPhoto: boolean
  hasSignature: boolean
}
