import { Button } from '@/UI/Button/Button'
import { Select } from '@/UI/Select/Select'
import { TextField } from '@/UI/TextField/TextField'
import { defaultFilters, type HistoryFiltersValue } from '@/entities/history'
import { useHistoryFloors } from '@/hooks/useHistory'
import styles from './HistoryFilters.module.scss'

type Props = {
  filters: HistoryFiltersValue
  onChange: (filters: HistoryFiltersValue) => void
}

export function HistoryFilters({ filters, onChange }: Props) {
  const floors = useHistoryFloors()
  const { period, floorId, search, from, to } = filters
  const active = period !== 'today' || floorId || search
  const missingFloor = floorId && !floors.data?.some((floor) => floor.id === floorId)

  return (
    <section className={styles.fields} aria-label="Фильтры истории">
      <div className={styles.pair}>
        <Select
          label="Период"
          hideLabel
          value={period}
          onChange={(event) =>
            onChange({ ...filters, period: event.target.value as HistoryFiltersValue['period'] })
          }
        >
          <option value="today">Сегодня</option>
          <option value="yesterday">Вчера</option>
          <option value="range">Период</option>
          <option value="all">Всё время</option>
        </Select>
        <Select
          label="Этаж"
          hideLabel
          value={floorId}
          disabled={!floors.data?.length && !floorId}
          onChange={(event) => onChange({ ...filters, floorId: event.target.value })}
        >
          <option value="">Все этажи</option>
          {missingFloor && <option value={floorId}>Выбранный этаж</option>}
          {floors.data?.map((floor) => (
            <option key={floor.id} value={floor.id}>
              {floor.number} этаж
            </option>
          ))}
        </Select>
      </div>
      {floors.isError && (
        <div className={styles.warning} role="status">
          Не удалось загрузить этажи.
          <button type="button" disabled={floors.isFetching} onClick={() => void floors.refetch()}>
            Повторить
          </button>
        </div>
      )}
      {period === 'range' && (
        <div className={styles.pair}>
          <TextField
            label="С даты"
            type="date"
            value={from}
            max={to || undefined}
            onChange={(event) => onChange({ ...filters, from: event.target.value })}
          />
          <TextField
            label="По дату"
            type="date"
            value={to}
            min={from || undefined}
            error={from && to && to < from ? 'Дата окончания раньше начала' : undefined}
            onChange={(event) => onChange({ ...filters, to: event.target.value })}
          />
        </div>
      )}
      <TextField
        label="Поиск в истории"
        type="search"
        placeholder="ФИО, ID или номер места"
        value={search}
        onChange={(event) => onChange({ ...filters, search: event.target.value })}
      />
      {active && (
        <Button variant="secondary" onClick={() => onChange(defaultFilters)}>
          Сбросить фильтры
        </Button>
      )}
    </section>
  )
}
