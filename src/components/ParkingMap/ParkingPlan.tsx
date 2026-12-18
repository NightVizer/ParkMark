import { memo } from 'react'
import type { ParkingActionsController, ParkingPlace } from '@/entities/parking'
import { ParkingSpot } from './ParkingSpot'
import outline from '@/UI/assets/parking/outline.svg'
import rooms from '@/UI/assets/parking/rooms.svg'
import ramp from '@/UI/assets/parking/ramp.svg'
import lanes from '@/UI/assets/parking/lanes.svg'
import walls from '@/UI/assets/parking/walls.svg'
import entry from '@/UI/assets/parking/entry.svg'
import barrier from '@/UI/assets/parking/barrier.svg'
import columns from '@/UI/assets/parking/columns.svg'
import styles from './ParkingPlan.module.scss'

export const ParkingPlan = memo(function ParkingPlan({
  parking,
}: {
  parking: ParkingActionsController
}) {
  const places = parking.places.filter((place) => place.floor === parking.floor)
  function selectPlace(place: ParkingPlace) {
    parking.setDialog({ type: 'info', placeId: place.id })
  }

  return (
    <>
      <div className={styles.plan} aria-hidden="true">
        <img src={outline} alt="" style={{ left: 12.38, top: 12.82 }} />
        <img src={rooms} alt="" style={{ left: 11.57, top: 56.29 }} />
        <img src={ramp} alt="" style={{ left: 339.08, top: 10.12 }} />
        <img src={lanes} alt="" style={{ left: 69.94, top: 139.5 }} />
        <img src={walls} alt="" style={{ left: 10.49, top: 10.93 }} />
        <img
          src={entry}
          alt=""
          style={{ left: 783.94, top: 33.66, transform: 'rotate(69.5deg)' }}
        />
        <img
          src={barrier}
          alt=""
          style={{ left: 352.04, top: 111.64, transform: 'rotate(90deg)' }}
        />
        <img src={columns} alt="" style={{ left: 138.7, top: 188.86 }} />
        <span style={{ left: 472.46, top: 53.74 }}>Въезд / выезд</span>
        {places.some((place) => place.kind === 'external') && (
          <span style={{ left: 370, top: 526 }}>Другие компании</span>
        )}
        {places.some((place) => place.kind === 'public') && (
          <span style={{ left: 707, top: 526 }}>Общественные места</span>
        )}
        <span className={styles.lift} style={{ left: 267.38, top: 301.24 }}>
          Лифт
        </span>
        <span className={styles.lift} style={{ left: 717.74, top: 331.48 }}>
          Лифт
        </span>
      </div>
      {places.map((place) => (
        <ParkingSpot
          key={place.id}
          place={place}
          mine={place.id === parking.ownPlace?.id}
          selected={place.id === parking.selectedPlace?.id}
          onSelect={selectPlace}
        />
      ))}
    </>
  )
})
