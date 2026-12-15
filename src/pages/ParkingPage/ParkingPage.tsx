import { ParkingHeader } from '@/components/ParkingHeader/ParkingHeader'
import { ParkingPlaceholder } from '@/components/ParkingPlaceholder/ParkingPlaceholder'
import { ParkingActions } from '@/components/ParkingActions/ParkingActions'
import { ParkingDialogs } from '@/components/ParkingDialogs/ParkingDialogs'
import { ParkingDemoControls } from '@/components/ParkingDemoControls/ParkingDemoControls'
import { notifications } from '@/components/NotificationCard/notifications'
import { useProfile } from '@/hooks/useProfile'
import type { Profile } from '@/entities/profile'
import { Button } from '@/UI/Button/Button'
import { Select } from '@/UI/Select/Select'
import { floors } from '@/entities/parkingMocks'
import { useParkingDemo } from '@/hooks/useParkingDemo'
import { useDataFreshness } from '@/hooks/useDataFreshness'
import styles from './ParkingPage.module.scss'

export function ParkingPage({ demo = false }: { demo?: boolean }) {
  const { profile, isAdmin, error, retry } = useProfile()
  if (!profile)
    return (
      <main className={styles.page}>
        <ParkingHeader hasUnread={false} />
        {error ? (
          <>
            <p role="alert">{error}</p>
            <Button onClick={retry}>Повторить</Button>
          </>
        ) : (
          <p role="status">Загружаем профиль…</p>
        )}
      </main>
    )
  return (
    <ParkingContent
      key={profile.id + profile.role}
      profile={profile}
      isAdmin={isAdmin}
      demo={demo}
    />
  )
}

function ParkingContent({
  profile,
  isAdmin,
  demo,
}: {
  profile: Profile
  isAdmin: boolean
  demo: boolean
}) {
  const parking = useParkingDemo(isAdmin ? 'admin' : 'employee', {
    id: profile.employeeId,
    name: [profile.lastName, profile.firstName, profile.middleName].filter(Boolean).join(' '),
  })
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
