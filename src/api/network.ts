let unavailable = false
const listeners = new Set<() => void>()

function notify() {
  for (const listener of listeners) listener()
}

export function isOffline() {
  return !navigator.onLine || unavailable
}

export function setUnavailable(value: boolean) {
  if (value === unavailable) return
  unavailable = value
  notify()
}

export function subscribeNetwork(listener: () => void) {
  listeners.add(listener)
  window.addEventListener('online', listener)
  window.addEventListener('offline', listener)
  return () => {
    listeners.delete(listener)
    window.removeEventListener('online', listener)
    window.removeEventListener('offline', listener)
  }
}
