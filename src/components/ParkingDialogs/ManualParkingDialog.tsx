import { Modal } from '@/UI/Modal/Modal'
import { useNetworkStatus } from '@/hooks/useNetworkStatus'
import { Button } from '@/UI/Button/Button'
import { placeDescriptions } from '@/entities/parking'
import type { ParkingPlace } from '@/entities/parking'
import styles from './dialogs.module.scss'

export function ManualParkingDialog({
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
    <Modal title={`Вы заняли место №${place.number}?`} onClose={onClose}>
      <p className={styles.muted}>
        {place.floor} этаж · {placeDescriptions[place.kind].title.toLowerCase()}
      </p>
      {offline && (
        <p>
          Карта может быть устаревшей. Убедитесь, что место свободно. Отправим отметку, когда
          появится связь.
        </p>
      )}
      <Button onClick={onConfirm}>Подтвердить занятие</Button>
      <Button variant="secondary" onClick={onClose}>
        Отмена
      </Button>
    </Modal>
  )
}
