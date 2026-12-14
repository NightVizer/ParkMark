export type TokenPair = { accessToken: string; refreshToken: string; accessTokenExpiresAt: string }

// Tokens live only in memory. Reloading the page requires signing in again.
let tokens: TokenPair | null = null
const listeners = new Set<() => void>()

export function subscribeSession(listener: () => void) {
  listeners.add(listener)
  return () => {
    listeners.delete(listener)
  }
}

export function getSession() {
  return tokens
}

export function getActiveSession() {
  return tokens && Date.parse(tokens.accessTokenExpiresAt) > Date.now() ? tokens : null
}
export function setSession(value: TokenPair) {
  tokens = value
  listeners.forEach((listener) => listener())
}
export function clearSession() {
  tokens = null
  listeners.forEach((listener) => listener())
}

export function isTokenPair(value: unknown): value is TokenPair {
  if (!value || typeof value !== 'object') return false
  return (
    'accessToken' in value &&
    typeof value.accessToken === 'string' &&
    value.accessToken.length > 0 &&
    'refreshToken' in value &&
    typeof value.refreshToken === 'string' &&
    value.refreshToken.length > 0 &&
    'accessTokenExpiresAt' in value &&
    typeof value.accessTokenExpiresAt === 'string' &&
    Number.isFinite(Date.parse(value.accessTokenExpiresAt))
  )
}
