import type { BookingStats } from '@/entities/analytics'
import styles from './AnalyticsSummary.module.scss'

export function AnalyticsSummary({ stats }: { stats: BookingStats }) {
  const { succeeded, refusedNoSpots } = stats
  const total = succeeded + refusedNoSpots
  return (
    <section className={styles.summary} aria-label="Бронирования по всей парковке">
      <div className={styles.title}>
        <h2>Бронирования</h2>
        <p>Вся парковка за период</p>
        {total > 0 && (
          <div className={styles.track} aria-hidden="true">
            <div style={{ width: (succeeded / total) * 100 + '%' }} />
          </div>
        )}
      </div>
      <div className={styles.success}>
        <strong>{succeeded.toLocaleString('ru-RU')}</strong>
        <span>Успешные брони</span>
      </div>
      <div className={styles.refused}>
        <strong>{refusedNoSpots.toLocaleString('ru-RU')}</strong>
        <span>Отказы «Мест нет»</span>
      </div>
    </section>
  )
}
