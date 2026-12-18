import { ApiError, request } from './client'
import { endSession, isTokenPair, startSession, updateSession } from './session'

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
  await startSession(result.tokens, signal)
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
  await updateSession((session) =>
    request(
      '/me/password',
      { currentPassword, newPassword, refreshToken: session.refreshToken },
      {
        method: 'PUT',
        accessToken: session.accessToken,
        signal,
      },
    ),
  )
}
