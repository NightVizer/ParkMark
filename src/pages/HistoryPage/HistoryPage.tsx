import { useNavigate } from 'react-router'
import { Button } from '@/UI/Button/Button'
import { ApiError } from '@/api/client'
import { HistoryEmptyState } from '@/components/HistoryEmptyState/HistoryEmptyState'
import { HistoryError } from '@/components/HistoryError/HistoryError'
import { HistoryEventCard } from '@/components/HistoryEventCard/HistoryEventCard'
import { HistoryFilters } from '@/components/HistoryFilters/HistoryFilters'
import { PageHeader } from '@/components/PageHeader/PageHeader'
import { useHistoryList } from '@/hooks/useHistory'
import styles from './HistoryPage.module.scss'

export function HistoryPage() {
  const navigate = useNavigate()
  const { filters, setFilters, query, waiting, valid } = useHistoryList()
  const events = query.data?.pages.flatMap((page) => page.items) ?? []
  const forbidden = query.error instanceof ApiError && query.error.status === 403

  function retry() {
    if (query.isFetchNextPageError) void query.fetchNextPage()
    else void query.refetch()
  }

  return (
    <>
      <PageHeader title="История действий" onBack={() => void navigate('/profile')} />
      <p className={styles.description}>Изменения брони, назначений и статусов мест</p>
      <HistoryFilters filters={filters} onChange={setFilters} />

      {!valid ? (
        <p role="status">Выберите даты начала и окончания периода.</p>
      ) : waiting || query.isPending ? (
        <p role="status">{query.isPaused ? 'Ожидаем подключения к сети…' : 'Загружаем историю…'}</p>
      ) : (
        <>
          {!forbidden && events.length > 0 && (
            <section className={styles.events} aria-label="Список событий">
              {events.map((item) => (
                <HistoryEventCard key={item.id} item={item} />
              ))}
            </section>
          )}
          {query.isSuccess && !events.length && !query.hasNextPage && <HistoryEmptyState />}
          {query.isError && (
            <HistoryError error={query.error} onRetry={retry} pending={query.isFetching} />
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
        </>
      )}
    </>
  )
}
