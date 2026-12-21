import { ApiError, request } from './client'
import { withSession } from './session'
import type { PendingAction, SyncResult } from '@/entities/offline'
import { getPlanNumber, placeKind } from '@/entities/parkingPlan'
import type {
  AdminParkingAction,
  Employee,
  ParkingPlace,
  PlaceKind,
  PlaceStatus,
} from '@/entities/parking'

export const parkingMapKey = ['parking', 'map'] as const

type SpotStatusDto = 'Free' | 'Booked' | 'Occupied' | 'Unavailable' | 'Mutual' | 'Questioned'
type BookingStatusDto =
  'Active' | 'ExtensionOffered' | 'Assigned' | 'Completed' | 'Cancelled' | 'Expired'

export type BookingSpot = ReturnType<typeof parseSpotReference>

type BookingDto = {
  id: string
  status: BookingStatusDto
  heldSpot?: BookingSpot
  deadlineAt: number | null
  extensionOffered: boolean
  alternativeAddress?: string
}

type SpotReferenceDto = {
  spotId: string
}

type ParkingSpotDto = ParkingPlace & {
  availableForMe: boolean
  isMine: boolean
}

export type ParkingMap = {
  parkingId: string
  serverTime: number
  receivedAt: number
  availableForMe: number
  floors: { id: string; number: string; spots: ParkingSpotDto[] }[]
  my: {
    booking: BookingDto | null
    occupiedSpot: SpotReferenceDto | null
  }
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return value !== null && typeof value === 'object'
}

function isDate(value: unknown): value is string {
  return typeof value === 'string' && Number.isFinite(Date.parse(value))
}

function isBookingStatus(value: unknown): value is BookingStatusDto {
  return (
    value === 'Active' ||
    value === 'ExtensionOffered' ||
    value === 'Assigned' ||
    value === 'Completed' ||
    value === 'Cancelled' ||
    value === 'Expired'
  )
}

function invalidResponse(): ApiError {
  return new ApiError(200, 'invalid_response')
}

function parseBooking(value: unknown): BookingDto {
  if (!isRecord(value)) throw invalidResponse()
  if (
    typeof value.id !== 'string' ||
    !value.id ||
    !isBookingStatus(value.status) ||
    !isDate(value.createdAt) ||
    (value.deadlineAt != null && !isDate(value.deadlineAt)) ||
    typeof value.extensionOffered !== 'boolean' ||
    typeof value.isVirtual !== 'boolean' ||
    (value.alternativeAddress != null && typeof value.alternativeAddress !== 'string')
  )
    throw invalidResponse()

  return {
    id: value.id,
    status: value.status,
    heldSpot:
      !value.isVirtual && value.heldSpot != null ? parseSpotReference(value.heldSpot) : undefined,
    deadlineAt: value.deadlineAt == null ? null : Date.parse(value.deadlineAt),
    extensionOffered: value.extensionOffered,
    alternativeAddress: value.alternativeAddress?.trim(),
  }
}

function parseSpotReference(value: unknown) {
  if (
    !isRecord(value) ||
    typeof value.spotId !== 'string' ||
    !value.spotId ||
    typeof value.number !== 'string' ||
    typeof value.floorId !== 'string' ||
    typeof value.floorNumber !== 'string' ||
    !isSpotStatus(value.status)
  )
    throw invalidResponse()

  return { spotId: value.spotId, floorNumber: value.floorNumber, number: value.number }
}

function isSpotStatus(value: unknown): value is SpotStatusDto {
  return (
    value === 'Free' ||
    value === 'Booked' ||
    value === 'Occupied' ||
    value === 'Unavailable' ||
    value === 'Mutual' ||
    value === 'Questioned'
  )
}

function toPlaceStatus(status: SpotStatusDto): PlaceStatus {
  switch (status) {
    case 'Free':
    case 'Mutual':
      return 'free'
    case 'Booked':
      return 'reserved'
    case 'Occupied':
    case 'Questioned':
      return 'occupied'
    case 'Unavailable':
      return 'closed'
  }
}

