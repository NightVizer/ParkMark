import { useNavigate, useParams } from 'react-router'
import { Button } from '@/UI/Button/Button'
import { ApiError, apiErrorMessage } from '@/api/client'
import { formatNotificationDate } from '@/entities/notification'
import { useNotification } from '@/hooks/useNotifications'
import { PageHeader } from '@/components/PageHeader/PageHeader'
import { MoveRequestActions } from '@/components/MoveRequestActions/MoveRequestActions'
import styles from './NotificationDetailPage.module.scss'

export function NotificationDetailPage() {
  const { notificationId = '' } = useParams()
  const navigate = useNavigate()
  const { query, readFailed, retryRead } = useNotification(notificationId)
  const notification = query.data
  const isMoveRequest = notification?.type === 'MoveRequested'
  const notFound = query.error instanceof ApiError && query.error.status === 404

  return (
    <main className={styles.page}>
      <PageHeader title="Уведомление" backTo="/notifications" />
      {query.isPending && <p role="status">Загружаем уведомление…</p>}
      {query.isError && (
        <>
          <p role="alert">{notFound ? 'Уведомление не найдено' : apiErrorMessage(query.error)}</p>
          {!notFound && <Button onClick={() => void query.refetch()}>Повторить</Button>}
        </>
      )}
      {notification && !notFound && (
        <article className={styles.content}>
          <h2 className={styles.title}>{notification.title}</h2>
          <p className={styles.date}>{formatNotificationDate(notification.createdAt)}</p>
          {notification.spot && (
            <p className={styles.location}>
              Место №{notification.spot.number} · {notification.spot.floorNumber} этаж
            </p>
          )}
          <div className={styles.details}>
            <p>{notification.body}</p>
            {notification.reason && <p>Причина: {notification.reason}</p>}
          </div>
          {isMoveRequest && notification.spot?.spotId && (
            <MoveRequestActions
              key={notification.id}
              notificationId={notification.id}
              spotId={notification.spot.spotId}
              number={notification.spot.number}
            />
          )}
        </article>
      )}
      {readFailed && notification?.unread && !notFound && (
        <>
          <p role="alert">Не удалось отметить уведомление прочитанным.</p>
          <Button variant="secondary" onClick={retryRead}>
            Повторить
          </Button>
        </>
      )}
      <div className={styles.actions}>
        {notification && !notFound && (
          <Button
            className={styles.mapButton}
            variant={isMoveRequest ? 'secondary' : 'primary'}
            onClick={() =>
              void navigate('/parking', { state: { notificationSpot: notification.spot } })
            }
          >
            Открыть карту
          </Button>
        )}
        <Button
          className={styles.listButton}
          onClick={() => void navigate('/notifications', { replace: true })}
        >
          К уведомлениям
        </Button>
      </div>
    </main>
  )
}
