import { Button } from '@/UI/Button/Button'
import { formatNotificationDate, type Notification } from '@/entities/notification'
import styles from './NotificationCard.module.scss'

type NotificationCardProps = {
  notification: Notification
  onOpen: () => void
}

export function NotificationCard({ notification, onOpen }: NotificationCardProps) {
  return (
    <article className={`${styles.card} ${notification.unread ? styles.unread : ''}`}>
      <p className={styles.date}>
        {formatNotificationDate(notification.createdAt)} ·{' '}
        {notification.unread ? 'Не прочитано' : 'Прочитано'}
      </p>
      <h2 className={styles.title}>{notification.title}</h2>
      <p className={styles.summary}>{notification.body}</p>
      <Button className={styles.openButton} onClick={onOpen}>
        Подробнее
      </Button>
    </article>
  )
}
