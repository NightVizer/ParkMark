import { useState } from 'react'
import { Modal } from '@/UI/Modal/Modal'
import { Button } from '@/UI/Button/Button'
import type { ParkingPlace } from '@/entities/parking'
import styles from './dialogs.module.scss'

export function ClosePlaceDialog({
  place,
  onClose,
  onConfirm,
}: {
  place: ParkingPlace
  onClose: () => void
  onConfirm: (reason: string) => void
}) {
  const [reason, setReason] = useState('')
  return (
    <Modal title={`Закрыть место №${place.number}?`} onClose={onClose} compact>
      <p className={styles.muted}>
        Место станет временно недоступным. Причина будет сохранена в истории.
      </p>
      <form
        className={styles.form}
        onSubmit={(event) => {
          event.preventDefault()
          if (reason.trim()) onConfirm(reason.trim())
        }}
      >
        <label className={styles.reason}>
          Причина закрытия *
          <textarea
            required
            value={reason}
            onChange={(event) => setReason(event.target.value)}
            placeholder="Например, технические работы"
            maxLength={1000}
          />
        </label>
        <p className={styles.muted}>* Обязательное поле</p>
        <Button type="submit" variant="danger" disabled={!reason.trim()}>
          Закрыть место
        </Button>
        <Button variant="secondary" onClick={onClose}>
          Отмена
        </Button>
      </form>
    </Modal>
  )
}
