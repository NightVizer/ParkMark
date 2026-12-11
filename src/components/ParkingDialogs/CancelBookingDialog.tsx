import { Modal } from '@/UI/Modal/Modal'
import { Button } from '@/UI/Button/Button'
import type { ParkingPlace } from '@/entities/parking'
import styles from './dialogs.module.scss'

export function CancelBookingDialog({
  place,
  onClose,
  onConfirm,
}: {
  place?: ParkingPlace
  onClose: () => void
  onConfirm: () => void
}) {
  return (
    <Modal
      title={place ? `Место №${place.number} забронировано` : 'Отменить бронь?'}
      onClose={onClose}
    >
      {place ? (
        <p className={styles.employee}>
          {place.employee?.name ?? 'Сотрудник'}
          <br />
          ID {place.employee?.id ?? '—'}
        </p>
      ) : (
        <p className={styles.muted}>
          Бронь будет отменена. При необходимости вы сможете забронировать место снова.
        </p>
      )}
      <Button variant="danger" onClick={onConfirm}>
        Отменить бронь
      </Button>
      <Button variant="secondary" onClick={onClose}>
        Отмена
      </Button>
    </Modal>
  )
}
