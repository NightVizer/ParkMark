import { ApiError } from '@/api/client'
import { isOffline } from '@/api/network'
import { syncOfflineActions } from '@/api/offlineSync'
import { changeSpotOccupancy, parkingMapKey, type ParkingMap } from '@/api/parking'
import { getSessionId } from '@/api/session'
import { readSession } from '@/api/sessionStore'
import { queryClient } from '@/api/queryClient'
import type { Profile } from '@/entities/profile'
import type { ActionResult, ManualAction, PendingAction } from '@/entities/offline'
import { projectActions } from '@/entities/offline'
import type { ParkingPlace } from '@/entities/parking'
import { db, pendingActions } from './database'

let localLock = Promise.resolve()

function exclusive<T>(userId: string, run: () => Promise<T>) {
  if (navigator.locks) return navigator.locks.request('parkmark.parking.' + userId, run)
  const next = localLock.then(run)
  localLock = next.then(
    () => undefined,
    () => undefined,
  )
  return next
}

function checkOwner(userId: string) {
  const sessionId = getSessionId()
  if (
    !sessionId ||
    sessionId !== readSession()?.id ||
    queryClient.getQueryData<Profile>(['profile'])?.id !== userId
  )
    throw new ApiError(401, 'unauthenticated')
}

async function complete(userId: string, events: PendingAction[], results: ActionResult[]) {
  const accepted = events.filter((_, index) => results[index].result === 'Accepted')
  await db.transaction('rw', db.pendingActions, db.syncResults, db.parkingCache, async () => {
    const snapshot = await db.parkingCache.get(userId)
    if (snapshot && accepted.length) {
      const map = projectActions(snapshot.map, accepted, false)
      await db.parkingCache.put({ userId, map: { ...map, receivedAt: Date.now() } })
    }
    for (const [index, event] of events.entries()) {
      const result = results[index]
      if (result.result !== 'Accepted') await db.syncResults.put({ ...event, ...result })
    }
    await db.pendingActions.bulkDelete(events.map((event) => event.sequence))
  })
  if (queryClient.getQueryData<Profile>(['profile'])?.id !== userId) return
  queryClient.setQueryData<ParkingMap>(
    parkingMapKey,
    (map) => map && projectActions(map, accepted, false),
  )
  void queryClient.invalidateQueries({ queryKey: parkingMapKey })
  void queryClient.invalidateQueries({ queryKey: ['notifications'] })
}

export function recordAction(
  userId: string,
  parkingId: string,
  place: ParkingPlace,
  action: ManualAction,
  storageUnavailable: boolean,
) {
  const entry = {
    userId,
    parkingId,
    action,
    spotId: place.id,
    number: String(place.number),
    floor: String(place.floor),
    clientEventId: crypto.randomUUID(),
    deviceCreatedAt: new Date().toISOString(),
  }
  return exclusive(userId, async () => {
    checkOwner(userId)
    if (storageUnavailable) {
      if (isOffline()) throw new Error('Storage unavailable')
      const result = await changeSpotOccupancy({ ...entry, sequence: 0 })
      void queryClient.invalidateQueries({ queryKey: parkingMapKey })
      return result
    }
    const sequence = await db.transaction('rw', db.pendingActions, async () => {
      const existing = await pendingActions(userId)
      const last = existing.at(-1)
      if (last?.action === action && last.spotId === place.id) return null
      const id = await db.pendingActions.add(entry)
      return existing.length ? null : id
    })
    if (sequence === null || isOffline()) return 'Queued' as const
    const event = { ...entry, sequence }
    checkOwner(userId)
    let result
    try {
      result = await changeSpotOccupancy(event)
    } catch (error) {
      if (
        error instanceof ApiError &&
        error.status >= 400 &&
        error.status < 500 &&
        ![401, 408, 429].includes(error.status)
      ) {
        await db.pendingActions.delete(sequence)
        throw error
      }
      return 'Queued' as const
    }
    await complete(userId, [event], [{ clientEventId: entry.clientEventId, result }])
    return result
  })
}

export function flushActions(userId: string) {
  return exclusive(userId, async () => {
    const batch = (await pendingActions(userId)).slice(0, 50)
    if (!batch.length || isOffline()) return
    checkOwner(userId)
    const results = await syncOfflineActions(batch)
    await complete(userId, batch, results)
  })
}
