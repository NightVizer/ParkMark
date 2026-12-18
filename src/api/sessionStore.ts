export type StoredSession = { id: string; refreshToken: string }

const key = 'parkmark.refreshToken'
let memory: StoredSession | null = null
let shared = Boolean(navigator.locks)

try {
  sessionStorage.removeItem(key)
} catch {
  // Браузер может запрещать доступ к хранилищу вкладки.
}

export function readSession(): StoredSession | null {
  if (!shared) return memory
  try {
    const raw = localStorage.getItem(key)
    if (!raw) return null
    const value: unknown = JSON.parse(raw)
    if (
      value &&
      typeof value === 'object' &&
      'id' in value &&
      typeof value.id === 'string' &&
      'refreshToken' in value &&
      typeof value.refreshToken === 'string' &&
      value.refreshToken
    ) {
      return { id: value.id, refreshToken: value.refreshToken }
    }
  } catch (error) {
    if (!(error instanceof SyntaxError)) shared = false
  }
  return null
}

export function writeSession(session: StoredSession | null) {
  if (!shared) {
    memory = session
    return
  }
  try {
    if (session) localStorage.setItem(key, JSON.stringify(session))
    else localStorage.removeItem(key)
  } catch {
    shared = false
    memory = session
  }
}

export function lockSession<T>(task: () => Promise<T>): Promise<T> {
  return shared ? navigator.locks.request(key, task) : task()
}

export function watchSession(sync: () => void) {
  function onStorage(event: StorageEvent) {
    if (event.key === key || event.key === null) sync()
  }
  window.addEventListener('storage', onStorage)
  window.addEventListener('pageshow', sync)
  return () => {
    window.removeEventListener('storage', onStorage)
    window.removeEventListener('pageshow', sync)
  }
}
