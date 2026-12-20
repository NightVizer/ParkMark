import { ApiError, request } from './client'
import { withSession } from './session'
import type { ActionResult, PendingAction } from '@/entities/offline'

function isResult(value: unknown): value is ActionResult {
  if (!value || typeof value !== 'object') return false
  const item = value as Record<string, unknown>
  return (
    typeof item.clientEventId === 'string' &&
    (item.result === 'Accepted' || item.result === 'Rejected' || item.result === 'Conflict') &&
    (item.reasonCode == null || typeof item.reasonCode === 'string')
  )
}

export async function syncOfflineActions(actions: PendingAction[]) {
  const events = actions.map(({ clientEventId, sequence, action, spotId, deviceCreatedAt }) => ({
    clientEventId,
    sequence,
    action,
    spotId,
    deviceCreatedAt,
  }))
  const data = await withSession(({ accessToken }) =>
    request('/offline-sync', { events }, { accessToken }),
  )
  if (
    !data ||
    typeof data !== 'object' ||
    !('serverTime' in data) ||
    typeof data.serverTime !== 'string' ||
    !Number.isFinite(Date.parse(data.serverTime)) ||
    !('results' in data) ||
    !Array.isArray(data.results) ||
    !data.results.every(isResult) ||
    data.results.length !== events.length ||
    data.results.some((item, index) => item.clientEventId !== events[index].clientEventId)
  )
    throw new ApiError(200, 'invalid_response')
  return data.results
}
