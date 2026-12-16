import { useLocation, useNavigate, useParams } from 'react-router'
import { Button } from '@/UI/Button/Button'
import { HistoryError } from '@/components/HistoryError/HistoryError'
import { HistoryEventDetails } from '@/components/HistoryEventDetails/HistoryEventDetails'
import { PageHeader } from '@/components/PageHeader/PageHeader'
import { useHistoryEvent } from '@/hooks/useHistory'

export function HistoryEventPage() {
  const { eventId = '' } = useParams()
  const navigate = useNavigate()
  const location = useLocation()
  const query = useHistoryEvent(eventId)

  function backToHistory() {
    if (location.state?.fromHistory) void navigate(-1)
    else void navigate('/history', { replace: true })
  }

  return (
    <>
      <PageHeader title="Событие" onBack={backToHistory} />
      {query.isPending && (
        <p role="status">{query.isPaused ? 'Ожидаем подключения к сети…' : 'Загружаем событие…'}</p>
      )}
      {query.isError && (
        <HistoryError
          error={query.error}
          onRetry={() => void query.refetch()}
          pending={query.isFetching}
        />
      )}
      {query.isSuccess && <HistoryEventDetails event={query.data} />}
      <Button variant="secondary" onClick={backToHistory}>
        К истории действий
      </Button>
    </>
  )
}
