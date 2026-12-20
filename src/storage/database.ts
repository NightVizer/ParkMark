import Dexie, { type EntityTable } from 'dexie'
import type { ParkingMap } from '@/api/parking'
import type { PendingAction, SyncIssue } from '@/entities/offline'

type Snapshot = { userId: string; map: ParkingMap }

export const hasIndexedDB = Boolean(Dexie.dependencies.indexedDB)

export const db = new Dexie('parkmark-offline') as Dexie & {
  parkingCache: EntityTable<Snapshot, 'userId'>
  pendingActions: EntityTable<PendingAction, 'sequence'>
  syncResults: EntityTable<SyncIssue, 'clientEventId'>
}

db.version(1).stores({
  parkingCache: 'userId',
  pendingActions: '++sequence, userId, &clientEventId',
  syncResults: 'clientEventId, userId',
})

export async function cacheParking(userId: string, map: ParkingMap) {
  if (!hasIndexedDB) return
  const floors = map.floors.map((floor) => ({
    ...floor,
    spots: floor.spots.map((spot) => ({ ...spot, employee: undefined })),
  }))
  await db.transaction('rw', db.parkingCache, async () => {
    const previous = await db.parkingCache.get(userId)
    if (!previous || previous.map.receivedAt <= map.receivedAt)
      await db.parkingCache.put({ userId, map: { ...map, floors } })
  })
}

export function pendingActions(userId: string) {
  return db.pendingActions.where('userId').equals(userId).sortBy('sequence')
}
