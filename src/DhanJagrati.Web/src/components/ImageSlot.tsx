import { Button, FileButton, Image, Stack, Text } from '@mantine/core'
import { IconUpload } from '@tabler/icons-react'
import { useEffect, useMemo } from 'react'

/** Local preview of a picked file (object URL released on change / unmount). */
function FilePreview({ file, height }: { file: File; height: number }) {
  const url = useMemo(() => URL.createObjectURL(file), [file])
  useEffect(() => () => URL.revokeObjectURL(url), [url])
  return <Image src={url} h={height} w="auto" fit="contain" radius="sm" />
}

/**
 * Photo or signature box: shows a picked file, else the stored image at <c>src</c>, else "Not uploaded";
 * optional Browse button (JPEG / PNG).
 */
export function ImageSlot(props: {
  label: string
  height: number
  src?: string | null
  file?: File | null
  canBrowse?: boolean
  loading?: boolean
  onFile?: (file: File) => void
}) {
  const { label, height, src, file, canBrowse, loading, onFile } = props
  return (
    <Stack gap={6} align="center">
      <Text size="sm" fw={500}>
        {label}
      </Text>
      {file ? (
        <FilePreview file={file} height={height} />
      ) : src ? (
        <Image src={src} h={height} w="auto" fit="contain" radius="sm" />
      ) : (
        <Text size="xs" c="dimmed" h={height}>
          Not uploaded
        </Text>
      )}
      {canBrowse && onFile && (
        <FileButton accept="image/jpeg,image/png" onChange={(f) => f && onFile(f)}>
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
