import { useMemo, useState } from 'react'
import { useNavigate } from 'react-router'
import { Button } from '@/UI/Button/Button'
import { PageHeader } from '@/components/PageHeader/PageHeader'
import { historyEvents } from './historyEvents'
import styles from './HistoryPage.module.scss'

export function HistoryPage() {
  const navigate = useNavigate()
  const [day, setDay] = useState<'today' | 'yesterday'>('today')
  const [floor, setFloor] = useState<'all' | '1' | '2'>('all')
  const [search, setSearch] = useState('')

  const filteredEvents = useMemo(() => {
    const query = search.trim().toLocaleLowerCase('ru')

    return historyEvents.filter((event) => {
      const matchesDay = event.day === day
      const matchesFloor = floor === 'all' || event.floor === Number(floor)
      const searchableText = [
        event.employee,
        event.employeeId,
        event.place,
        event.title,
        event.reason,
        event.fromStatus,
        event.toStatus,
      ]
        .join(' ')
        .toLocaleLowerCase('ru')

      return matchesDay && matchesFloor && searchableText.includes(query)
    })
  }, [day, floor, search])

  function resetFilters() {
    setDay('today')
    setFloor('all')
    setSearch('')
  }

  return (
    <main className={styles.page}>
      <PageHeader title="История действий" onBack={() => void navigate('/profile')} />

      {filteredEvents.length > 0 ? (
        <>
          <p className={styles.description}>Изменения брони, назначений и статусов мест</p>
          <div className={styles.filters}>
            <label className={styles.selectWrap}>
              <span className={styles.visuallyHidden}>Период</span>
              <select
                className={styles.select}
                value={day}
                onChange={(event) =>
                  setDay(event.target.value === 'yesterday' ? 'yesterday' : 'today')
                }
              >
                <option value="today">Сегодня</option>
                <option value="yesterday">Вчера</option>
              </select>
            </label>
            <label className={styles.selectWrap}>
              <span className={styles.visuallyHidden}>Этаж</span>
              <select
                className={styles.select}
                value={floor}
                onChange={(event) => {
                  const value = event.target.value
                  setFloor(value === '1' || value === '2' ? value : 'all')
                }}
              >
                <option value="all">Все этажи</option>
                <option value="1">1 этаж</option>
                <option value="2">2 этаж</option>
              </select>
            </label>
          </div>
          <label className={styles.searchField}>
            <span className={styles.searchLabel}>Поиск в истории</span>
            <input
              className={styles.searchInput}
              type="search"
              value={search}
              onChange={(event) => setSearch(event.target.value)}
              placeholder="ФИО, ID или номер места"
            />
          </label>
        </>
      ) : (
        <label className={styles.emptyFilterWrap}>
          <span className={styles.visuallyHidden}>Период и этаж</span>
          <select
            className={styles.emptyFilter}
            value={`${floor}_${day}`}
            onChange={(event) => {
              const [selectedFloor, selectedDay] = event.target.value.split('_')
              setFloor(
                selectedFloor === '1' || selectedFloor === '2' ? selectedFloor : 'all',
              )
              setDay(selectedDay === 'yesterday' ? 'yesterday' : 'today')
              setSearch('')
            }}
          >
            <option value="all_today">Все этажи · сегодня</option>
            <option value="1_today">1 этаж · сегодня</option>
            <option value="2_today">2 этаж · сегодня</option>
            <option value="all_yesterday">Все этажи · вчера</option>
            <option value="1_yesterday">1 этаж · вчера</option>
            <option value="2_yesterday">2 этаж · вчера</option>
          </select>
        </label>
      )}

      {filteredEvents.length > 0 ? (
        <section className={styles.events} aria-label="Список событий">
          {filteredEvents.map((event) => (
            <button
              className={styles.event}
              key={event.id}
              type="button"
              onClick={() => void navigate(`/history/${event.id}`)}
            >
              <span className={styles.eventMeta}>
                {event.time} · {event.floor} этаж · №{event.place}
              </span>
              <span className={styles.eventTitle}>{event.title}</span>
              <span className={styles.status}>
                {event.fromStatus} → {event.toStatus}
              </span>
              <span className={styles.eventDetails}>
                {event.employee} · ID {event.employeeId}
              </span>
              <span className={styles.eventDetails}>Причина: {event.reason}</span>
            </button>
          ))}
        </section>
      ) : (
        <section className={styles.empty}>
          <h2 className={styles.emptyTitle}>События не найдены</h2>
          <p className={styles.emptyText}>
            За выбранный период на этом этаже изменений нет. Измените фильтры или очистите поиск.
          </p>
        </section>
      )}

      {filteredEvents.length === 0 && (
        <Button className={styles.resetButton} onClick={resetFilters}>
          Сбросить фильтры
        </Button>
      )}
    </main>
  )
}
