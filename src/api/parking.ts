import { ApiError, request } from './client'
import { withSession } from './session'

export async function getParkingFloors(signal: AbortSignal) {
  const map = await withSession(({ accessToken }) =>
    request('/parking/map', undefined, { method: 'GET', accessToken, signal }),
  )
  if (!map || typeof map !== 'object' || !('floors' in map) || !Array.isArray(map.floors))
    throw new ApiError(200, 'invalid_response')

  return map.floors.map((floor: unknown) => {
    if (
      !floor ||
      typeof floor !== 'object' ||
      !('id' in floor) ||
      typeof floor.id !== 'string' ||
      !('number' in floor) ||
      typeof floor.number !== 'string'
    )
      throw new ApiError(200, 'invalid_response')
    return { id: floor.id, number: floor.number }
  })
}
