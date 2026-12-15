import { isProfile } from '../entities/profile'
import { ApiError, request } from './client'
import { withSession } from './session'

export async function getProfile(signal?: AbortSignal) {
  const result = await withSession(({ accessToken }) =>
    request('/me', undefined, { method: 'GET', accessToken, signal }),
  )
  if (!isProfile(result)) throw new ApiError(200, 'invalid_response')
  return result
}
