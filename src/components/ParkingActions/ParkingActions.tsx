import { Button } from '@/UI/Button/Button'
import { Card } from '@/UI/Card/Card'
import { Select } from '@/UI/Select/Select'
import { isManaged, statusLabels } from '@/entities/parking'
import type { ParkingActionsController } from '@/entities/parking'
import styles from './ParkingActions.module.scss'

export function ParkingActions({ parking }: { parking: ParkingActionsController }) {
  const { session, ownPlace, manualSelection, setManualSelection } = parking
  return (
    <>
      <Card className={styles.panel}>
        {manualSelection ? (
          <>
            <h2>Уже припарковались?</h2>
            <p>Выберите место, на котором стоит ваш автомобиль.</p>
            <Select
              label="Место"
              value=""
              onChange={(event) => parking.selectManual(event.target.value)}
            >
              <option value="" disabled>
                Выберите место
              </option>
              {parking.places
                .filter(
                  (place) => String(place.floor) === String(parking.floor) && isManaged(place),
                )
                .map((place) => (
                  <option key={place.id} value={place.id}>
                    №{place.number} · {statusLabels[place.status]}
                  </option>
                ))}
            </Select>
            <Button variant="secondary" onClick={() => setManualSelection(false)}>
              Отмена
            </Button>
          </>
        ) : session.state === 'available' ? (
          <Button onClick={parking.reserve}>Забронировать место</Button>
        ) : session.state === 'booked' ? (
          <>
            <h2>Место забронировано</h2>
            <p>Номер места появится после нажатия «Я приехал».</p>
            <div className={styles.row}>
              <Button onClick={parking.arrive}>Я приехал</Button>
              <Button variant="secondary" onClick={() => parking.setDialog({ type: 'cancelOwn' })}>
                Отменить бронь
              </Button>
            </div>
          </>
        ) : (
          ownPlace && (
            <>
              <h2>
                Ваше место — №{ownPlace.number} · {ownPlace.floor} этаж
              </h2>
              <Button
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
            <Button variant="secondary" onClick={() => parking.setDialog({ type: 'releaseAll' })}>
              Освободить все места
            </Button>
          </div>
        )}
      </Card>
      {!manualSelection && session.state === 'available' && parking.role === 'employee' && (
        <Button variant="secondary" onClick={() => setManualSelection(true)}>
          Я занял место без брони
        </Button>
      )}
    </>
  )
}
