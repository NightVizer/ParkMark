export type HistoryUser = {
  employeeId: string
  fullName: string
  role: string
}

export type HistoryItem = {
  id: string
  createdAt: string
  actionType: string
  status: string
  detailKind: string
  spot: { number: string; floorNumber: string } | null
  previousStatus: string | null
  newStatus: string | null
  initiator: HistoryUser | null
  reason: string | null
}

export type HistoryDetails = {
  item: HistoryItem
  affectedUser: HistoryUser | null
  anonymized: boolean
  refusalReasonCode: string | null
  bookingId: string | null
  occupancyEventId: string | null
  resolvesHistoryId: string | null
}

export type HistorySearch = {
  from?: string
  to?: string
  floorId?: string
  search?: string
}

export type HistoryFiltersValue = {
  period: 'today' | 'yesterday' | 'range' | 'all'
  from: string
  to: string
  floorId: string
  search: string
}

export const defaultFilters: HistoryFiltersValue = {
  period: 'today',
  from: '',
  to: '',
  floorId: '',
  search: '',
}

export function historyPeriod(filters: HistoryFiltersValue, today = new Date()) {
  if (filters.period === 'all') return {}
  const start = new Date(today.getFullYear(), today.getMonth(), today.getDate())
  if (filters.period === 'yesterday') start.setDate(start.getDate() - 1)
  const from = filters.period === 'range' ? new Date(filters.from + 'T00:00:00') : start
  const end = filters.period === 'range' ? new Date(filters.to + 'T00:00:00') : new Date(start)
  if (!Number.isFinite(from.getTime()) || !Number.isFinite(end.getTime()) || end < from) return null
  end.setDate(end.getDate() + 1)
  return { from: from.toISOString(), to: end.toISOString() }
}

const actionNames: Record<string, string> = {
  booking_created: 'Бронь создана',
  booking_cancelled: 'Бронь отменена',
  booking_expired: 'Бронь истекла',
  booking_extended: 'Бронь продлена',
  arrival: 'Приезд подтверждён',
  spot_assigned: 'Место назначено',
  spot_occupied: 'Место занято',
  spot_released: 'Место освобождено',
  spot_closed: 'Место временно закрыто',
  spot_reopened: 'Место открыто',
  conflict_resolved: 'Конфликт разрешён',
}

const placeStates: Record<string, string> = {
  free: 'Свободно',
  occupied: 'Занято',
  reserved: 'Забронировано',
  booked: 'Забронировано',
  closed: 'Временно недоступно',
  unavailable: 'Временно недоступно',
}

export function historyCode(value: string) {
  return value
    .replace(/([a-z])([A-Z])/g, '$1_$2')
    .replaceAll('-', '_')
    .toLowerCase()
}

export function historyLabel(value: string, labels: Record<string, string>) {
  const key = historyCode(value)
  return Object.hasOwn(labels, key) ? labels[key] : value
}

const dateFormat = new Intl.DateTimeFormat('ru-RU', { dateStyle: 'short', timeStyle: 'short' })

export function describeEvent(item: HistoryItem) {
  const before = item.previousStatus && historyLabel(item.previousStatus, placeStates)
  const after = item.newStatus && historyLabel(item.newStatus, placeStates)
  return {
    title: historyLabel(item.actionType, actionNames),
    date: dateFormat.format(new Date(item.createdAt)),
    location: item.spot && `${item.spot.floorNumber} этаж · место №${item.spot.number}`,
    change: before && after ? `${before} → ${after}` : after || (before && `Было: ${before}`),
  }
}
