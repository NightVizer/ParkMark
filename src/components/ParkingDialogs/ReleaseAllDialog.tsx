import { AdminActionDialog, type AdminDialogProps } from './AdminActionDialog'
import styles from './dialogs.module.scss'

type Props = AdminDialogProps & { onConfirm: (reason: string) => void }

export function ReleaseAllDialog(props: Props) {
  return (
    <AdminActionDialog
      {...props}
      title="Освободить все места?"
      confirmLabel="Освободить все места"
      danger
    >
      <p className={styles.muted}>
        Все занятые места компании на всех этажах будут освобождены. Предварительные брони
        сохранятся.
      </p>
    </AdminActionDialog>
  )
}
