import { ApiError, request } from './client'
import { withSession } from './session'
import type { AnalyticsRange, BookingStats, FloorLoad, Load } from '@/entities/analytics'

function invalid(): never {
  throw new ApiError(200, 'invalid_response')
}

function record(value: unknown) {
  if (!value || typeof value !== 'object' || Array.isArray(value)) invalid()
  return value as Record<string, unknown>
}

function count(value: unknown) {
  if (typeof value !== 'number' || !Number.isSafeInteger(value) || value < 0) invalid()
  return value
}

function getReport(report: 'occupancy' | 'requests', range: AnalyticsRange, signal: AbortSignal) {
  const params = new URLSearchParams({
    from: new Date(range.from).toISOString(),
    to: new Date(Math.min(range.to, Date.now())).toISOString(),
  })
  if (report === 'occupancy') params.set('bucketMinutes', '60')
  return withSession(({ accessToken }) =>
    request('/admin/analytics/' + report + '?' + params, undefined, {
      method: 'GET',
      accessToken,
      signal,
    }),
  )
}

export async function getBookingStats(
  range: AnalyticsRange,
  signal: AbortSignal,
): Promise<BookingStats> {
  const data = record(await getReport('requests', range, signal))
  return { succeeded: count(data.succeeded), refusedNoSpots: count(data.refusedNoSpots) }
}

export async function getOccupancy(
  range: AnalyticsRange,
  signal: AbortSignal,
): Promise<FloorLoad[]> {
  const data = record(await getReport('occupancy', range, signal))
  if (!Array.isArray(data.floors)) invalid()
  const floors = data.floors.map((value: unknown) => {
    const floor = record(value)
    if (
      typeof floor.floorId !== 'string' ||
      !floor.floorId ||
      typeof floor.number !== 'string' ||
      !Array.isArray(floor.buckets)
    )
      invalid()
    const buckets = new Map<number, Load>()
    for (const item of floor.buckets) {
      const bucket = record(item)
      const time = typeof bucket.start === 'string' ? Date.parse(bucket.start) : NaN
      if (!Number.isFinite(time) || buckets.has(time)) invalid()
      buckets.set(time, { occupied: count(bucket.occupied), available: count(bucket.available) })
    }
    return { id: floor.floorId, number: floor.number, buckets }
  })
  return floors.sort((a, b) => a.number.localeCompare(b.number, 'ru', { numeric: true }))
}
