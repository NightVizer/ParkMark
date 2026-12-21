import { Fragment, useEffect, useRef, useState } from 'react'
import type { TouchEvent } from 'react'
import { FloorComparison } from '@/components/FloorComparison/FloorComparison'
import {
  day,
  dayLabel,
  hour,
  hourLabel,
  loadAt,
  percentage,
  weekdayLabel,
  type AnalyticsRange,
  type FloorLoad,
} from '@/entities/analytics'
import { Select } from '@/UI/Select/Select'
import styles from './OccupancyHeatmap.module.scss'

type Props = {
  floors: FloorLoad[]
  range: AnalyticsRange
  now: number
  floorId: string
  onFloorChange: (id: string) => void
}
const ramp = [
  '#f2f3f5',
  '#f9f4d8',
  '#fff2b9',
  '#ffed96',
  '#ffe769',
  '#ffdf40',
  '#ffcb40',
  '#ffb43f',
  '#f7a140',
  '#ef8e40',
  '#ee8343',
]

function useColumnCount() {
  const ref = useRef<HTMLDivElement>(null)
  const [columns, setColumns] = useState(5)
  useEffect(() => {
    const target = ref.current
    if (!target) return
    const observer = new ResizeObserver(([entry]) => {
      const width = entry.contentRect.width
      const max = Math.floor((width - 52) / 48)
      setColumns(width >= 1150 ? 24 : max >= 12 ? 12 : Math.max(4, max))
    })
    observer.observe(target)
    return () => observer.disconnect()
  }, [])
  return { ref, columns }
}

function Pager({
  label,
  unit,
  prev,
  next,
}: {
  label: string
  unit: string
  prev?: () => void
  next?: () => void
}) {
  return (
    <div className={styles.pager}>
      <button type="button" aria-label={'Предыдущие ' + unit} disabled={!prev} onClick={prev}>
        ‹
      </button>
      <span>{label}</span>
      <button type="button" aria-label={'Следующие ' + unit} disabled={!next} onClick={next}>
        ›
      </button>
    </div>
  )
}

function initialTime(floors: FloorLoad[], first: number, end: number) {
  let best = first
  let peak = -1
  for (let t = first; t < end; t += hour) {
    const rate = percentage(loadAt(floors, t))
    if (rate !== null && rate >= peak) {
      best = t
      peak = rate
    }
  }
  return best
}

