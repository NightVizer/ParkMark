import type { ParkingMap } from '@/api/parking'

export type ManualAction = 'Occupy' | 'Release'
export type SyncResult = 'Accepted' | 'Rejected' | 'Conflict'

export type PendingAction = {
  userId: string
  parkingId: string
  number: string
  floor: string
  sequence: number
  clientEventId: string
  deviceCreatedAt: string
  action: ManualAction
  spotId: string
  bookingId?: string
}

export type ActionResult = {
  clientEventId: string
  result: SyncResult
  reasonCode?: string | null
}

export type SyncIssue = PendingAction & ActionResult

export function projectActions(
  map: ParkingMap,
  actions: PendingAction[],
  pending = true,
): ParkingMap {
  if (!actions.length) return map
  const changes = new Map<string, ManualAction>()
  let { occupiedSpot, booking } = map.my
  for (const event of actions) {
    if (event.parkingId !== map.parkingId) continue
    changes.set(event.spotId, event.action)
    if (event.action === 'Occupy') {
      occupiedSpot = { spotId: event.spotId }
      if (event.bookingId === booking?.id) booking = null
    } else if (occupiedSpot?.spotId === event.spotId) occupiedSpot = null
  }
  return {
    ...map,
    my: { ...map.my, booking, occupiedSpot },
    floors: map.floors.map((floor) => ({
      ...floor,
      spots: floor.spots.map((spot) => {
        const action = changes.get(spot.id)
        if (!action) return spot
        const mine = action === 'Occupy'
        if (!mine && spot.status === 'occupied' && !spot.isMine)
          return { ...spot, pendingSync: pending }
        return {
          ...spot,
          employee: undefined,
          heldBookingId: undefined,
          status: mine ? 'occupied' : spot.isActive ? 'free' : 'closed',
          isMine: mine,
          availableForMe: !mine && spot.isActive === true && (spot.availableForMe || spot.isMine),
          pendingSync: pending,
        }
      }),
    })),
  }
}
