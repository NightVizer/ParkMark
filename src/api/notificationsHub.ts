import { HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr'
import { withSession } from './session'

type NotificationsUpdated = { notificationId: string }

export function subscribeToNotifications(onUpdate: () => void) {
  const apiUrl = new URL(import.meta.env.VITE_API_URL || '/api/v1', window.location.origin)
  const connection = new HubConnectionBuilder()
    .withUrl(new URL('/hubs/notifications', apiUrl).href, {
      accessTokenFactory: () => withSession(async ({ accessToken }) => accessToken),
    })
    .configureLogging(LogLevel.None)
    .withAutomaticReconnect()
    .build()

  let disposed = false
  let retryTimer: number | undefined
  let retryDelay = 2_000

  function retry() {
    if (disposed || retryTimer !== undefined) return
    retryTimer = window.setTimeout(() => {
      retryTimer = undefined
      void start()
    }, retryDelay)
    retryDelay = Math.min(retryDelay * 2, 30_000)
  }

  async function start() {
    if (disposed || connection.state !== HubConnectionState.Disconnected) return
    try {
      await connection.start()
      if (disposed) {
        await connection.stop()
        return
      }
      retryDelay = 2_000
      onUpdate()
    } catch {
      retry()
    }
  }

  connection.on('NotificationsUpdated', (event: NotificationsUpdated) => {
    if (!disposed && typeof event?.notificationId === 'string' && event.notificationId) onUpdate()
  })
  connection.onreconnected(() => {
    if (!disposed) {
      retryDelay = 2_000
      onUpdate()
    }
  })
  connection.onclose(retry)
  queueMicrotask(() => void start())

  return () => {
    disposed = true
    if (retryTimer !== undefined) window.clearTimeout(retryTimer)
    connection.off('NotificationsUpdated')
    void connection.stop()
  }
}