export function OccupancyHeatmap({ floors, range, now, floorId, onFloorChange }: Props) {
  const selected = floors.find((floor) => floor.id === floorId)
  const visible = selected ? [selected] : floors
  const { ref, columns } = useColumnCount()
  const [end, setEnd] = useState(range.to)
  const first = Math.max(range.from, end - 7 * day)
  const [chosen, setChosen] = useState(() => initialTime(visible, first, Math.min(end, now + 1)))
  const [hover, setHover] = useState<number>()
  const [start, setStart] = useState<number>()
  const selectedHour = ((chosen - range.from) / hour) % 24
  const lastHour = Math.min(23, Math.floor((now - first) / hour))
  const maxStart = Math.max(0, lastHour - columns + 1)
  const startHour = Math.max(
    0,
    selectedHour - columns + 1,
    Math.min(maxStart, selectedHour, start ?? selectedHour - Math.min(3, Math.floor(columns / 2))),
  )
  const hours = Array.from({ length: columns }, (_, i) => startHour + i)
  const days = Array.from({ length: (end - first) / day }, (_, i) => first + i * day)
  const focused = hover ?? chosen
  const focusHour = ((focused - range.from) / hour) % 24
  const touch = useRef<{ x: number; y: number } | null>(null)

  function moveDays(direction: number) {
    const nextEnd = Math.min(range.to, end + direction * 7 * day)
    const nextStart = Math.max(range.from, nextEnd - 7 * day)
    setEnd(nextEnd)
    setChosen(initialTime(visible, nextStart, Math.min(nextEnd, now + 1)))
    setStart(undefined)
    setHover(undefined)
  }
  function moveHours(direction: number) {
    const nextStart = Math.max(0, Math.min(maxStart, startHour + direction * columns))
    if (nextStart === startHour) return
    const next = chosen + (nextStart - startHour) * hour
    setStart(nextStart)
    setChosen(next > now ? next - day : next)
    setHover(undefined)
  }
  function swipe(event: TouchEvent) {
    if (!touch.current) return
    const point = event.changedTouches[0]
    const dx = point.clientX - touch.current.x
    const dy = point.clientY - touch.current.y
    touch.current = null
    if (Math.abs(dx) > 45 && Math.abs(dx) > Math.abs(dy) * 1.5) moveHours(dx < 0 ? 1 : -1)
  }
  const empty = !floors.some((floor) => floor.buckets.size)
  return (
    <section aria-label="Загрузка парковки">
      <div className={styles.heading}>
        <div>
          <h2>Загрузка по часам</h2>
          <p>Доля занятых мест на начало часа</p>
        </div>
        {!empty && (
          <div className={styles.filter}>
            <Select
              label="Этаж для анализа загрузки"
              hideLabel
              value={selected?.id ?? ''}
              onChange={(event) => onFloorChange(event.target.value)}
            >
              <option value="">Все этажи</option>
              {floors.map((floor) => (
                <option key={floor.id} value={floor.id}>
                  {floor.number} этаж
                </option>
              ))}
            </Select>
          </div>
        )}
      </div>
      {empty && (
        <div className={styles.empty} role="status">
          За этот период нет данных о загрузке.
        </div>
      )}
      <div ref={ref} hidden={empty}>
        <div className={styles.tools}>
          <div className={styles.legend}>
            0% <span /> 100%
          </div>
          {range.to - range.from > 7 * day && (
            <Pager
              label={dayLabel(first) + ' — ' + dayLabel(end - day)}
              unit="дни"
              prev={first > range.from ? () => moveDays(-1) : undefined}
              next={end < range.to ? () => moveDays(1) : undefined}
            />
          )}
          {columns < 24 && (
            <Pager
              label={hourLabel(startHour) + '–' + hourLabel(startHour + columns - 1)}
              unit="часы"
              prev={startHour > 0 ? () => moveHours(-1) : undefined}
              next={startHour < maxStart ? () => moveHours(1) : undefined}
            />
          )}
        </div>
        <div
          className={styles.grid}
          style={{ gridTemplateColumns: '42px repeat(' + columns + ', minmax(0,1fr))' }}
          onTouchStart={(event) => {
            const point = event.touches[0]
            touch.current = { x: point.clientX, y: point.clientY }
          }}
          onTouchEnd={swipe}
          onMouseLeave={() => setHover(undefined)}
        >
          <span />
          {hours.map((h) => (
            <span key={h}>{hourLabel(h).slice(0, 2)}</span>
          ))}
          {days.map((date) => (
            <Fragment key={date}>
              <span className={styles.day}>
                {weekdayLabel(date)} {dayLabel(date).split(' ')[0]}
              </span>
              {hours.map((h) => {
                const time = date + h * hour
                const load = time > now ? undefined : loadAt(visible, time)
                const rate = percentage(load)
                const description =
                  time > now
                    ? 'Время ещё не наступило'
                    : !load
                      ? 'Нет данных'
                      : rate === null
                        ? 'Нет учитываемых мест'
                        : rate + '%, занято ' + load.occupied + ', свободно ' + load.available
                return (
                  <button
                    type="button"
                    key={time}
                    style={{
                      backgroundColor: rate === null ? undefined : ramp[Math.round(rate / 10)],
                    }}
                    disabled={time > now}
                    aria-label={dayLabel(date) + ', ' + hourLabel(h) + ', ' + description}
                    aria-pressed={chosen === time}
                    data-preview={hover === time}
                    onPointerEnter={(event) => {
                      if (event.pointerType === 'mouse' && time <= now) setHover(time)
                    }}
                    onPointerLeave={() => setHover(undefined)}
                    onClick={() => {
                      setStart(startHour)
                      setChosen(time)
                    }}
                  >
                    {rate === null ? '—' : rate + '%'}
                  </button>
                )
              })}
            </Fragment>
          ))}
        </div>
        <FloorComparison
          floors={floors}
          selected={visible}
          time={focused}
          date={focused - focusHour * hour}
          hour={focusHour}
        />
      </div>
    </section>
  )
}
