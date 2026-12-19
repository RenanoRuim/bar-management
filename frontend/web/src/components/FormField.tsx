import {
  cloneElement,
  isValidElement,
  type ReactNode,
} from 'react'
import { cx } from '../lib/cx'

interface ControlProps {
  id?: string
  className?: string
  'aria-describedby'?: string
}

export interface FormFieldProps {
  id: string
  label: string
  hint?: ReactNode
  error?: string
  children: ReactNode
}

/**
 * Associa rótulo, dica e erro a um único controle.
 *
 * O filho recebe `id`, a classe `input` e `aria-describedby` automaticamente.
 * Se o controle já tiver um `id`, ele é substituído pelo id do campo.
 */
export function FormField({
  id,
  label,
  hint,
  error,
  children,
}: FormFieldProps) {
  const hintId = hint ? `${id}-hint` : undefined
  const errorId = error ? `${id}-error` : undefined
  const describedBy = [hintId, errorId].filter(Boolean).join(' ') || undefined

  const control = isValidElement<ControlProps>(children)
    ? cloneElement(children, {
        id,
        className: cx(children.props.className, 'input'),
        'aria-describedby': describedBy,
      })
    : children

  return (
    <div className={cx('field', error && 'field-invalid')}>
      <label htmlFor={id}>{label}</label>
      {control}
      {hint && !error && (
        <p id={hintId} className="field-hint">
          {hint}
        </p>
      )}
      {error && (
        <p id={errorId} className="field-error" role="alert">
          {error}
        </p>
      )}
    </div>
  )
}
