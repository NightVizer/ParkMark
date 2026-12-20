import { Button } from '@/UI/Button/Button'
import { Modal } from '@/UI/Modal/Modal'
import { isManaged, placeDescriptions, statusLabels } from '@/entities/parking'
import type { ParkingPlace, ParkingRole } from '@/entities/parking'
import { useDataFreshness } from '@/hooks/useDataFreshness'
import styles from './dialogs.module.scss'

type Props = {
  place: ParkingPlace
  role: ParkingRole
  hasBooking?: boolean
  onClose: () => void
  onOccupyWithoutBooking?: () => void
  onAssign?: () => void
  onRelease?: () => void
  onCancel?: () => void
  onClosePlace?: () => void
  onReopen?: () => void
}
export function PlaceInfoDialog({
  place,
  role,
  hasBooking = false,
  onClose,
  onOccupyWithoutBooking,
  onAssign,
  onRelease,
  onCancel,
  onClosePlace,
  onReopen,
}: Props) {
  const freshness = useDataFreshness(place.updatedAt)
  const details = placeDescriptions[place.kind]
  const managed = isManaged(place)
  const active = place.isActive ?? place.status !== 'closed'
  return (
    <Modal title={`Место №${place.number} · ${place.floor} этаж`} onClose={onClose} compact>
      <p className={styles.status}>
        {managed ? statusLabels[place.status] : 'Статус не отслеживается'}
      </p>
      <p className={styles.muted}>{place.pendingSync ? 'Ожидает синхронизации' : freshness}</p>
      <strong>{details.title}</strong>
      <p className={styles.muted}>{details.description}</p>
      {place.reason && <p className={styles.muted}>Причина: {place.reason}</p>}
      {onOccupyWithoutBooking && (
        <Button onClick={onOccupyWithoutBooking}>
          {hasBooking || place.status === 'reserved' ? 'Занял это место' : 'Занял без брони'}
        </Button>
      )}
      {role === 'admin' && managed && (
        <>
          {place.employee && (
            <p className={styles.employee}>
              {place.employee.name}
              <br />
              ID {place.employee.id}
            </p>
          )}
          {place.status === 'free' && onAssign && (
            <Button onClick={onAssign}>Назначить место</Button>
          )}
          {(place.status === 'occupied' || (place.status === 'closed' && place.employee)) &&
            onRelease && (
              <Button variant="danger" onClick={onRelease}>
                Освободить место
              </Button>
            )}
          {place.status === 'reserved' && onCancel && (
            <Button variant="danger" onClick={onCancel}>
              Отменить бронь
            </Button>
          )}
          {!active && onReopen && <Button onClick={onReopen}>Открыть место</Button>}
          {active && onClosePlace && (
            <Button variant="danger" onClick={onClosePlace}>
              Закрыть место
            </Button>
          )}
        </>
      )}
      <Button variant="secondary" onClick={onClose}>
        {role === 'admin' ? 'Назад' : 'Закрыть'}
      </Button>
    </Modal>
  )
}
