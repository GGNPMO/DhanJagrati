import { api } from '../api/client'

export type ImageKind = 'photo' | 'signature'

/** Photo / signature chosen while adding a member; uploaded right after the member is saved. */
export interface PendingImages {
  photo: File | null
  signature: File | null
}

export const noPendingImages: PendingImages = { photo: null, signature: null }

export const uploadMemberImage = (memberId: number, kind: ImageKind, file: File) => api.upload(`/api/members/${memberId}/image/${kind}`, file)
