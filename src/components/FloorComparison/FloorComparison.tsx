import {
  dayLabel,
  hourLabel,
  loadAt,
  percentage,
  weekdayLabel,
  type FloorLoad,
} from '@/entities/analytics'
import styles from './FloorComparison.module.scss'

type Props = {
  floors: FloorLoad[]
  selected: FloorLoad[]
  date: number
  time: number
  hour: number
}

export function FloorComparison({ floors, selected, date, time, hour }: Props) {
  const load = loadAt(selected, time)
  const rate = percentage(load)
  return (
    <div className={styles.details} aria-live="polite">
      <div className={styles.summary}>
        <strong>
          {weekdayLabel(date)}, {dayLabel(date)} · {hourLabel(hour)}
          {rate !== null && ' · ' + rate + '%'}
        </strong>
        <span>
          {!load
            ? 'Нет данных за этот час'
            : rate === null
              ? 'Нет учитываемых мест'
              : 'Занято ' +
                load.occupied +
                ' из ' +
                (load.occupied + load.available) +
                ' · Свободно ' +
                load.available}
        </span>
      </div>
      <div className={styles.floors}>
        {floors.map((floor) => {
          const percent = percentage(floor.buckets.get(time))
          return (
            <div key={floor.id}>
              <div className={styles.caption}>
                <span>{floor.number} этаж</span>
                <b>{percent === null ? '—' : percent + '%'}</b>
              </div>
              <div className={styles.track} aria-hidden="true">
                <div style={{ width: (percent ?? 0) + '%' }} />
              </div>
            </div>
          )
        })}
      </div>
    </div>
  )
}
