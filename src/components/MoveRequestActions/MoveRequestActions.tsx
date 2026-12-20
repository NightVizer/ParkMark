import { useState } from 'react'
import { apiErrorMessage } from '@/api/client'
import { useMoveRequest } from '@/hooks/useMoveRequest'
import { useNetworkStatus } from '@/hooks/useNetworkStatus'
import { Button } from '@/UI/Button/Button'
import { Loader } from '@/UI/Loader/Loader'
import { Modal } from '@/UI/Modal/Modal'
import styles from './MoveRequestActions.module.scss'

const resultLabels = {
  Accepted: 'Место освобождено',
  Declined: 'Вы отказались освободить место',
  Expired: 'Запрос больше не актуален',
}

type MoveRequestActionsProps = {
  notificationId: string
  spotId: string
  number: string
}

export function MoveRequestActions({ notificationId, spotId, number }: MoveRequestActionsProps) {
  const [confirming, setConfirming] = useState(false)
  const { request, answer } = useMoveRequest(notificationId, spotId)
  const offline = useNetworkStatus()
  const requestStatus = answer.data ?? request.data

  if (requestStatus && requestStatus !== 'Pending')
    return (
      <div role="status" className={styles.result} data-status={requestStatus}>
        {requestStatus === 'Accepted' && <span aria-hidden="true">✓ </span>}
        {resultLabels[requestStatus]}
      </div>
    )

  if (offline)
    return (
      <p role="status" className={styles.result}>
        Ответить можно после восстановления связи.
      </p>
    )
  if (request.isPending) return <Loader label="Проверка запроса" />
  if (request.isError && !request.data)
    return (
      <div className={styles.actions}>
        <p role="alert" className={styles.error}>
          {apiErrorMessage(request.error)}
        </p>
        <Button variant="secondary" onClick={() => void request.refetch()}>
          Повторить
        </Button>
      </div>
    )

  function submit(willMove: boolean) {
    if (answer.isPending) return
    setConfirming(false)
    answer.mutate(willMove)
  }

  return (
    <div className={styles.actions} aria-busy={answer.isPending}>
      {answer.isError && (
        <p role="alert" className={styles.error}>
          {apiErrorMessage(answer.error)}
        </p>
      )}
      <Button onClick={() => setConfirming(true)} disabled={answer.isPending}>
        {answer.isPending && answer.variables ? 'Освобождаем место…' : 'Освободить место'}
      </Button>
      <Button variant="secondary" onClick={() => submit(false)} disabled={answer.isPending}>
        {answer.isPending && !answer.variables ? 'Отправляем ответ…' : 'Не могу освободить'}
      </Button>
      {confirming && (
        <Modal title={`Освободить место №${number}?`} onClose={() => setConfirming(false)} compact>
          <p>
            Убедитесь, что вы уже убрали машину. После подтверждения место сразу станет доступно
            другим сотрудникам.
          </p>
          <Button onClick={() => submit(true)}>Освободить место</Button>
          <Button variant="secondary" onClick={() => setConfirming(false)}>
            Отмена
          </Button>
        </Modal>
      )}
    </div>
  )
}
