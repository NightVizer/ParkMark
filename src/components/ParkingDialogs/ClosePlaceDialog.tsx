import type { ParkingPlace } from '@/entities/parking'
import { AdminActionDialog, type AdminDialogProps } from './AdminActionDialog'
import styles from './dialogs.module.scss'

type Props = AdminDialogProps & {
  place: ParkingPlace
  reopen?: boolean
  onConfirm: (reason: string) => void
}

export function ClosePlaceDialog({ place, reopen = false, ...props }: Props) {
  const action = reopen ? 'Открыть место' : 'Закрыть место'
  return (
    <AdminActionDialog
      {...props}
      title={`${action} №${place.number}?`}
      confirmLabel={action}
      danger={!reopen}
    >
      <p className={styles.muted}>
        {reopen
          ? 'Место вернётся в работу. Если на нём стоит автомобиль, оно останется занятым.'
          : 'Место станет временно недоступным. Закрытие не освобождает занятое место.'}
      </p>
    </AdminActionDialog>
  )
}
