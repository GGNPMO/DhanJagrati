import { notifications } from '@mantine/notifications'
import { useState } from 'react'
import { Controller, type Control, type FieldValues, type Path } from 'react-hook-form'
import { api, errorMessage } from '../api/client'
import { ImageSlot } from '../components/ImageSlot'

type Kind = 'photo' | 'signature'

const labels: Record<Kind, string> = { photo: 'Guarantor Photo', signature: 'Guarantor Signature' }
const heights: Record<Kind, number> = { photo: 110, signature: 50 }

/**
 * Guarantor photo / signature. Picking a file uploads it at once; the returned path is kept in the
 * form (guarantors.N.photoPath / signaturePath) and saved with the application.
 */
export function GuarantorImageField<T extends FieldValues>(props: { control: Control<T>; index: number; kind: Kind; loanId: number | null; disabled: boolean }) {
  const { control, index, kind, loanId, disabled } = props
  const [file, setFile] = useState<File | null>(null)
  const [uploading, setUploading] = useState(false)
  const name = `guarantors.${index}.${kind === 'photo' ? 'photoPath' : 'signaturePath'}` as Path<T>

  return (
    <Controller
      control={control}
      name={name}
      render={({ field, fieldState }) => {
        const path = (field.value as string | null) ?? ''
        // A just-uploaded file is shown from the browser; a saved one through the loan's image endpoint.
        const src = path && loanId ? `/api/loans/${loanId}/guarantor-image?path=${encodeURIComponent(path)}` : null
        return (
          <div>
            <ImageSlot
              label={labels[kind]}
              height={heights[kind]}
              file={file}
              src={src}
              canBrowse={!disabled}
              loading={uploading}
              onFile={async (picked) => {
                setUploading(true)
                try {
                  const uploaded = await api.upload<{ path: string }>(`/api/loans/guarantor-images/${kind}`, picked)
                  setFile(picked)
                  field.onChange(uploaded.path)
                } catch (error) {
                  notifications.show({ color: 'red', title: 'Upload failed', message: errorMessage(error) })
                } finally {
                  setUploading(false)
                }
              }}
            />
            {fieldState.error && (
              <div style={{ color: 'var(--mantine-color-red-6)', fontSize: 12, textAlign: 'center' }}>{fieldState.error.message}</div>
            )}
          </div>
        )
      }}
    />
  )
}
