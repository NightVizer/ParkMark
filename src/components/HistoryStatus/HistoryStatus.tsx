import { historyCode, historyLabel, type HistoryItem } from '@/entities/history'
import styles from './HistoryStatus.module.scss'

const labels = {
  confirmed: 'Подтверждено',
  success: 'Успешно',
  applied: 'Применено',
  completed: 'Выполнено',
  pending: 'Ожидает подтверждения',
  resolved: 'Конфликт разрешён',
  cancelled: 'Отменено',
  failed: 'Ошибка',
  rejected: 'Отказ',
  denied: 'Отказ',
  refused: 'Отказ',
  conflict: 'Конфликт',
}

export function HistoryStatus({
  item,
  refusalReasonCode,
}: {
  item: HistoryItem
  refusalReasonCode?: string | null
}) {
  const status = historyCode(item.status)
  const kind = historyCode(item.detailKind)
  const refused = refusalReasonCode || ['refusal', 'rejection'].includes(kind)
  const conflict = kind === 'conflict' && status !== 'resolved'
  const value = refused ? 'refused' : conflict ? 'conflict' : item.status
  const warning = ['conflict', 'rejected', 'denied', 'refused', 'failed'].includes(
    historyCode(value),
  )
  return (
    <span className={warning ? styles.warning : styles.status}>{historyLabel(value, labels)}</span>
  )
}