function toPlaceKind(status: SpotStatusDto, properties: string[], planNumber?: number): PlaceKind {
  if (status === 'Mutual')
    return planNumber && placeKind(planNumber) === 'external' ? 'external' : 'public'
  if (properties.includes('Invalid') || properties.includes('Место для людей с инвалидностью'))
    return 'accessible'
  if (properties.includes('ElectricVehicleCharging') || properties.includes('Зарядное место'))
    return 'charging'
  return 'regular'
}

function parseSpot(value: unknown, floor: string, updatedAt: number): ParkingSpotDto {
  if (
    !isRecord(value) ||
    typeof value.id !== 'string' ||
    !value.id ||
    typeof value.number !== 'string' ||
    !isSpotStatus(value.status) ||
    typeof value.isActive !== 'boolean' ||
    !Array.isArray(value.properties) ||
    typeof value.availableForMe !== 'boolean' ||
    typeof value.isMine !== 'boolean'
  )
    throw invalidResponse()

  const propertyNames: string[] = []
  for (const property of value.properties) {
    if (!isRecord(property) || typeof property.id !== 'string' || typeof property.name !== 'string')
      throw invalidResponse()
    propertyNames.push(property.name)
  }

  let employee: Employee | undefined
  let heldBookingId: string | undefined
  if (value.occupant != null) {
    if (
      !isRecord(value.occupant) ||
      typeof value.occupant.userId !== 'string' ||
      typeof value.occupant.employeeId !== 'string' ||
      typeof value.occupant.fullName !== 'string' ||
      !isDate(value.occupant.occupiedAt)
    )
      throw invalidResponse()
    employee = { id: value.occupant.employeeId, name: value.occupant.fullName }
  } else if (value.status === 'Booked' && value.heldBooking != null) {
    const held = value.heldBooking
    if (isRecord(held) && typeof held.bookingId === 'string' && held.bookingId.trim()) {
      heldBookingId = held.bookingId
      if (typeof held.employeeId === 'string' && typeof held.fullName === 'string')
        employee = { id: held.employeeId, name: held.fullName }
    }
  }

  return {
    id: value.id,
    number: value.number,
    floor,
    status: value.isActive ? toPlaceStatus(value.status) : 'closed',
    isActive: value.isActive,
    kind: toPlaceKind(value.status, propertyNames, getPlanNumber(value.number, floor)),
    updatedAt,
    employee,
    heldBookingId,
    availableForMe: value.availableForMe,
    isMine: value.isMine,
  }
}

function parseFloor(floor: unknown) {
  if (!isRecord(floor) || typeof floor.id !== 'string' || typeof floor.number !== 'string')
    throw invalidResponse()
  return { id: floor.id, number: floor.number }
}

function parseParkingMap(value: unknown): ParkingMap {
  if (
    !isRecord(value) ||
    typeof value.parkingId !== 'string' ||
    !value.parkingId ||
    typeof value.name !== 'string' ||
    !isDate(value.serverTime) ||
    typeof value.availableForMe !== 'number' ||
    !Number.isSafeInteger(value.availableForMe) ||
    value.availableForMe < 0 ||
    !Array.isArray(value.floors) ||
    !isRecord(value.my)
  )
    throw invalidResponse()

  const updatedAt = Date.parse(value.serverTime)
  const floors = value.floors.map((floor) => {
    if (!isRecord(floor) || !Array.isArray(floor.spots)) throw invalidResponse()
    const { id, number } = parseFloor(floor)
    return {
      id,
      number,
      spots: floor.spots.map((spot) => parseSpot(spot, number, updatedAt)),
    }
  })
  const booking = value.my.booking == null ? null : parseBooking(value.my.booking)
  const occupiedSpot =
    value.my.occupiedSpot == null ? null : parseSpotReference(value.my.occupiedSpot)

  return {
    parkingId: value.parkingId,
    serverTime: updatedAt,
    receivedAt: Date.now(),
    availableForMe: value.availableForMe,
    floors,
    my: { booking, occupiedSpot },
  }
}

async function send(path: string, method: string, body?: unknown, signal?: AbortSignal) {
  return withSession(({ accessToken }) => request(path, body, { method, accessToken, signal }))
}

function requestParkingMap(signal: AbortSignal) {
  return send('/parking/map', 'GET', undefined, signal)
}

