import { Modal } from '@/UI/Modal/Modal'
import { useNetworkStatus } from '@/hooks/useNetworkStatus'
import { Button } from '@/UI/Button/Button'
import type { ParkingPlace } from '@/entities/parking'
import styles from './dialogs.module.scss'

export function ReleasePlaceDialog({
  place,
  onClose,
  onConfirm,
}: {
  place: ParkingPlace
  onClose: () => void
  onConfirm: () => void
}) {
  const offline = useNetworkStatus()
  return (
    <Modal title={`Место №${place.number} занято`} onClose={onClose}>
      <p className={styles.employee}>
        {place.employee?.name ?? 'Сотрудник'}
        <br />
        ID {place.employee?.id ?? '—'}
      </p>
      {offline && <p>Отправим отметку об освобождении места, когда появится связь.</p>}
      <Button variant="danger" onClick={onConfirm}>
        Освободить место
      </Button>
      <Button variant="secondary" onClick={onClose}>
        Отмена
      </Button>
    </Modal>
  )
}
