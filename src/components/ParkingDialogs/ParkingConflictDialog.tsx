import { Modal } from '@/UI/Modal/Modal'
import { Button } from '@/UI/Button/Button'
import styles from './dialogs.module.scss'

export function ParkingConflictDialog({
  number,
  manual = false,
  onClose,
}: {
  number: number | string
  manual?: boolean
  onClose: () => void
}) {
  return (
    <Modal title={manual ? 'Отметка не подтверждена' : 'Место уже занято'} onClose={onClose}>
      <p className={styles.muted}>
        {manual
          ? `Место №${number} уже занято по данным сервера. Локальная отметка не изменила состояние парковки.`
          : `Пока вы выбирали сотрудника, место №${number} занял другой пользователь. Выберите другое свободное место.`}
      </p>
      <Button onClick={onClose}>Вернуться к карте</Button>
    </Modal>
  )
}
