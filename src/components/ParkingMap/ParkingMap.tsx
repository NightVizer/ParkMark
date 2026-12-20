import { isManaged, statusLabels, type ParkingActionsController } from '@/entities/parking'
import { Button } from '@/UI/Button/Button'
import { Loader } from '@/UI/Loader/Loader'
import { Select } from '@/UI/Select/Select'
import { getPlanNumber, planHeight, planWidth } from '@/entities/parkingPlan'
import { useMapViewport } from '@/hooks/useMapViewport'
import { ParkingPlan } from './ParkingPlan'
import styles from './ParkingMap.module.scss'

export function ParkingMapLoader() {
  return (
    <div className={styles.loading}>
      <Loader label="Загрузка карты парковки" />
    </div>
  )
}

export function ParkingMap({ parking }: { parking: ParkingActionsController }) {
  const { viewport, view, zoom } = useMapViewport()
  const { x, y, scale } = view
  const places = parking.places.filter((place) => place.floor === parking.floor)
  const unmapped = places.filter((place) => !getPlanNumber(place.number, place.floor))

  return (
    <section className={styles.map} aria-label={`Карта парковки, ${parking.floor} этаж`}>
      <div className={styles.controls}>
        <Button variant="secondary" onClick={() => zoom(0)}>
          Вся схема
        </Button>
        <Button variant="secondary" aria-label="Уменьшить масштаб" onClick={() => zoom(1 / 1.5)}>
          −
        </Button>
        <Button variant="secondary" aria-label="Увеличить масштаб" onClick={() => zoom(1.5)}>
          +
        </Button>
        <output aria-label="Масштаб">{Math.round(scale * 100)}%</output>
      </div>
      <div ref={viewport} className={styles.viewport}>
        <div
          className={styles.canvas}
          style={{
            width: planWidth,
            height: planHeight,
            transform: `translate(${x}px, ${y}px) translate(-50%, -50%) scale(${scale})`,
          }}
        >
          <ParkingPlan parking={parking} />
        </div>
      </div>
      {unmapped.length > 0 && (
        <div className={styles.unmapped}>
          {unmapped.some((place) => place.id === parking.highlightedPlace?.id) && (
            <p role="status">
              Место №{parking.highlightedPlace?.number} из уведомления находится вне схемы.
            </p>
          )}
          <Select
            label="Места вне схемы"
            value=""
            onChange={(event) => parking.setDialog({ type: 'info', placeId: event.target.value })}
          >
            <option value="" disabled>
              Выберите место
            </option>
            {unmapped.map((place) => (
              <option key={place.id} value={place.id}>
                №{place.number} ·{' '}
                {isManaged(place) ? statusLabels[place.status] : 'Статус не отслеживается'}
              </option>
            ))}
          </Select>
        </div>
      )}
    </section>
  )
}
