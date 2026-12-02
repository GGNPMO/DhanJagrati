import { Badge, Button, FileButton, Group, Image, SimpleGrid, Stack, Text } from '@mantine/core'
import { notifications } from '@mantine/notifications'
import { IconUpload } from '@tabler/icons-react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useEffect, useMemo, useState } from 'react'
import { api, errorMessage } from '../api/client'
import { Section } from '../components/Section'
import { uploadMemberImage, type ImageKind, type PendingImages } from './memberImages'
import type { MemberDetail } from './types'

const labels: Record<ImageKind, string> = { photo: 'Customer Photo', signature: 'Customer Signature' }
const heights: Record<ImageKind, number> = { photo: 140, signature: 70 }

/** Local preview of a file that is not uploaded yet. */
function FilePreview({ file, kind }: { file: File; kind: ImageKind }) {
  const url = useMemo(() => URL.createObjectURL(file), [file])
  useEffect(() => () => URL.revokeObjectURL(url), [url])
  return <Image src={url} h={heights[kind]} w="auto" fit="contain" radius="sm" />
}

function Slot(props: { kind: ImageKind; preview: React.ReactNode; canBrowse: boolean; loading?: boolean; onFile: (file: File) => void }) {
  const { kind, preview, canBrowse, loading, onFile } = props
  return (
    <Stack gap={6} align="center">
      <Text size="sm" fw={500}>
        {labels[kind]}
      </Text>
      {preview ?? (
        <Text size="xs" c="dimmed" h={heights[kind]}>
          Not uploaded
        </Text>
      )}
      {canBrowse && (
        <FileButton accept="image/jpeg,image/png" onChange={(file) => file && onFile(file)}>
          {(p) => (
            <Button {...p} size="xs" variant="light" leftSection={<IconUpload size={14} />} loading={loading}>
              Browse
            </Button>
          )}
        </FileButton>
      )}
    </Stack>
  )
}

const hint = (
  <Text size="xs" c="dimmed" mt="xs">
    JPEG or PNG, up to 1 MB.
  </Text>
)

/** New member: pick photo / signature now, they are uploaded after Save. */
export function PendingPhotoPanel({ value, onChange, disabled }: { value: PendingImages; onChange: (v: PendingImages) => void; disabled: boolean }) {
  const slot = (kind: ImageKind) => (
    <Slot
      kind={kind}
      canBrowse={!disabled}
      preview={value[kind] ? <FilePreview file={value[kind]} kind={kind} /> : null}
      onFile={(file) => onChange({ ...value, [kind]: file })}
    />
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
    <Slot
      kind={kind}
      canBrowse={canEdit}
      loading={uploadImage.isPending && uploadImage.variables?.kind === kind}
      preview={present ? <Image src={`/api/members/${member.id}/image/${kind}?v=${version}`} h={heights[kind]} w="auto" fit="contain" radius="sm" /> : null}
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
