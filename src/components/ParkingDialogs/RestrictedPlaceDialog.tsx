import { Modal } from '@/UI/Modal/Modal'
import { Button } from '@/UI/Button/Button'
import styles from './dialogs.module.scss'

export function RestrictedPlaceDialog({
  number,
  onClose,
}: {
  number: number | string
  onClose: () => void
}) {
  return (
    <Modal title="Место с ограничением" onClose={onClose}>
      <p className={styles.muted}>
        Место №{number} предназначено для сотрудников с соответствующей меткой доступности. Выберите
        обычное место.
      </p>
      <Button onClick={onClose}>Выбрать другое место</Button>
    </Modal>
  )
}
