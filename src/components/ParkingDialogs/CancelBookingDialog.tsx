import { Modal } from '@/UI/Modal/Modal'
import { Button } from '@/UI/Button/Button'
import type { ParkingPlace } from '@/entities/parking'
import styles from './dialogs.module.scss'

export function CancelBookingDialog({
  place,
  offline = false,
  disabled = false,
  pending = false,
  error,
  onClose,
  onConfirm,
}: {
  place?: ParkingPlace
  offline?: boolean
  disabled?: boolean
  pending?: boolean
  error?: string
  onClose: () => void
  onConfirm: () => void
}) {
  return (
    <Modal
      title={place ? `Отменить бронь места №${place.number}?` : 'Отменить бронь?'}
      onClose={onClose}
    >
      {place ? (
        <>
          {place.employee && (
            <p className={styles.employee}>
              {place.employee.name}
              <br />
              ID {place.employee.id}
            </p>
          )}
          <p className={styles.muted}>Сотрудник получит уведомление об отмене брони.</p>
        </>
      ) : (
        <p className={styles.muted}>
          {offline
            ? 'Сохраним запрос на устройстве и отправим его, когда появится связь. До этого бронь может оставаться активной.'
            : 'Бронь будет отменена. При необходимости вы сможете забронировать место снова.'}
        </p>
      )}
      {error && (
        <p className={styles.error} role="alert">
          {error}
        </p>
      )}
      <Button variant="danger" onClick={onConfirm} disabled={disabled || pending}>
        {pending ? 'Отменяем…' : 'Отменить бронь'}
      </Button>
      <Button variant="secondary" onClick={onClose} disabled={pending}>
        {place ? 'Оставить бронь' : 'Отмена'}
      </Button>
    </Modal>
  )
}
