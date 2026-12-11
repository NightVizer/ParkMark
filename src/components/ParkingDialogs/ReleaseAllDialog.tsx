import { Modal } from '@/UI/Modal/Modal'
import { Button } from '@/UI/Button/Button'
import styles from './dialogs.module.scss'

export function ReleaseAllDialog({
  onClose,
  onConfirm,
}: {
  onClose: () => void
  onConfirm: () => void
}) {
  return (
    <Modal title="Освободить все места?" onClose={onClose}>
      <p className={styles.muted}>
        Занятые места компании будут освобождены, а брони отменены. Закрытые и неуправляемые места
        останутся без изменений.
      </p>
      <Button variant="danger" onClick={onConfirm}>
        Освободить все места
      </Button>
      <Button variant="secondary" onClick={onClose}>
        Отмена
      </Button>
    </Modal>
  )
}
