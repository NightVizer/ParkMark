import { Link } from 'react-router'
import { HistoryStatus } from '@/components/HistoryStatus/HistoryStatus'
import { describeEvent, type HistoryItem } from '@/entities/history'
import styles from './HistoryEventCard.module.scss'

export function HistoryEventCard({ item }: { item: HistoryItem }) {
  const { title, date, location, change } = describeEvent(item)
  return (
    <Link className={styles.event} to={encodeURIComponent(item.id)} state={{ fromHistory: true }}>
      <span className={styles.eventMeta}>
        <time dateTime={item.createdAt}>{date}</time>
        {location && ' · ' + location}
      </span>
      <span className={styles.eventTitle}>{title}</span>
      <HistoryStatus item={item} />
      {change && <span className={styles.status}>{change}</span>}
      {item.initiator && (
        <span className={styles.eventDetails}>
          Инициатор — {item.initiator.fullName} · ID {item.initiator.employeeId}
        </span>
      )}
      {item.reason && <span className={styles.eventDetails}>Причина — {item.reason}</span>}
    </Link>
  )
}
