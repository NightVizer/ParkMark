import { useState } from 'react'
import type { ParkingPlace } from '@/entities/parking'
import { AdminActionDialog, type AdminDialogProps } from './AdminActionDialog'
import styles from './dialogs.module.scss'

type Props = AdminDialogProps & {
  place: ParkingPlace
  onConfirm: (reason: string, doNotAskOwner: boolean) => void
}

export function AdminReleaseDialog({ place, onConfirm, ...props }: Props) {
  const [immediate, setImmediate] = useState(false)
  return (
    <AdminActionDialog
      {...props}
      title={`Освободить место №${place.number}?`}
      confirmLabel={immediate ? 'Освободить сразу' : 'Отправить запрос'}
      danger={immediate}
      onConfirm={(reason) => onConfirm(reason, immediate)}
    >
      {place.employee && (
        <p className={styles.employee}>
          {place.employee.name}
          <br />
          ID {place.employee.id}
        </p>
      )}
      <label className={styles.check}>
        <input
          type="checkbox"
          checked={immediate}
          disabled={props.pending}
          onChange={(event) => setImmediate(event.target.checked)}
        />
        Освободить без запроса владельцу
      </label>
      <p className={styles.muted}>
        {immediate
          ? 'Убедитесь, что автомобиль уже уехал. Место освободится сразу.'
          : 'Владелец получит уведомление. Место останется занятым, пока он не подтвердит выезд.'}
      </p>
    </AdminActionDialog>
  )
}
