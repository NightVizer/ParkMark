import { Card } from '@/UI/Card/Card'
import { Loader } from '@/UI/Loader/Loader'
import styles from './ProfileInfo.module.scss'

type ProfileInfoProps = {
  fullName: string
  id: string
}

export function ProfileInfoLoader() {
  return (
    <Card className={styles.card}>
      <Loader label="Загрузка профиля" />
    </Card>
  )
}

export function ProfileInfo({ fullName, id }: ProfileInfoProps) {
  return (
    <Card className={styles.card}>
      <dl className={styles.details}>
        <div className={styles.field}>
          <dt className={styles.label}>ФИО</dt>
          <dd className={styles.value}>{fullName}</dd>
        </div>
        <div className={styles.field}>
          <dt className={styles.label}>ID</dt>
          <dd className={styles.value}>{id}</dd>
        </div>
      </dl>
    </Card>
  )
}
