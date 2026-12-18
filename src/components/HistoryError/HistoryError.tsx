import { ApiError, apiErrorMessage } from '@/api/client'
import { Button } from '@/UI/Button/Button'

export function HistoryError({
  error,
  onRetry,
  pending,
}: {
  error: unknown
  onRetry: () => void
  pending: boolean
}) {
  if (error instanceof ApiError && error.status === 404)
    return <p role="alert">Запись истории не найдена.</p>

  return (
    <>
      <p role="alert">{apiErrorMessage(error)}</p>
      <Button variant="secondary" onClick={onRetry} disabled={pending}>
        {pending ? 'Загружаем…' : 'Повторить'}
      </Button>
    </>
  )
}
