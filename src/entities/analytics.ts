export type AnalyticsRange = { from: number; to: number }
export type Load = { occupied: number; available: number }
export type FloorLoad = { id: string; number: string; buckets: Map<number, Load> }
export type BookingStats = { succeeded: number; refusedNoSpots: number }

export const periods = {
  today: 'Сегодня',
  yesterday: 'Вчера',
  week: 'Последние 7 дней',
  month: 'Последние 30 дней',
  custom: 'Свой период',
}
export type Filters = { period: keyof typeof periods; from: string; to: string }

export const hour = 3_600_000
export const day = 24 * hour
export const parkingOffset = 7
const offset = parkingOffset * hour
const dateLabel = new Intl.DateTimeFormat('ru-RU', {
  timeZone: 'UTC',
  day: 'numeric',
  month: 'short',
})
const weekday = new Intl.DateTimeFormat('ru-RU', { timeZone: 'UTC', weekday: 'short' })

export function dateInput(time: number) {
  return new Date(time + offset).toISOString().slice(0, 10)
}

export function dayLabel(time: number) {
  return dateLabel.format(time + offset)
}

export function weekdayLabel(time: number) {
  return weekday.format(time + offset)
}

export function hourLabel(value: number) {
  return String(value).padStart(2, '0') + ':00'
}

export function reportRange(filters: Filters, now: number): AnalyticsRange | string {
  const today = Math.floor((now + offset) / day) * day - offset
  switch (filters.period) {
    case 'today':
      return { from: today, to: today + day }
    case 'yesterday':
      return { from: today - day, to: today }
    case 'week':
      return { from: today - 6 * day, to: today + day }
    case 'month':
      return { from: today - 29 * day, to: today + day }
    case 'custom': {
      const from = Date.parse(filters.from + 'T00:00:00Z') - offset
      const to = Date.parse(filters.to + 'T00:00:00Z') - offset + day
      if (!Number.isFinite(from) || !Number.isFinite(to))
        return 'Выберите даты начала и окончания периода.'
      if (from >= to) return 'Дата начала должна быть не позже даты окончания.'
      if (to > today + day) return 'Выберите период без будущих дат.'
      if ((to - from) / hour > 10_000) return 'Для почасового отчёта выберите не более 416 дней.'
      return { from, to }
    }
  }
}

export function loadAt(floors: FloorLoad[], time: number): Load | undefined {
  if (!floors.length) return
  let occupied = 0
  let available = 0
  for (const floor of floors) {
    const bucket = floor.buckets.get(time)
    if (!bucket) return
    occupied += bucket.occupied
    available += bucket.available
  }
  return { occupied, available }
}

export function percentage(load?: Load) {
  if (!load || load.occupied + load.available === 0) return null
  return Math.round((100 * load.occupied) / (load.occupied + load.available))
}
