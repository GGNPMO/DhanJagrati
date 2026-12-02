import { Checkbox, NumberInput, Select, Textarea, TextInput } from '@mantine/core'
import { DateInput } from '@mantine/dates'
import { useState, type ReactNode } from 'react'
import { formatDate } from './format'
import { parseTypedDate } from './formValues'
import { Controller, type Control, type FieldValues, type Path } from 'react-hook-form'
import type { MasterRow } from '../api/types'
import type { Choice } from '../masters/types'
import { useLookup } from '../masters/useLookup'

/** react-hook-form bound Mantine inputs used by the record screens (Member, Employee, ...). */

interface BaseProps<T extends FieldValues> {
  control: Control<T>
  name: Path<T>
  label: string
  required?: boolean
  disabled?: boolean
  description?: ReactNode
}

const requiredRule = (required?: boolean) => ({ required: required ? 'Required' : false })

export function TextField<T extends FieldValues>(
  props: BaseProps<T> & { maxLength?: number; placeholder?: string; multiline?: boolean; onBlurValue?: (value: string) => void },
) {
  const { control, name, label, required, disabled, description, maxLength, placeholder, multiline, onBlurValue } = props
  return (
    <Controller
      control={control}
      name={name}
      rules={requiredRule(required)}
      render={({ field, fieldState }) => {
        const common = {
          label,
          withAsterisk: required,
          disabled,
          description,
          maxLength,
          placeholder,
          error: fieldState.error?.message,
          value: (field.value as string | null) ?? '',
          onChange: (e: { currentTarget: { value: string } }) => field.onChange(e.currentTarget.value),
          onBlur: () => {
            field.onBlur()
            onBlurValue?.(String(field.value ?? ''))
          },
        }
        return multiline ? <Textarea {...common} autosize minRows={2} maxRows={4} /> : <TextInput {...common} />
      }}
    />
  )
}

export function NumberField<T extends FieldValues>(props: BaseProps<T> & { min?: number; max?: number; decimals?: number }) {
  const { control, name, label, required, disabled, description, min, max, decimals = 2 } = props
  return (
    <Controller
      control={control}
      name={name}
      rules={requiredRule(required)}
      render={({ field, fieldState }) => (
        <NumberInput
          label={label}
          withAsterisk={required}
          disabled={disabled}
          description={description}
          error={fieldState.error?.message}
          value={(field.value as number | string | null) ?? ''}
          onChange={field.onChange}
          onBlur={field.onBlur}
          min={min}
          max={max}
          decimalScale={decimals}
          allowDecimal={decimals > 0}
          thousandSeparator={decimals > 0 ? ',' : undefined}
        />
      )}
    />
  )
}

/**
 * Date picker that also accepts typed dates (16/11/2003, 16-11-2003, 16-Nov-2003 ...).
 * Text that is not a real date, or is outside min/max, is reported under the field.
 */
export function DateField<T extends FieldValues>(props: BaseProps<T> & { maxDate?: string; minDate?: string }) {
  const { control, name, label, required, disabled, description, maxDate, minDate } = props
  const [typedError, setTypedError] = useState<string | null>(null)
  return (
    <Controller
      control={control}
      name={name}
      rules={requiredRule(required)}
      render={({ field, fieldState }) => (
        <DateInput
          label={label}
          withAsterisk={required}
          disabled={disabled}
          description={description}
          placeholder="DD/MM/YYYY"
          error={typedError ?? fieldState.error?.message}
          value={(field.value as string | null) ?? null}
          onChange={(value) => {
            setTypedError(null)
            field.onChange(value)
          }}
          onBlur={(e) => {
            field.onBlur()
            const text = e.currentTarget.value.trim()
            if (!text) return setTypedError(null)
            const parsed = parseTypedDate(text)
            if (!parsed) setTypedError('Enter a valid date as DD/MM/YYYY')
            else if (maxDate && parsed > maxDate) setTypedError(`Date cannot be after ${formatDate(maxDate)}`)
            else if (minDate && parsed < minDate) setTypedError(`Date cannot be before ${formatDate(minDate)}`)
            else setTypedError(null)
          }}
          dateParser={(text) => parseTypedDate(text)}
          valueFormat="DD-MMM-YYYY"
          maxDate={maxDate}
          minDate={minDate}
          clearable={!required}
        />
      )}
    />
  )
}

export function SelectField<T extends FieldValues>(props: BaseProps<T> & { data: Choice[]; searchable?: boolean; placeholder?: string }) {
  const { control, name, label, required, disabled, description, data, searchable, placeholder } = props
  return (
    <Controller
      control={control}
      name={name}
      rules={requiredRule(required)}
      render={({ field, fieldState }) => (
        <Select
          label={label}
          withAsterisk={required}
          disabled={disabled}
          description={description}
          error={fieldState.error?.message}
          data={data}
          value={(field.value as string | null) ?? null}
          onChange={field.onChange}
          onBlur={field.onBlur}
          searchable={searchable}
          clearable={!required}
          placeholder={placeholder}
          nothingFoundMessage="No match"
        />
      )}
    />
  )
}

/** Select whose options come from a master table (/api/masters/{entity}). */
export function LookupField<T extends FieldValues>(
  props: BaseProps<T> & { entity: string; labelKey: string; parentValue?: string | null; filter?: (row: MasterRow) => boolean; onPicked?: () => void },
) {
  const { entity, labelKey, parentValue, filter, onPicked, ...rest } = props
  const { options, isLoading, waitingForParent } = useLookup(
    { entity, labelKey, parentField: parentValue === undefined ? undefined : '__parent__' },
    parentValue,
    filter,
  )
  return (
    <Controller
      control={rest.control}
      name={rest.name}
      rules={requiredRule(rest.required)}
      render={({ field, fieldState }) => (
        <Select
          label={rest.label}
          withAsterisk={rest.required}
          disabled={rest.disabled || waitingForParent}
          description={rest.description}
          error={fieldState.error?.message}
          data={options}
          value={(field.value as string | null) ?? null}
          onChange={(value) => {
            field.onChange(value)
            onPicked?.()
          }}
          onBlur={field.onBlur}
          searchable
          clearable={!rest.required}
          placeholder={waitingForParent ? 'Select parent first' : isLoading ? 'Loading...' : 'Select'}
          nothingFoundMessage="No match"
        />
      )}
    />
  )
}

export function CheckField<T extends FieldValues>(props: Omit<BaseProps<T>, 'required'>) {
  const { control, name, label, disabled } = props
  return (
    <Controller
      control={control}
      name={name}
      render={({ field }) => (
        <Checkbox mt={6} label={label} disabled={disabled} checked={Boolean(field.value)} onChange={(e) => field.onChange(e.currentTarget.checked)} />
      )}
    />
  )
}

