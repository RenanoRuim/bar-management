import { useState, type FormEvent } from 'react'
import { Button } from './Button'
import { Dialog } from './Dialog'
import { FormField } from './FormField'

export interface ReasonDialogProps {
  open: boolean
  title: string
  description?: string
  label: string
  placeholder?: string
  confirmLabel: string
  tone?: 'primary' | 'danger'
  busy?: boolean
  /** Erro externo da operação, exibido dentro do diálogo. */
  error?: string
  /** Mínimo de caracteres (após trim) para liberar a confirmação. */
  minLength?: number
  onConfirm: (reason: string) => void
  onClose: () => void
}

/**
 * Diálogo para ações que exigem justificativa auditável.
 *
 * O motivo é apenas transportado para o chamador; nenhuma regra da API é
 * reimplementada aqui. O formulário só é montado com o diálogo aberto, então
 * cada abertura começa com o campo vazio.
 */
export function ReasonDialog({
  open,
  title,
  description,
  label,
  placeholder,
  confirmLabel,
  tone = 'primary',
  busy = false,
  error,
  minLength = 3,
  onConfirm,
  onClose,
}: ReasonDialogProps) {
  return (
    <Dialog
      open={open}
      title={title}
      onClose={busy ? () => undefined : onClose}
    >
      {description && <p className="dialog-text">{description}</p>}
      <ReasonForm
        label={label}
        placeholder={placeholder}
        confirmLabel={confirmLabel}
        tone={tone}
        busy={busy}
        error={error}
        minLength={minLength}
        onConfirm={onConfirm}
        onClose={onClose}
      />
    </Dialog>
  )
}

type ReasonFormProps = Pick<
  ReasonDialogProps,
  | 'label'
  | 'placeholder'
  | 'confirmLabel'
  | 'tone'
  | 'busy'
  | 'error'
  | 'minLength'
  | 'onConfirm'
  | 'onClose'
>

function ReasonForm({
  label,
  placeholder,
  confirmLabel,
  tone = 'primary',
  busy = false,
  error,
  minLength = 3,
  onConfirm,
  onClose,
}: ReasonFormProps) {
  const [reason, setReason] = useState('')
  const [invalid, setInvalid] = useState('')

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const trimmed = reason.trim()
    if (trimmed.length < minLength) {
      setInvalid(`Informe ao menos ${minLength} caracteres.`)
      return
    }
    setInvalid('')
    onConfirm(trimmed)
  }

  return (
    <form onSubmit={handleSubmit}>
      <FormField
        id="motivo"
        label={label}
        error={invalid || undefined}
      >
        <textarea
          className="input"
          value={reason}
          placeholder={placeholder}
          onChange={(event) => {
            setReason(event.target.value)
            if (invalid) setInvalid('')
          }}
          rows={4}
          maxLength={500}
          required
        />
      </FormField>
      {error && (
        <p className="field-error" role="alert">
          {error}
        </p>
      )}
      <div className="dialog-actions">
        <Button variant="ghost" onClick={onClose} disabled={busy}>
          Cancelar
        </Button>
        <Button
          type="submit"
          variant={tone === 'danger' ? 'danger' : 'forest'}
          disabled={busy}
        >
          {busy ? 'Processando…' : confirmLabel}
        </Button>
      </div>
    </form>
  )
}