export async function getParkingFloors(signal: AbortSignal) {
  const map = await requestParkingMap(signal)
  if (!isRecord(map) || !Array.isArray(map.floors)) throw invalidResponse()
  return map.floors.map(parseFloor)
}

export async function getParkingMap(signal: AbortSignal): Promise<ParkingMap> {
  return parseParkingMap(await requestParkingMap(signal))
}

export async function createBooking() {
  return parseBooking(await send('/bookings', 'POST'))
}

export async function extendBooking(bookingId: string) {
  const booking = parseBooking(
    await send(`/bookings/${encodeURIComponent(bookingId)}/extend`, 'POST'),
  )
  if (booking.id !== bookingId) throw invalidResponse()
  return booking
}

export async function arriveAtParking(bookingId: string) {
  const result = await send(`/bookings/${encodeURIComponent(bookingId)}/arrive`, 'POST')
  if (
    !isRecord(result) ||
    result.bookingId !== bookingId ||
    typeof result.assignedAt !== 'string' ||
    !isDate(result.assignedAt)
  )
    throw invalidResponse()
  return parseSpotReference(result.spot)
}

export async function cancelBooking(bookingId: string): Promise<void> {
  await send(`/bookings/${encodeURIComponent(bookingId)}`, 'DELETE')
}

export async function cancelBookingAsAdmin(bookingId: string): Promise<void> {
  await send(`/admin/bookings/${encodeURIComponent(bookingId)}`, 'DELETE')
}

export async function answerMoveRequest(spotId: string, willMove: boolean) {
  const result = await send(`/spots/${encodeURIComponent(spotId)}/move-answer`, 'POST', {
    willMove,
  })
  if (
    !isRecord(result) ||
    result.result !== 'Accepted' ||
    !isDate(result.serverTime) ||
    parseSpotReference(result.spot).spotId !== spotId
  )
    throw invalidResponse()
}

export async function changeSpotOccupancy(event: PendingAction): Promise<SyncResult> {
  const result = await send(
    `/spots/${encodeURIComponent(event.spotId)}/${event.action.toLowerCase()}`,
    'POST',
    {
      clientEventId: event.clientEventId,
      deviceCreatedAt: event.deviceCreatedAt,
    },
  )
  if (
    !isRecord(result) ||
    (result.result !== 'Accepted' &&
      result.result !== 'Rejected' &&
      result.result !== 'Conflict') ||
    !isDate(result.serverTime)
  )
    throw invalidResponse()
  parseSpotReference(result.spot)
  return result.result
}

export async function searchEmployees(search: string, cursor: string | null, signal: AbortSignal) {
  const result = await send('/admin/users/search', 'POST', { search, cursor, limit: 20 }, signal)
  if (
    !isRecord(result) ||
    !Array.isArray(result.items) ||
    (result.nextCursor != null && typeof result.nextCursor !== 'string')
  )
    throw invalidResponse()

  const items = result.items.map((item: unknown) => {
    if (
      !isRecord(item) ||
      typeof item.id !== 'string' ||
      !item.id ||
      typeof item.employeeId !== 'string' ||
      typeof item.fullName !== 'string'
    )
      throw invalidResponse()
    return { id: item.id, employeeId: item.employeeId, fullName: item.fullName }
  })
  return { items, nextCursor: result.nextCursor || null }
}

export async function updateSpotAsAdmin(
  spotId: string,
  action: AdminParkingAction,
  reason: string,
) {
  const { type, ...params } = action
  const result = await send(`/admin/spots/${encodeURIComponent(spotId)}/${type}`, 'POST', {
    ...params,
    reason,
  })
  if (
    !isRecord(result) ||
    !isRecord(result.spot) ||
    result.spot.id !== spotId ||
    typeof result.historyId !== 'string' ||
    typeof result.ownerNotified !== 'boolean'
  )
    throw invalidResponse()
  return { ownerNotified: result.ownerNotified }
}

export async function releaseAllSpots(reason: string): Promise<number> {
  const result = await send('/admin/parking/release-all', 'POST', { reason })
  if (
    !isRecord(result) ||
    typeof result.releasedCount !== 'number' ||
    !Number.isSafeInteger(result.releasedCount) ||
    result.releasedCount < 0
  )
    throw invalidResponse()
  return result.releasedCount
}
