import type { ParkingController } from '@/hooks/useParkingDemo'
import { Button } from '@/UI/Button/Button'
import { planHeight, planWidth } from '@/entities/parkingPlan'
import { useMapViewport } from '@/hooks/useMapViewport'
import { ParkingPlan } from './ParkingPlan'
import styles from './ParkingMap.module.scss'

export function ParkingMap({ parking }: { parking: ParkingController }) {
  const { viewport, view, zoom } = useMapViewport()
  const { x, y, scale } = view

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
    </section>
  )
}
