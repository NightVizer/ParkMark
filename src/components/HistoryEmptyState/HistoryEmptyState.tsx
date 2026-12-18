import styles from './HistoryEmptyState.module.scss'

export function HistoryEmptyState() {
  return (
    <section className={styles.empty} role="status">
      <h2 className={styles.emptyTitle}>События не найдены</h2>
      <p className={styles.emptyText}>Попробуйте другой период, этаж или поисковый запрос.</p>
    </section>
  )
}
