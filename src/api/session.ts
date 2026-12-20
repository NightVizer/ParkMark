import { ApiError, request } from './client'
import { queryClient } from './queryClient'
import { isOffline, setUnavailable } from './network'
import { lockSession, readSession, watchSession, writeSession } from './sessionStore'
import type { StoredSession } from './sessionStore'

export type TokenPair = { accessToken: string; refreshToken: string; accessTokenExpiresAt: string }

let stored = readSession()
let tokens: TokenPair | null = null
let generation = 0
let pending: Promise<TokenPair> | null = null
let timer: ReturnType<typeof setTimeout> | undefined
let status: 'ready' | 'restoring' | 'failed' = stored ? 'restoring' : 'ready'
const listeners = new Set<() => void>()
let stopWatching: (() => void) | undefined

export function subscribeSession(listener: () => void) {
  listeners.add(listener)
  if (listeners.size === 1) {
    stopWatching = watchSession(syncSession)
    syncSession()
  }
  return () => {
    listeners.delete(listener)
    if (!listeners.size) stopWatching?.()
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
export function getSessionId() {
  return stored?.id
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

function setSession(value: TokenPair, id: string) {
  tokens = value
  stored = { id, refreshToken: value.refreshToken }
  writeSession(stored)
  const expiry = Date.parse(value.accessTokenExpiresAt)
  scheduleRefresh(expiry - Math.min(30_000, (expiry - Date.now()) / 5))
  notify('ready')
}

function resetSession(next: StoredSession | null) {
  generation++
  clearTimeout(timer)
  pending = null
  tokens = null
  stored = next
  queryClient.clear()
}

function syncSession() {
  const latest = readSession()
  if (stored?.id === latest?.id) {
    stored = latest
    return
  }
  resetSession(latest)
  notify(latest ? 'restoring' : 'ready')
  if (latest) void refreshSession().catch(() => undefined)
}

export function startSession(value: TokenPair, signal?: AbortSignal) {
  return lockSession(async () => {
    if (signal?.aborted) return
    resetSession(null)
    setSession(value, crypto.getRandomValues(new Uint32Array(4)).join('-'))
  })
}

export function clearSession() {
  const owner = generation
  syncSession()
  if (owner !== generation) return
  writeSession(null)
  resetSession(null)
  notify('ready')
}

function withRefreshToken<T>(action: (session: StoredSession) => Promise<T>) {
  const owner = generation
  return lockSession(async () => {
    syncSession()
    if (owner !== generation || !stored) throw new ApiError(401, 'unauthenticated')
    return action(stored)
  })
}

export async function endSession(revoke: (value: TokenPair) => Promise<unknown>) {
  const owner = generation
  clearTimeout(timer)
  if (pending) await pending.catch(() => undefined)
  if (owner !== generation) return
  await withRefreshToken(async ({ refreshToken }) => {
    const current = tokens
    clearSession()
    if (current) await revoke({ ...current, refreshToken })
  })
}

export function updateSession(send: (session: TokenPair) => Promise<unknown>) {
  return withSession(() =>
    withRefreshToken(async ({ id, refreshToken }) => {
      if (!tokens) throw new ApiError(401, 'unauthenticated')
      const result = await send({ ...tokens, refreshToken })
      if (stored?.id !== id) throw new ApiError(401, 'unauthenticated')
      if (!isTokenPair(result)) {
        clearSession()
        throw new ApiError(200, 'invalid_response')
      }
      setSession(result, id)
    }),
  )
}

export function refreshSession(): Promise<TokenPair> {
  if (pending) return pending
  if (!stored) return Promise.reject(new ApiError(401, 'unauthenticated'))
  const previous = tokens
  const owner = generation
  if (!previous && status !== 'failed') notify('restoring')
  pending = withRefreshToken(async ({ id, refreshToken }) => {
    try {
      if (!navigator.onLine) {
        setUnavailable(true)
        throw new TypeError('Offline')
      }
      const result = await request(
        '/auth/refresh',
        { refreshToken },
        { signal: AbortSignal.timeout(10_000) },
      )
      if (owner !== generation) throw new ApiError(401, 'unauthenticated')
      if (!isTokenPair(result)) throw new ApiError(200, 'invalid_response')
      setSession(result, id)
      return result
    } catch (error) {
      if (generation === owner) {
        if (
          error instanceof ApiError &&
          (error.status === 401 || error.code === 'invalid_response')
        ) {
          clearSession()
        } else if (previous && isOffline()) {
          clearTimeout(timer)
          timer = setTimeout(() => void refreshSession().catch(() => undefined), 30000)
        } else if (previous && getActiveSession()) {
          scheduleRefresh(Date.parse(previous.accessTokenExpiresAt))
        } else {
          notify('failed')
        }
      }
      throw error
    }
  }).finally(() => {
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
