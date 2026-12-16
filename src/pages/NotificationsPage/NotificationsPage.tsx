import { useLocation, useNavigate } from 'react-router'
import { NotificationCard } from '@/components/NotificationCard/NotificationCard'
import { apiErrorMessage } from '@/api/client'
import { Button } from '@/UI/Button/Button'
import { useNotifications } from '@/hooks/useNotifications'
import { PageHeader } from '@/components/PageHeader/PageHeader'
import styles from './NotificationsPage.module.scss'

export function NotificationsPage() {
  const navigate = useNavigate()
  const location = useLocation()
  const query = useNotifications()
  const notifications = query.data?.pages.flatMap((page) => page.items) ?? []

  function handleBack() {
    if (location.key === 'default') {
      void navigate('/parking', { replace: true })
    } else {
      void navigate(-1)
    }
  }

  return (
    <main className={styles.page}>
      <PageHeader title="Уведомления" onBack={handleBack} />
      {query.isPending && <p role="status">Загружаем уведомления…</p>}
      {notifications.length > 0 && (
        <section className={styles.list} aria-label="Список уведомлений">
          {notifications.map((notification) => (
            <NotificationCard
              key={notification.id}
              notification={notification}
              onOpen={() =>
                void navigate(`/notifications/${encodeURIComponent(notification.id)}`, {
                  state: { fromList: true },
                })
              }
            />
          ))}
        </section>
      )}
      {query.isSuccess && !notifications.length && !query.hasNextPage && (
        <section className={styles.empty}>
          <h2 className={styles.emptyTitle}>Уведомлений пока нет</h2>
          <p className={styles.emptyText}>
            Важные сообщения о брони и назначенном месте появятся здесь.
          </p>
        </section>
      )}
      {query.isError && (
        <>
          <p role="alert">{apiErrorMessage(query.error)}</p>
          <Button
            disabled={query.isFetching}
            onClick={() => {
              if (query.isFetchNextPageError) void query.fetchNextPage()
              else void query.refetch()
            }}
          >
            Повторить
          </Button>
        </>
      )}
      {query.hasNextPage && !query.isError && (
        <Button
          variant="secondary"
          disabled={query.isFetching}
          onClick={() => void query.fetchNextPage()}
        >
          {query.isFetchingNextPage ? 'Загружаем…' : 'Показать ещё'}
        </Button>
      )}
    </main>
  )
}
