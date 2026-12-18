import { HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr'
import { withSession } from './session'

type MapUpdate = { parkingId: string; spotIds: string[] }

export function subscribeToParking(
  parkingId: string,
  onUpdate: () => void,
  onConnectionChange: (connected: boolean) => void,
) {
  const apiUrl = new URL(import.meta.env.VITE_API_URL || '/api/v1', window.location.origin)
  const connection = new HubConnectionBuilder()
    .withUrl(new URL('/hubs/map', apiUrl).href, {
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
    onConnectionChange(false)
    retryTimer = window.setTimeout(() => {
      retryTimer = undefined
      void start()
    }, retryDelay)
    retryDelay = Math.min(retryDelay * 2, 30_000)
  }

  async function subscribe() {
    if (disposed) return
    try {
      await connection.invoke('Subscribe', parkingId)
      if (disposed) return
      retryDelay = 2_000
      onConnectionChange(true)
      onUpdate()
    } catch {
      if (!disposed && connection.state === HubConnectionState.Connected) {
        await connection.stop()
      }
    }
  }

  async function start() {
    if (disposed || connection.state !== HubConnectionState.Disconnected) return
    try {
      await connection.start()
      await subscribe()
    } catch {
      retry()
    }
  }

  connection.on('MapUpdated', (event: MapUpdate) => {
    if (!disposed && event?.parkingId === parkingId) onUpdate()
  })
  connection.onreconnecting(() => {
    if (!disposed) onConnectionChange(false)
  })
  connection.onreconnected(subscribe)
  connection.onclose(retry)
  queueMicrotask(() => void start())

  return () => {
    disposed = true
    window.clearTimeout(retryTimer)
    connection.off('MapUpdated')
    void connection.stop()
  }
}
