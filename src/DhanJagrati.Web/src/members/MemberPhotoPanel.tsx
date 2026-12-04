import { Badge, Button, Group, SimpleGrid, Text } from '@mantine/core'
import { notifications } from '@mantine/notifications'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { api, errorMessage } from '../api/client'
import { ImageSlot } from '../components/ImageSlot'
import { Section } from '../components/Section'
import { uploadMemberImage, type ImageKind, type PendingImages } from './memberImages'
import type { MemberDetail } from './types'

const labels: Record<ImageKind, string> = { photo: 'Customer Photo', signature: 'Customer Signature' }
const heights: Record<ImageKind, number> = { photo: 140, signature: 70 }

const hint = (
  <Text size="xs" c="dimmed" mt="xs">
    JPEG or PNG, up to 1 MB.
  </Text>
)

/** New member: pick photo / signature now, they are uploaded after Save. */
export function PendingPhotoPanel({ value, onChange, disabled }: { value: PendingImages; onChange: (v: PendingImages) => void; disabled: boolean }) {
  const slot = (kind: ImageKind) => (
    <ImageSlot label={labels[kind]} height={heights[kind]} canBrowse={!disabled} file={value[kind]} onFile={(file) => onChange({ ...value, [kind]: file })} />
  )
  return (
    <Section title="Photo / Signature">
      <SimpleGrid cols={2}>
        {slot('photo')}
        {slot('signature')}
      </SimpleGrid>
      {hint}
    </Section>
  )
}

/** Saved member: upload replaces the image straight away, plus "Photo/Sign Verify". */
export function MemberPhotoPanel({ member, canEdit, canVerify }: { member: MemberDetail; canEdit: boolean; canVerify: boolean }) {
  const client = useQueryClient()
  const [version, setVersion] = useState(() => Date.now())
  const refresh = async () => {
    setVersion(Date.now())
    await client.invalidateQueries({ queryKey: ['members', member.id] })
  }

  const uploadImage = useMutation({
    mutationFn: ({ kind, file }: { kind: ImageKind; file: File }) => uploadMemberImage(member.id, kind, file),
    onSuccess: refresh,
    onError: (e) => notifications.show({ color: 'red', title: 'Upload failed', message: errorMessage(e) }),
  })

  const verify = useMutation({
    mutationFn: (verified: boolean) => api.post(`/api/members/${member.id}/verify-photo`, { verified }),
    onSuccess: refresh,
    onError: (e) => notifications.show({ color: 'red', message: errorMessage(e) }),
  })

  const slot = (kind: ImageKind, present: boolean) => (
    <ImageSlot
      label={labels[kind]}
      height={heights[kind]}
      canBrowse={canEdit}
      loading={uploadImage.isPending && uploadImage.variables?.kind === kind}
      src={present ? `/api/members/${member.id}/image/${kind}?v=${version}` : null}
      onFile={(file) => uploadImage.mutate({ kind, file })}
    />
  )

  return (
    <Section
      title="Photo / Signature"
      right={
        <Badge color={member.isPhotoVerified ? 'green' : 'yellow'} variant="white">
          {member.isPhotoVerified ? 'Verified' : 'Not verified'}
        </Badge>
      }
    >
      <SimpleGrid cols={2}>
        {slot('photo', member.hasPhoto)}
        {slot('signature', member.hasSignature)}
      </SimpleGrid>
      <Text size="xs" c="dimmed" mt="xs">
        JPEG or PNG, up to 1 MB. Uploading a new image clears verification.
      </Text>
      {canVerify && (
        <Group justify="center" mt="sm">
          <Button
            size="xs"
            color={member.isPhotoVerified ? 'gray' : 'green'}
            disabled={!member.hasPhoto || !member.hasSignature}
            loading={verify.isPending}
            onClick={() => verify.mutate(!member.isPhotoVerified)}
          >
            {member.isPhotoVerified ? 'Remove verification' : 'Verify photo & signature'}
          </Button>
        </Group>
      )}
    </Section>
  )
}
