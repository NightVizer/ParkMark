import { useState, type ReactNode } from 'react'
import { Button } from '@/UI/Button/Button'
import { Modal } from '@/UI/Modal/Modal'
import styles from './dialogs.module.scss'

export type AdminDialogProps = {
  onClose: () => void
  pending?: boolean
  error?: string
}

type Props = AdminDialogProps & {
  title: string
  children: ReactNode
  confirmLabel: string
  onConfirm: (reason: string) => void
  danger?: boolean
  disabled?: boolean
}

export function AdminActionDialog({
  title,
  children,
  confirmLabel,
  onConfirm,
  onClose,
  danger,
  disabled,
  pending,
  error,
}: Props) {
  const [reason, setReason] = useState('')
  const canSubmit = !disabled && !pending && Boolean(reason.trim())

  return (
    <Modal title={title} onClose={onClose} compact>
      <form
        className={styles.adminForm}
        aria-busy={pending}
        onSubmit={(event) => {
          event.preventDefault()
          if (canSubmit) onConfirm(reason.trim())
        }}
      >
        {children}
        <label className={styles.reason}>
          Причина
          <textarea
            required
            disabled={pending}
            value={reason}
            onChange={(event) => setReason(event.target.value)}
            placeholder="Укажите причину для истории действий"
            maxLength={1000}
            rows={2}
          />
        </label>
        {error && (
          <p className={styles.error} role="alert">
            {error}
          </p>
        )}
        <div className={styles.buttons}>
          <Button type="submit" variant={danger ? 'danger' : 'primary'} disabled={!canSubmit}>
            {pending ? 'Отправляем…' : confirmLabel}
          </Button>
          <Button variant="secondary" onClick={onClose} disabled={pending}>
            Отмена
          </Button>
        </div>
      </form>
    </Modal>
  )
}
