import { Button } from '@/UI/Button/Button'
import { useBookingCountdown } from '@/hooks/useBookingCountdown'
import type { ParkingApiController } from '@/hooks/useParkingApi'
import styles from './ParkingActions.module.scss'

function formatCountdown(seconds: number) {
  const minutes = Math.floor(seconds / 60)
  return `${String(minutes).padStart(2, '0')}:${String(seconds % 60).padStart(2, '0')}`
}

export function BookingActions({ parking }: { parking: ParkingApiController }) {
  const seconds = useBookingCountdown(parking.bookingDeadline)
  const canExtend = parking.extensionOffered && seconds !== 0
  const pending = parking.bookingActionPending

  return (
    <>
      <h2>{canExtend ? 'Продлить бронь?' : 'Место забронировано'}</h2>
      <p>Номер места появится после нажатия «Я приехал».</p>
      {seconds !== null && (
        <div className={styles.countdown} data-offer={parking.extensionOffered}>
          <span>{parking.extensionOffered ? 'До отмены брони' : 'До окончания брони'}</span>
          <strong role="timer">{formatCountdown(seconds)}</strong>
        </div>
      )}
      {canExtend && (
        <Button onClick={parking.extend} disabled={pending}>
          {parking.extending ? 'Продлеваем…' : 'Продлить бронь'}
        </Button>
      )}
      <div className={styles.row}>
        <Button
          variant={canExtend ? 'secondary' : 'primary'}
          onClick={parking.arrive}
          disabled={pending}
        >
          Я приехал
        </Button>
        <Button
          variant="secondary"
          onClick={() => parking.setDialog({ type: 'cancelOwn' })}
          disabled={pending}
        >
          Отменить бронь
        </Button>
      </div>
    </>
  )
}
