import { Select } from '@/UI/Select/Select'
import { TextField } from '@/UI/TextField/TextField'
import { periods, type Filters } from '@/entities/analytics'
import styles from './AnalyticsFilters.module.scss'

type Props = { value: Filters; today: string; onChange: (filters: Filters) => void }

export function AnalyticsFilters({ value, today, onChange }: Props) {
  return (
    <div className={styles.filters}>
      <Select
        label="Период отчёта"
        hideLabel
        value={value.period}
        onChange={(event) =>
          onChange({ ...value, period: event.target.value as Filters['period'] })
        }
      >
        {Object.entries(periods).map(([key, label]) => (
          <option key={key} value={key}>
            {label}
          </option>
        ))}
      </Select>
      {value.period === 'custom' && (
        <div className={styles.dates}>
          <TextField
            type="date"
            label="С даты"
            max={today}
            value={value.from}
            onChange={(event) => onChange({ ...value, from: event.target.value })}
          />
          <TextField
            type="date"
            label="По дату"
            max={today}
            min={value.from || undefined}
            value={value.to}
            onChange={(event) => onChange({ ...value, to: event.target.value })}
          />
        </div>
      )}
    </div>
  )
}
