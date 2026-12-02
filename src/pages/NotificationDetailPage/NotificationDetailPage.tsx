import { Navigate, useNavigate, useParams } from 'react-router'
import { Button } from '@/UI/Button/Button'
import { notifications } from '@/components/NotificationCard/notifications'
import { PageHeader } from '@/components/PageHeader/PageHeader'
import styles from './NotificationDetailPage.module.scss'

export function NotificationDetailPage() {
  const { notificationId } = useParams()
  const navigate = useNavigate()
  const notification = notifications.find((item) => item.id === notificationId)

  if (!notification) {
    return <Navigate to="/notifications" replace />
  }

  return (
    <main className={styles.page}>
      <PageHeader title="Уведомление" onBack={() => void navigate('/notifications')} />
      <article className={styles.content}>
        <h2 className={styles.title}>{notification.title}</h2>
        <p className={styles.date}>{notification.date}</p>
        {notification.place && (
          <p className={styles.location}>
            Место №{notification.place.number} · {notification.place.floor} этаж
          </p>
        )}
        <div className={styles.details}>
          {notification.details.map((paragraph) => (
            <p key={paragraph}>{paragraph}</p>
          ))}
        </div>
      </article>
      <div className={styles.actions}>
        <Button className={styles.mapButton} disabled title="Карта пока недоступна">
          Открыть карту
        </Button>
        <Button className={styles.listButton} onClick={() => void navigate('/notifications')}>
          К уведомлениям
        </Button>
      </div>
    </main>
  )
}
