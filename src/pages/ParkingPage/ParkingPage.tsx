import { useLocation, useNavigationType } from 'react-router'
import type { Notification } from '@/entities/notification'
import { ParkingHeader } from '@/components/ParkingHeader/ParkingHeader'
import { OfflineNotice } from '@/components/OfflineNotice/OfflineNotice'
import { ParkingMap, ParkingMapLoader } from '@/components/ParkingMap/ParkingMap'
import { ParkingActions } from '@/components/ParkingActions/ParkingActions'
import { ParkingApiDialogs } from '@/components/ParkingDialogs/ParkingApiDialogs'
import { useProfile } from '@/hooks/useProfile'
import { useParkingApi, type ParkingApiController } from '@/hooks/useParkingApi'
import type { Profile } from '@/entities/profile'
import { Button } from '@/UI/Button/Button'
import { Select } from '@/UI/Select/Select'
import { useAutoDismiss } from '@/hooks/useAutoDismiss'
import { useDataFreshness } from '@/hooks/useDataFreshness'
import styles from './ParkingPage.module.scss'

export function ParkingPage({ cachedOwner }: { cachedOwner?: { id: string; isAdmin: boolean } }) {
  return (
    <main className={styles.page}>
      <ParkingHeader />
      <OfflineNotice />
      {cachedOwner ? (
        <ParkingApiContent profile={cachedOwner} isAdmin={cachedOwner.isAdmin} />
      ) : (
        <ParkingContent />
      )}
    </main>
  )
}

function ParkingLoading() {
  return (
    <>
      <Select label="Этаж парковки" hideLabel disabled>
        <option>Этаж парковки</option>
      </Select>
      <ParkingMapLoader />
    </>
  )
}

function ParkingContent() {
  const { profile, isAdmin, error, retry } = useProfile()
  if (error)
    return (
      <>
        <p role="alert">{error}</p>
        <Button onClick={retry}>Повторить</Button>
      </>
    )
  if (!profile) return <ParkingLoading />

  return <ParkingApiContent key={profile.id + profile.role} profile={profile} isAdmin={isAdmin} />
}

function ParkingApiContent({
  profile,
  isAdmin,
}: {
  profile: Profile | Pick<Profile, 'id'>
  isAdmin: boolean
}) {
  const { state } = useLocation() as { state: { notificationSpot?: Notification['spot'] } | null }
  const notificationSpot = useNavigationType() === 'PUSH' ? state?.notificationSpot : undefined
  const parking = useParkingApi(profile, isAdmin, notificationSpot)
  if (parking.loading) return <ParkingLoading />
  if (parking.error || !parking.map)
    return (
      <>
        <p role="alert">{parking.error || 'Не удалось загрузить карту парковки.'}</p>
        <Button onClick={parking.retry}>Повторить</Button>
      </>
    )
  if (!parking.floors.length)
    return (
      <>
        <p role="alert">Для парковки не настроены этажи.</p>
        <Button onClick={parking.retry}>Повторить</Button>
      </>
    )

  return <ParkingContentView parking={parking} />
}

function ParkingContentView({ parking }: { parking: ParkingApiController }) {
  const { updatedAt, warning, floors: floorOptions } = parking
  const freshness = useDataFreshness(updatedAt)
  const noticeRef = useAutoDismiss(parking.notice, parking.clearNotice)
  return (
    <>
      <Select
        label="Этаж парковки"
        hideLabel
        value={String(parking.floor)}
        onChange={(event) => {
          const floor = floorOptions.find((value) => String(value) === event.target.value)
          if (floor !== undefined) parking.setFloor(floor)
        }}
      >
        {floorOptions.map((floor) => (
          <option key={String(floor)} value={String(floor)}>
            {floor} этаж
          </option>
        ))}
      </Select>
      <ParkingMap key={parking.floor} parking={parking} />
      {warning && (
        <div role="status" className={styles.notice}>
          {warning}
        </div>
      )}
      <p className={styles.freshness}>{freshness}</p>
      <ParkingActions parking={parking} />
      <div ref={noticeRef} role="status" className={styles.notice}>
        {parking.notice?.message}
      </div>
      <ParkingApiDialogs parking={parking} />
    </>
  )
}
