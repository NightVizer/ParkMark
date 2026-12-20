import { isManaged, placeDescriptions, statusLabels, type ParkingPlace } from '@/entities/parking'
import { getPlanNumber, parkingPlan } from '@/entities/parkingPlan'
import car from '@/UI/assets/parking/car.svg'
import charging from '@/UI/assets/parking/charging.svg'
import accessible from '@/UI/assets/parking/accessible.svg'
import styles from './ParkingSpot.module.scss'

type Props = {
  place: ParkingPlace
  mine: boolean
  selected: boolean
  highlighted: boolean
  onSelect: (place: ParkingPlace) => void
}

export function ParkingSpot({ place, mine, selected, highlighted, onSelect }: Props) {
  const { number, kind, status } = place
  const planNumber = getPlanNumber(number, place.floor)
  if (!planNumber) return null
  const { left, top, angle } = parkingPlan[planNumber - 1]
  const symbol = kind === 'accessible' ? accessible : kind === 'charging' ? charging : null
  const description = placeDescriptions[kind].title
  const label = isManaged(place) ? `${description}, ${statusLabels[status]}` : description

  return (
    <button
      type="button"
      className={styles.spot}
      style={{ left, top, transform: angle ? `rotate(${angle}deg)` : undefined }}
      data-kind={kind}
      data-status={status}
      data-mine={mine}
      data-pending={place.pendingSync}
      data-selected={selected}
      aria-current={highlighted ? 'location' : undefined}
      aria-label={`Место №${number}, ${mine ? 'Ваше место' : label}${place.pendingSync ? ', ожидает синхронизации' : ''}`}
      aria-haspopup="dialog"
      onClick={() => onSelect(place)}
    >
      <span>{String(planNumber).padStart(2, '0')}</span>
      {status === 'occupied' ? (
        <img className={styles.car} src={car} alt="" />
      ) : status === 'closed' ? (
        <span className={styles.closed}>／</span>
      ) : (
        symbol && <img className={styles.symbol} src={symbol} alt="" />
      )}
    </button>
  )
}
