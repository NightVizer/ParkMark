import { ApiError, request } from './client'
import { clearSession, getSession, isTokenPair, setSession } from './session'

export async function login(login: string, password: string, signal?: AbortSignal) {
  const result = await request('/auth/login', { login, password }, { signal })
  if (
    !result ||
    typeof result !== 'object' ||
    !('tokens' in result) ||
    !isTokenPair(result.tokens)
  ) {
    throw new ApiError(200, 'invalid_response')
  }
  if (!signal?.aborted) {
    clearSession()
    setSession(result.tokens)
  }
}

export async function changePassword(
  currentPassword: string,
  newPassword: string,
  signal?: AbortSignal,
) {
  const session = getSession()
  if (!session) throw new ApiError(401, 'unauthenticated')
  try {
    const result = await request(
      '/me/password',
      { currentPassword, newPassword, refreshToken: session.refreshToken },
      {
        method: 'PUT',
        accessToken: session.accessToken,
        signal,
      },
    )
    if (!isTokenPair(result)) {
      if (getSession() === session) clearSession()
      throw new ApiError(200, 'invalid_response')
    }
    if (!signal?.aborted && getSession() === session) setSession(result)
  } catch (error) {
    if (error instanceof ApiError && error.status === 401 && getSession() === session)
      clearSession()
    throw error
  }
}
