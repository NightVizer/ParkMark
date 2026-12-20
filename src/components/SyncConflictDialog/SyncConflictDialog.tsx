import { useState } from 'react'
import type { SyncIssue } from '@/entities/offline'
import { db } from '@/storage/database'
import { Modal } from '@/UI/Modal/Modal'
import { Button } from '@/UI/Button/Button'

const explanations: Record<string, string> = {
  spot_not_free: 'Место уже занято или недоступно.',
  spot_unavailable: 'Место временно закрыто.',
  already_occupying: 'За вами уже числится другое место.',
  not_your_spot: 'Место больше не числится за вами.',
  spot_not_found: 'Место не найдено на парковке.',
  spot_not_allowed: 'У вас нет доступа к этому месту.',
  forbidden: 'Недостаточно прав для этого действия.',
  booking_already_active: 'У вас уже есть активная бронь.',
  validation_failed: 'Сервер не смог обработать данные отметки.',
}

export function SyncConflictDialog({ issue }: { issue: SyncIssue }) {
  const [failed, setFailed] = useState(false)
  const conflict = issue.result === 'Conflict'
  const close = () => void db.syncResults.delete(issue.clientEventId).catch(() => setFailed(true))
  return (
    <Modal
      title={conflict ? 'Конфликт синхронизации' : 'Действие отклонено'}
      onClose={close}
      compact
    >
      <p>
        Не удалось {issue.action === 'Occupy' ? 'занять' : 'освободить'} место №{issue.number} на
        этаже {issue.floor}.{' '}
        {explanations[issue.reasonCode ?? ''] ?? 'Проверьте актуальное состояние места на карте.'}
      </p>
      {conflict && <p>Администратор уведомлён.</p>}
      {failed && <p role="alert">Не удалось закрыть уведомление. Попробуйте ещё раз.</p>}
      <Button onClick={close}>Понятно</Button>
    </Modal>
  )
}
