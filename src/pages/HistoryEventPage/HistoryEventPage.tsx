import { Navigate, useNavigate, useParams } from 'react-router'
import { Button } from '@/UI/Button/Button'
import { PageHeader } from '@/components/PageHeader/PageHeader'
import { historyEvents } from '@/pages/HistoryPage/historyEvents'
import styles from './HistoryEventPage.module.scss'

export function HistoryEventPage() {
  const { eventId } = useParams()
  const navigate = useNavigate()
  const event = historyEvents.find((item) => item.id === eventId)

  if (!event) {
    return <Navigate to="/history" replace />
  }

  return (
    <main className={styles.page}>
      <PageHeader title="Событие" onBack={() => void navigate('/history')} />
      <article className={styles.content}>
        <h2 className={styles.title}>{event.title}</h2>
        <p className={styles.date}>{event.date}</p>
        <p className={styles.location}>
          {event.floor} этаж · место №{event.place}
        </p>
        <div className={styles.details}>
          <p>
            Статус: {event.fromStatus} → {event.toStatus}
            <br />
              Причина: {event.detailReason}.
          </p>
          <p>
            Инициатор
            <br />
            {event.initiator}
            <br />
              Администратор · ID {event.employeeId}
          </p>
          <p>
            Сотрудник
            <br />
              {event.subject} · ID {event.subjectId}
          </p>
          <p>Изменение подтверждено сервером.</p>
        </div>
      </article>
      <Button className={styles.backButton} onClick={() => void navigate('/history')}>
        К истории действий
      </Button>
    </main>
  )
}
