import { ApiError } from '../api/client'

export type ImageKind = 'photo' | 'signature'

/** Photo / signature chosen while adding a member; uploaded right after the member is saved. */
export interface PendingImages {
  photo: File | null
  signature: File | null
}

export const noPendingImages: PendingImages = { photo: null, signature: null }

export async function uploadMemberImage(memberId: number, kind: ImageKind, file: File) {
  const body = new FormData()
  body.append('file', file)
  const response = await fetch(`/api/members/${memberId}/image/${kind}`, {
    method: 'POST',
    body,
    credentials: 'same-origin',
    headers: { 'X-DJ-Client': 'web' },
  })
  if (!response.ok) {
    const problem = response.headers.get('content-type')?.includes('json') ? await response.json() : { title: response.statusText }
    throw new ApiError(response.status, problem)
  }
}
