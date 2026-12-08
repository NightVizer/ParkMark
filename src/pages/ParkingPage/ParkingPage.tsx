import { ParkingHeader } from '@/components/ParkingHeader/ParkingHeader'
import { ParkingPlaceholder } from '@/components/ParkingPlaceholder/ParkingPlaceholder'
import { ParkingActions } from '@/components/ParkingActions/ParkingActions'
import { ParkingDialogs } from '@/components/ParkingDialogs/ParkingDialogs'
import { ParkingDemoControls } from '@/components/ParkingDemoControls/ParkingDemoControls'
import { notifications } from '@/components/NotificationCard/notifications'
import { Select } from '@/UI/Select/Select'
import { floors } from '@/entities/parkingMocks'
import { useParkingDemo } from '@/hooks/useParkingDemo'
import { useDataFreshness } from '@/hooks/useDataFreshness'
import styles from './ParkingPage.module.scss'

export function ParkingPage({ demo = false }: { demo?: boolean }) {
  const parking = useParkingDemo()
  const updatedAt = Math.max(
    ...parking.places
      .filter((place) => place.floor === parking.floor)
      .map((place) => place.updatedAt),
  )
  const freshness = useDataFreshness(updatedAt)
  return (
    <main className={styles.page}>
      <ParkingHeader hasUnread={notifications.some((notification) => notification.unread)} />
      <Select
        label="Этаж парковки"
        hideLabel
        value={parking.floor}
        onChange={(event) => parking.setFloor(Number(event.target.value))}
      >
        {floors.map((floor) => (
          <option key={floor} value={floor}>
            {floor} этаж
          </option>
        ))}
      </Select>
      <ParkingPlaceholder floor={parking.floor} />
      <p className={styles.freshness}>{freshness}</p>
      <ParkingActions parking={parking} />
      <div role="status" className={styles.notice}>
        {parking.notice}
      </div>
      {demo && <ParkingDemoControls parking={parking} />}
      <ParkingDialogs parking={parking} />
    </main>
  )
}
