import type { Notification, NotificationPage } from '@/entities/notification'
import { ApiError, request } from './client'
import { withSession } from './session'

function isRecord(value: unknown): value is Record<string, unknown> {
  return !!value && typeof value === 'object'
}

function isDate(value: unknown): value is string {
  return typeof value === 'string' && Number.isFinite(Date.parse(value))
}

function parseSpot(value: unknown) {
  if (value == null) return null
  if (!isRecord(value) || typeof value.number !== 'string' || typeof value.floorNumber !== 'string')
    throw new ApiError(200, 'invalid_response')
  return {
    spotId: typeof value.spotId === 'string' ? value.spotId : undefined,
    number: value.number,
    floorNumber: value.floorNumber,
  }
}

function parseNotification(value: unknown): Notification {
  if (!isRecord(value)) throw new ApiError(200, 'invalid_response')
  const { id, title, body, createdAt, readAt, reason, spot } = value
  if (
    typeof id !== 'string' ||
    !id ||
    typeof title !== 'string' ||
    typeof body !== 'string' ||
    !isDate(createdAt) ||
    (readAt != null && !isDate(readAt)) ||
    (reason != null && typeof reason !== 'string')
  )
    throw new ApiError(200, 'invalid_response')

  return {
    id,
    title,
    body,
    createdAt,
    reason,
    unread: readAt == null,
    spot: parseSpot(spot),
  }
}

function get(path: string, signal: AbortSignal) {
  return withSession(({ accessToken }) =>
    request('/notifications' + path, undefined, { method: 'GET', accessToken, signal }),
  )
}

export async function getNotifications(
  cursor: string | null,
  signal: AbortSignal,
): Promise<NotificationPage> {
  const params = new URLSearchParams({ limit: '20' })
  if (cursor) params.set('cursor', cursor)
  const result = await get('?' + params.toString(), signal)
  if (
    !isRecord(result) ||
    !Array.isArray(result.items) ||
    (result.nextCursor != null && typeof result.nextCursor !== 'string')
  )
    throw new ApiError(200, 'invalid_response')
  return { items: result.items.map(parseNotification), nextCursor: result.nextCursor || null }
}

export async function getNotification(id: string, signal: AbortSignal) {
  if (!/^[\da-f]{8}-(?:[\da-f]{4}-){3}[\da-f]{12}$/i.test(id))
    throw new ApiError(404, 'notification_not_found')
  const item = parseNotification(await get('/' + encodeURIComponent(id), signal))
  if (item.id.toLowerCase() !== id.toLowerCase()) throw new ApiError(200, 'invalid_response')
  return item
}

export async function getUnreadCount(signal: AbortSignal) {
  const result = await get('/unread-count', signal)
  if (
    !isRecord(result) ||
    typeof result.unreadCount !== 'number' ||
    !Number.isSafeInteger(result.unreadCount) ||
    result.unreadCount < 0
  )
    throw new ApiError(200, 'invalid_response')
  return result.unreadCount
}

export async function markNotificationRead(id: string) {
  await withSession(({ accessToken }) =>
    request('/notifications/' + encodeURIComponent(id) + '/read', undefined, {
      method: 'POST',
      accessToken,
    }),
  )
}
