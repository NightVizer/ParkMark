import { Button } from '@/UI/Button/Button'
import { Card } from '@/UI/Card/Card'
import type { ParkingApiController } from '@/hooks/useParkingApi'
import { BookingActions } from './BookingActions'
import styles from './ParkingActions.module.scss'

export function ParkingActions({ parking }: { parking: ParkingApiController }) {
  const { session, ownPlace, pendingArrival } = parking
  if (pendingArrival) {
    return (
      <Card className={styles.panel}>
        <h2>
          Ваше место — №{pendingArrival.number} · {pendingArrival.floorNumber} этаж
        </h2>
        <p role="status">
          {parking.offline
            ? 'По сохранённым данным. Отправим отметку о приезде, когда появится связь.'
            : 'Ожидаем подтверждения приезда от сервера.'}
        </p>
        <p>После синхронизации место может измениться.</p>
      </Card>
    )
  }
  return (
    <Card className={styles.panel}>
      {parking.offline && session.state === 'available' && (
        <p>Бронирование доступно только онлайн.</p>
      )}
      {session.state === 'available' ? (
        <Button onClick={parking.reserve} disabled={parking.onlineOnlyDisabled}>
          Забронировать место
        </Button>
      ) : session.state === 'booked' ? (
        <BookingActions key={parking.map?.my.booking?.deadlineAt} parking={parking} />
      ) : (
        ownPlace && (
          <>
            <h2>
              Ваше место — №{ownPlace.number} · {ownPlace.floor} этаж
            </h2>
            {ownPlace.pendingSync && <p>Ожидает синхронизации</p>}
            <Button
              disabled={parking.manualDisabled}
              variant="secondary"
              onClick={() => parking.setDialog({ type: 'release', placeId: ownPlace.id })}
            >
              Освободить место
            </Button>
          </>
        )
      )}
      {parking.role === 'admin' && (
        <div className={styles.admin}>
          <Button
            disabled={parking.onlineOnlyDisabled}
            variant="secondary"
            onClick={() => parking.setDialog({ type: 'releaseAll' })}
          >
            Освободить все места
          </Button>
        </div>
      )}
    </Card>
  )
}
