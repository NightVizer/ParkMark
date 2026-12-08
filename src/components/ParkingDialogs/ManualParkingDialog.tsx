import { Modal } from '@/UI/Modal/Modal'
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
  return (
    <Modal title={`Вы заняли место №${place.number}?`} onClose={onClose}>
      <p className={styles.muted}>
        {place.floor} этаж · {placeDescriptions[place.kind].title.toLowerCase()}
      </p>
      <Button onClick={onConfirm}>Подтвердить занятие</Button>
      <Button variant="secondary" onClick={onClose}>
        Отмена
      </Button>
    </Modal>
  )
}
