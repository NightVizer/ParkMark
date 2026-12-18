import { HistoryStatus } from '@/components/HistoryStatus/HistoryStatus'
import {
  describeEvent,
  historyLabel,
  type HistoryDetails,
  type HistoryUser,
} from '@/entities/history'
import styles from './HistoryEventDetails.module.scss'

const roles = { admin: 'Администратор', administrator: 'Администратор', employee: 'Сотрудник' }

function Person({ label, user }: { label: string; user: HistoryUser }) {
  return (
    <p>
      <strong>{label}</strong>
      <br />
      {user.fullName}
      <br />
      {historyLabel(user.role, roles)} · ID {user.employeeId}
    </p>
  )
}

export function HistoryEventDetails({ event }: { event: HistoryDetails }) {
  const { item, affectedUser, anonymized, refusalReasonCode } = event
  const { title, date, location, change } = describeEvent(item)
  return (
    <article className={styles.content}>
      <h2 className={styles.title}>{title}</h2>
      <time dateTime={item.createdAt} className={styles.date}>
        {date}
      </time>
      {location && <p className={styles.location}>{location}</p>}
      <HistoryStatus item={item} refusalReasonCode={refusalReasonCode} />
      <div className={styles.details}>
        {change && <p>{change}</p>}
        {item.reason && <p>Причина — {item.reason}</p>}
        {refusalReasonCode && <p>Код причины отказа — {refusalReasonCode}</p>}
        {anonymized ? (
          <p>Персональные данные обезличены.</p>
        ) : (
          <>
            {item.initiator && <Person label="Инициатор" user={item.initiator} />}
            {affectedUser && <Person label="Кого касается изменение" user={affectedUser} />}
          </>
        )}
        {(event.bookingId || event.occupancyEventId || event.resolvesHistoryId) && (
          <details className={styles.references}>
            <summary>Связанные записи</summary>
            {event.bookingId && <p>ID брони — {event.bookingId}</p>}
            {event.occupancyEventId && <p>ID события занятости — {event.occupancyEventId}</p>}
            {event.resolvesHistoryId && (
              <p>ID разрешённого конфликта — {event.resolvesHistoryId}</p>
            )}
          </details>
        )}
      </div>
    </article>
  )
}
