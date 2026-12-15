import { ApiError, request } from './client'
import {
  clearSession,
  endSession,
  getSession,
  isTokenPair,
  setSession,
  withSession,
} from './session'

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

export function logout() {
  return endSession(({ accessToken, refreshToken }) =>
    request('/auth/logout', { refreshToken }, { accessToken, signal: AbortSignal.timeout(10_000) }),
  )
}

export async function changePassword(
  currentPassword: string,
  newPassword: string,
  signal?: AbortSignal,
) {
  await withSession(async (session) => {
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
    if (getSession() === session) setSession(result)
  })
}
