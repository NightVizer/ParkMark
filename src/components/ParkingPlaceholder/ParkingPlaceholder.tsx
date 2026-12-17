import styles from './ParkingPlaceholder.module.scss'

export function ParkingPlaceholder({ floor }: { floor: number | string }) {
  return (
    <section className={styles.placeholder} aria-label={`Карта парковки, ${floor} этаж`}>
      <strong>Карта парковки</strong>
      <span>{floor} этаж</span>
    </section>
  )
}
