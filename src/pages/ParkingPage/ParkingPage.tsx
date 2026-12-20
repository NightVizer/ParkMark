import type { ReactNode } from 'react'
import { useLocation, useNavigationType } from 'react-router'
import type { Notification } from '@/entities/notification'
import { ParkingHeader } from '@/components/ParkingHeader/ParkingHeader'
import { ParkingMap, ParkingMapLoader } from '@/components/ParkingMap/ParkingMap'
import { ParkingActions } from '@/components/ParkingActions/ParkingActions'
import { ParkingDialogs } from '@/components/ParkingDialogs/ParkingDialogs'
import { ParkingApiDialogs } from '@/components/ParkingDialogs/ParkingApiDialogs'
import { ParkingDemoControls } from '@/components/ParkingDemoControls/ParkingDemoControls'
import { useProfile } from '@/hooks/useProfile'
import { useParkingApi } from '@/hooks/useParkingApi'
import type { ParkingActionsController } from '@/entities/parking'
import type { Profile } from '@/entities/profile'
import { Button } from '@/UI/Button/Button'
import { Select } from '@/UI/Select/Select'
import { useParkingDemo } from '@/hooks/useParkingDemo'
import { useAutoDismiss } from '@/hooks/useAutoDismiss'
import { useDataFreshness } from '@/hooks/useDataFreshness'
import styles from './ParkingPage.module.scss'

export function ParkingPage({ demo = false }: { demo?: boolean }) {
  return (
    <main className={styles.page}>
      <ParkingHeader />
      <ParkingContent demo={demo} />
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

function ParkingContent({ demo }: { demo: boolean }) {
  const { profile, isAdmin, error, retry } = useProfile()
  if (error)
    return (
      <>
        <p role="alert">{error}</p>
        <Button onClick={retry}>Повторить</Button>
      </>
    )
  if (!profile) return <ParkingLoading />

  const Content = demo ? ParkingDemoContent : ParkingApiContent
  return <Content key={profile.id + profile.role} profile={profile} isAdmin={isAdmin} />
}

function ParkingDemoContent({ profile, isAdmin }: { profile: Profile; isAdmin: boolean }) {
  const parking = useParkingDemo(isAdmin ? 'admin' : 'employee', {
    id: profile.employeeId,
    tags: profile.tags,
    name: [profile.lastName, profile.firstName, profile.middleName].filter(Boolean).join(' '),
  })
  const updatedAt = Math.max(
    ...parking.places
      .filter((place) => String(place.floor) === String(parking.floor))
      .map((place) => place.updatedAt),
  )
  const floorOptions = [...new Set(parking.places.map((place) => place.floor))]
  return (
    <ParkingContentView
      parking={parking}
      updatedAt={updatedAt}
      floorOptions={floorOptions}
      demoControls={<ParkingDemoControls parking={parking} />}
      dialogs={<ParkingDialogs parking={parking} />}
    />
  )
}

function ParkingApiContent({ profile, isAdmin }: { profile: Profile; isAdmin: boolean }) {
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

  return (
    <ParkingContentView
      parking={parking}
      updatedAt={parking.updatedAt}
      warning={parking.warning}
      floorOptions={parking.floors}
      dialogs={<ParkingApiDialogs parking={parking} />}
    />
  )
}

function ParkingContentView({
  parking,
  updatedAt,
  warning,
  floorOptions,
  demoControls,
  dialogs,
}: {
  parking: ParkingActionsController
  updatedAt: number
  warning?: string
  floorOptions: (number | string)[]
  demoControls?: ReactNode
  dialogs: ReactNode
}) {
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
      {demoControls}
      {dialogs}
    </>
  )
}
