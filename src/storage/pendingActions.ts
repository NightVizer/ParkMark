import { ApiError } from '@/api/client'
import { isOffline } from '@/api/network'
import { syncOfflineActions } from '@/api/offlineSync'
import { cancelBooking, changeSpotOccupancy, parkingMapKey, type ParkingMap } from '@/api/parking'
import { getSessionId, getSessionStatus } from '@/api/session'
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

async function checkLocalOwner(userId: string) {
  const sessionId = getSessionId()
  const snapshot = await db.parkingCache.get(userId)
  if (
    !sessionId ||
    snapshot?.sessionId !== sessionId ||
    readSession()?.id !== sessionId ||
    getSessionId() !== sessionId ||
    getSessionStatus() === 'restoring'
  )
    throw new ApiError(401, 'unauthenticated')
}

function isPermanentError(error: unknown): error is ApiError {
  return (
    error instanceof ApiError &&
    error.status >= 400 &&
    error.status < 500 &&
    ![401, 408, 429].includes(error.status)
  )
}

export function requestCancellation(userId: string, bookingId: string) {
  return exclusive(userId, async () => {
    if (!isOffline()) {
      checkOwner(userId)
      try {
        await cancelBooking(bookingId)
        return 'sent'
      } catch (error) {
        if (!isOffline() || isPermanentError(error)) throw error
      }
    }
    await db.transaction('rw', db.bookingCancellations, db.parkingCache, async () => {
      if (queryClient.getQueryData(['profile'])) checkOwner(userId)
      else await checkLocalOwner(userId)
      const existing = await db.bookingCancellations.get(userId)
      if (existing?.status === 'pending') {
        if (existing.bookingId !== bookingId) throw new Error('Pending cancellation')
        return
      }
      await db.bookingCancellations.put({ userId, bookingId, status: 'pending' })
    })
    return 'queued'
  })
}

function withoutBooking(map: ParkingMap, bookingId: string) {
  return map.my.booking?.id === bookingId && !map.my.occupiedSpot
    ? { ...map, my: { ...map.my, booking: null } }
    : map
}

async function flushCancellation(userId: string) {
  const item = await db.bookingCancellations.get(userId)
  if (item?.status !== 'pending' || isOffline()) return
  checkOwner(userId)
  const { bookingId } = item
  let rejected = false
  try {
    await cancelBooking(bookingId)
  } catch (error) {
    if (!isPermanentError(error)) throw error
    rejected = !['booking_not_active', 'booking_not_found'].includes(error.code)
  }
  await db.transaction('rw', db.bookingCancellations, db.parkingCache, async () => {
    if (rejected) {
      await db.bookingCancellations.put({ ...item, status: 'rejected' })
      return
    }
    const snapshot = await db.parkingCache.get(userId)
    if (snapshot)
      await db.parkingCache.put({ ...snapshot, map: withoutBooking(snapshot.map, bookingId) })
    await db.bookingCancellations.delete(userId)
  })
  if (queryClient.getQueryData<Profile>(['profile'])?.id !== userId) return
  if (!rejected)
    queryClient.setQueryData<ParkingMap>(
      parkingMapKey,
      (map) => map && withoutBooking(map, bookingId),
    )
  void queryClient.invalidateQueries({ queryKey: parkingMapKey })
  void queryClient.invalidateQueries({ queryKey: ['notifications'] })
}

async function complete(userId: string, events: PendingAction[], results: ActionResult[]) {
  const accepted = events.filter((_, index) => results[index].result === 'Accepted')
  await db.transaction('rw', db.pendingActions, db.syncResults, db.parkingCache, async () => {
    const snapshot = await db.parkingCache.get(userId)
    if (snapshot && accepted.length) {
      const map = projectActions(snapshot.map, accepted, false)
      await db.parkingCache.put({ ...snapshot, map: { ...map, receivedAt: Date.now() } })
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
  bookingId?: string,
) {
  const entry = {
    userId,
    parkingId,
    action,
    bookingId,
    spotId: place.id,
    number: String(place.number),
    floor: String(place.floor),
    clientEventId: crypto.randomUUID(),
    deviceCreatedAt: new Date().toISOString(),
  }
  return exclusive(userId, async () => {
    const localOnly = isOffline() && !queryClient.getQueryData(['profile'])
    if (!localOnly) checkOwner(userId)
    if (storageUnavailable) {
      if (isOffline()) throw new Error('Storage unavailable')
      const result = await changeSpotOccupancy({ ...entry, sequence: 0 })
      void queryClient.invalidateQueries({ queryKey: parkingMapKey })
      return result
    }
    const sequence = await db.transaction('rw', db.pendingActions, db.parkingCache, async () => {
      if (localOnly) await checkLocalOwner(userId)
      const existing = await pendingActions(userId)
      const last = existing.at(-1)
      if (last?.action === action && last.spotId === place.id) return null
      const id = await db.pendingActions.add(entry)
      return existing.length ? null : id
    })
    if (sequence === null || localOnly || isOffline()) return 'Queued' as const
    const event = { ...entry, sequence }
    checkOwner(userId)
    let result
    try {
      result = await changeSpotOccupancy(event)
    } catch (error) {
      if (isPermanentError(error)) {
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
    await flushCancellation(userId)
    const batch = (await pendingActions(userId)).slice(0, 50)
    if (!batch.length || isOffline()) return
    checkOwner(userId)
    const results = await syncOfflineActions(batch)
    await complete(userId, batch, results)
  })
}
