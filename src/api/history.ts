import type { HistoryDetails, HistoryItem, HistorySearch, HistoryUser } from '@/entities/history'
import { ApiError, request } from './client'
import { withSession } from './session'

function invalid(): never {
  throw new ApiError(200, 'invalid_response')
}

function record(value: unknown): Record<string, unknown> {
  if (!value || typeof value !== 'object' || Array.isArray(value)) invalid()
  return value as Record<string, unknown>
}

function text(value: unknown) {
  return typeof value === 'string' ? value : invalid()
}

function optionalText(value: unknown) {
  return value == null ? null : text(value)
}

function parseUser(value: unknown): HistoryUser | null {
  if (value == null) return null
  const user = record(value)
  return { employeeId: text(user.employeeId), fullName: text(user.fullName), role: text(user.role) }
}

function parseItem(value: unknown, anonymized = false): HistoryItem {
  const item = record(value)
  const createdAt = text(item.createdAt)
  if (!Number.isFinite(Date.parse(createdAt))) invalid()
  const spot = item.spot == null ? null : record(item.spot)
  return {
    id: text(item.id),
    createdAt,
    actionType: text(item.actionType),
    status: text(item.status),
    detailKind: text(item.detailKind),
    spot: spot && { number: text(spot.number), floorNumber: text(spot.floorNumber) },
    initiator: anonymized ? null : parseUser(item.initiator),
    previousStatus: optionalText(item.previousStatus),
    newStatus: optionalText(item.newStatus),
    reason: optionalText(item.reason),
  }
}

export async function searchHistory(
  filters: HistorySearch,
  cursor: string | null,
  signal: AbortSignal,
) {
  const result = record(
    await withSession(({ accessToken }) =>
      request(
        '/admin/history/search',
        { ...filters, cursor, limit: 20 },
        { method: 'POST', accessToken, signal },
      ),
    ),
  )
  if (!Array.isArray(result.items)) invalid()
  return {
    items: result.items.map((item) => parseItem(item)),
    nextCursor: optionalText(result.nextCursor) || null,
  }
}

export async function getHistoryEvent(id: string, signal: AbortSignal): Promise<HistoryDetails> {
  if (!/^[\da-f]{8}-(?:[\da-f]{4}-){3}[\da-f]{12}$/i.test(id))
    throw new ApiError(404, 'history_not_found')
  const result = record(
    await withSession(({ accessToken }) =>
      request('/admin/history/' + id, undefined, { method: 'GET', accessToken, signal }),
    ),
  )
  if (typeof result.anonymized !== 'boolean') invalid()
  const item = parseItem(result.item, result.anonymized)
  if (item.id.toLowerCase() !== id.toLowerCase()) invalid()
  return {
    item,
    anonymized: result.anonymized,
    affectedUser: result.anonymized ? null : parseUser(result.affectedUser),
    bookingId: optionalText(result.bookingId),
    occupancyEventId: optionalText(result.occupancyEventId),
    refusalReasonCode: optionalText(result.refusalReasonCode),
    resolvesHistoryId: optionalText(result.resolvesHistoryId),
  }
}
