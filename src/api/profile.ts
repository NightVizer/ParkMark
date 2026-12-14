import { isProfile } from '../entities/profile'
import { ApiError, request } from './client'
import { clearSession, getSession } from './session'

export async function getProfile(signal?: AbortSignal) {
  const session = getSession()
  if (!session) throw new ApiError(401, 'unauthenticated')
  try {
    const result = await request('/me', undefined, {
      method: 'GET',
      accessToken: session.accessToken,
      signal,
    })
    if (!isProfile(result)) throw new ApiError(200, 'invalid_response')
    return result
  } catch (error) {
    if (error instanceof ApiError && error.status === 401 && getSession() === session)
      clearSession()
    throw error
  }
}
