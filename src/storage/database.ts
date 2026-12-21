import Dexie, { type EntityTable } from 'dexie'
import type { BookingSpot, ParkingMap } from '@/api/parking'
import type { PendingAction, SyncIssue } from '@/entities/offline'

type Snapshot = { userId: string; map: ParkingMap; sessionId?: string; isAdmin?: boolean }
type BookingCancellation = { userId: string; bookingId: string; status: 'pending' | 'rejected' }
export type BookingArrival = {
  userId: string
  bookingId: string
  spot: BookingSpot
  status: 'pending' | 'changed' | 'rejected'
  message?: string
}

export const hasIndexedDB = Boolean(Dexie.dependencies.indexedDB)

export const db = new Dexie('parkmark-offline') as Dexie & {
  parkingCache: EntityTable<Snapshot, 'userId'>
  bookingCancellations: EntityTable<BookingCancellation, 'userId'>
  bookingArrivals: EntityTable<BookingArrival, 'userId'>
  pendingActions: EntityTable<PendingAction, 'sequence'>
  syncResults: EntityTable<SyncIssue, 'clientEventId'>
}

db.version(1).stores({
  parkingCache: 'userId',
  pendingActions: '++sequence, userId, &clientEventId',
  syncResults: 'clientEventId, userId',
})

db.version(2).stores({ bookingCancellations: 'userId' })
db.version(3).stores({ bookingArrivals: 'userId' })

export async function cachedOwner(sessionId: string) {
  if (!hasIndexedDB) return null
  const saved = await db.parkingCache.filter((item) => item.sessionId === sessionId).first()
  return saved ? { id: saved.userId, isAdmin: saved.isAdmin === true } : null
}

export async function cacheParking(
  userId: string,
  map: ParkingMap,
  sessionId: string | undefined,
  isAdmin: boolean,
) {
  if (!hasIndexedDB || !sessionId) return
  const floors = map.floors.map((floor) => ({
    ...floor,
    spots: floor.spots.map((spot) => ({ ...spot, employee: undefined, heldBookingId: undefined })),
  }))
  await db.transaction('rw', db.parkingCache, db.bookingCancellations, async () => {
    const previous = await db.parkingCache.get(userId)
    if (previous && previous.map.receivedAt > map.receivedAt) return
    await db.parkingCache.put({ userId, sessionId, isAdmin, map: { ...map, floors } })
    const cancellation = await db.bookingCancellations.get(userId)
    if (cancellation?.status === 'rejected' && cancellation.bookingId !== map.my.booking?.id)
      await db.bookingCancellations.delete(userId)
  })
}

export function pendingActions(userId: string) {
  return db.pendingActions.where('userId').equals(userId).sortBy('sequence')
}
