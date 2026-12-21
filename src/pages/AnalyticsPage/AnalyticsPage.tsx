import { useEffect, useState } from 'react'
import type { ReactNode } from 'react'
import type { UseQueryResult } from '@tanstack/react-query'
import { ApiError } from '@/api/client'
import { AnalyticsFilters } from '@/components/AnalyticsFilters/AnalyticsFilters'
import { AnalyticsSummary } from '@/components/AnalyticsSummary/AnalyticsSummary'
import { OccupancyHeatmap } from '@/components/OccupancyHeatmap/OccupancyHeatmap'
import { PageHeader } from '@/components/PageHeader/PageHeader'
import {
  dateInput,
  day,
  dayLabel,
  parkingOffset,
  reportRange,
  type AnalyticsRange,
  type Filters,
} from '@/entities/analytics'
import { useAnalytics } from '@/hooks/useAnalytics'
import { Button } from '@/UI/Button/Button'
import { Card } from '@/UI/Card/Card'
import { Loader } from '@/UI/Loader/Loader'
import { Logo } from '@/UI/Logo/Logo'
import styles from './AnalyticsPage.module.scss'

function Report<T>({
  query,
  label,
  children,
}: {
  query: UseQueryResult<T>
  label: string
  children: (data: T) => ReactNode
}) {
  const forbidden = query.error instanceof ApiError && query.error.status === 403
  return (
    <Card className={styles.panel}>
      {query.isPending ? (
        <Loader label={label} />
      ) : query.isError ? (
        <div className={styles.problem} role="alert">
          <h2>{label}</h2>
          <p>
            {forbidden ? 'Нет доступа к отчёту.' : 'Не удалось загрузить данные за этот период.'}
          </p>
          {!forbidden && <Button onClick={() => void query.refetch()}>Повторить</Button>}
        </div>
      ) : (
        children(query.data)
      )}
    </Card>
  )
}

function Reports({ range, now }: { range: AnalyticsRange; now: number }) {
  const [floorId, setFloorId] = useState('')
  const { requests, occupancy } = useAnalytics(range, range.to > now)
  return (
    <>
      <Report label="Бронирования" query={requests}>
        {(stats) => <AnalyticsSummary stats={stats} />}
      </Report>
      <Report label="Загрузка по часам" query={occupancy}>
        {(floors) => (
          <OccupancyHeatmap
            key={range.from + '-' + range.to}
            floors={floors}
            floorId={floorId}
            onFloorChange={setFloorId}
            range={range}
            now={now}
          />
        )}
      </Report>
    </>
  )
}

export function AnalyticsPage() {
  const [now, setNow] = useState(Date.now)
  const [filters, setFilters] = useState<Filters>(() => ({
    period: 'week',
    from: dateInput(now - 6 * day),
    to: dateInput(now),
  }))
  useEffect(() => {
    const timer = window.setInterval(() => setNow(Date.now()), 60_000)
    return () => window.clearInterval(timer)
  }, [])
  const range = reportRange(filters, now)
  return (
    <main className={styles.page}>
      <div className={styles.content}>
        <div className={styles.top}>
          <div className={styles.brand}>
            <Logo />
            ParkMark
          </div>
          <span>Время парковки · UTC+{parkingOffset}</span>
        </div>
        <div className={styles.heading}>
          <PageHeader title="Аналитика парковки" backTo="/profile" />
          <AnalyticsFilters value={filters} today={dateInput(now)} onChange={setFilters} />
        </div>
        {typeof range === 'string' ? (
          <p className={styles.validation} role="alert">
            {range}
          </p>
        ) : (
          <>
            <p className={styles.period}>
              {dayLabel(range.from)}
              {dateInput(range.from).slice(0, 4) !== dateInput(range.to - day).slice(0, 4) &&
                ' ' + dateInput(range.from).slice(0, 4)}
              {range.to - range.from > day && ' — ' + dayLabel(range.to - day)}{' '}
              {dateInput(range.to - day).slice(0, 4)}
            </p>
            <Reports range={range} now={now} />
          </>
        )}
      </div>
    </main>
  )
}
