import { ApiError, request } from './client'
import { queryClient } from './queryClient'

export type TokenPair = { accessToken: string; refreshToken: string; accessTokenExpiresAt: string }

const storageKey = 'parkmark.refreshToken'
function readToken() {
  try {
    return sessionStorage.getItem(storageKey)
  } catch {
    return null
  }
}
function storeToken(token: string | null) {
  try {
    if (token) sessionStorage.setItem(storageKey, token)
    else sessionStorage.removeItem(storageKey)
  } catch {
    return
  }
}

let refreshToken = readToken()
let tokens: TokenPair | null = null
let generation = 0
let pending: Promise<TokenPair> | null = null
let timer: ReturnType<typeof setTimeout> | undefined
let status: 'ready' | 'restoring' | 'failed' = refreshToken ? 'restoring' : 'ready'
const listeners = new Set<() => void>()

export function subscribeSession(listener: () => void) {
  listeners.add(listener)
  return () => {
    listeners.delete(listener)
  }
}
export function getSessionStatus() {
  return status
}
function notify(next: typeof status) {
  status = next
  listeners.forEach((listener) => listener())
}
export function getSession() {
  return tokens
}
export function getActiveSession() {
  return tokens && Date.parse(tokens.accessTokenExpiresAt) > Date.now() ? tokens : null
}

function scheduleRefresh(at: number) {
  clearTimeout(timer)
  timer = setTimeout(
    () => {
      if (Date.now() < at) scheduleRefresh(at)
      else void refreshSession().catch(() => undefined)
    },
    Math.min(at - Date.now(), 2_147_483_647),
  )
}

export function setSession(value: TokenPair) {
  tokens = value
  refreshToken = value.refreshToken
  storeToken(refreshToken)
  const expiry = Date.parse(value.accessTokenExpiresAt)
  scheduleRefresh(expiry - Math.min(30_000, (expiry - Date.now()) / 5))
  notify('ready')
}

export async function endSession(revoke: (value: TokenPair) => Promise<unknown>) {
  const owner = generation
  storeToken(null)
  clearTimeout(timer)
  try {
    if (pending) await pending.catch(() => undefined)
    if (owner !== generation || !tokens) return
    clearTimeout(timer)
    storeToken(null)
    await revoke(tokens)
  } finally {
    if (owner === generation) clearSession()
  }
}

export function clearSession() {
  generation++
  clearTimeout(timer)
  pending = null
  tokens = null
  refreshToken = null
  storeToken(null)
  queryClient.clear()
  notify('ready')
}

export function refreshSession(): Promise<TokenPair> {
  if (pending) return pending
  if (!refreshToken) return Promise.reject(new ApiError(401, 'unauthenticated'))
  const previous = tokens
  const owner = generation
  if (!getActiveSession()) notify('restoring')
  pending = request('/auth/refresh', { refreshToken }, { signal: AbortSignal.timeout(10_000) })
    .then((result) => {
      if (owner !== generation) throw new ApiError(401, 'unauthenticated')
      if (tokens !== previous && tokens) return tokens
      if (!isTokenPair(result)) throw new ApiError(200, 'invalid_response')
      setSession(result)
      return result
    })
    .catch((error: unknown) => {
      if (generation === owner && tokens === previous) {
        if (
          error instanceof ApiError &&
          (error.status === 401 || error.code === 'invalid_response')
        ) {
          clearSession()
        } else if (previous && getActiveSession()) {
          scheduleRefresh(Date.parse(previous.accessTokenExpiresAt))
        } else {
          notify('failed')
        }
      }
      throw error
    })
    .finally(() => {
      if (owner === generation) pending = null
    })
  return pending
}

export async function withSession<T>(send: (session: TokenPair) => Promise<T>): Promise<T> {
  const owner = generation
  const session = await (pending ?? getActiveSession() ?? refreshSession())
  if (owner !== generation) throw new ApiError(401, 'unauthenticated')
  try {
    return await send(session)
  } catch (error) {
    if (!(error instanceof ApiError) || error.status !== 401 || owner !== generation) throw error
    const next = tokens && tokens !== session ? tokens : await refreshSession()
    if (owner !== generation) throw error
    try {
      return await send(next)
    } catch (retryError) {
      if (retryError instanceof ApiError && retryError.status === 401 && tokens === next)
        clearSession()
      throw retryError
    }
  }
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
    Date.parse(value.accessTokenExpiresAt) > Date.now()
  )
}
