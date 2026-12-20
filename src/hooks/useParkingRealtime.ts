import { useEffect, useRef, useState } from 'react'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { getParkingMap, parkingMapKey } from '@/api/parking'
import { subscribeToParking } from '@/api/parkingHub'
import { cacheParking } from '@/storage/database'
import { getSessionId } from '@/api/session'
import { useOfflineParking } from './useOfflineSync'

const fallbackInterval = 30_000
const batchDelay = 200

export function useParkingRealtime(userId: string, isAdmin: boolean) {
  const { offline, count } = useOfflineParking()
  const wasUnavailable = useRef(offline || count > 0)
  const queryClient = useQueryClient()
  const timer = useRef<number | undefined>(undefined)
  const [connected, setConnected] = useState<boolean | null>(null)
  const mapQuery = useQuery({
    queryKey: parkingMapKey,
    enabled: !offline,
    queryFn: async ({ signal }) => {
      window.clearTimeout(timer.current)
      timer.current = undefined
      const sessionId = getSessionId()
      const map = await getParkingMap(signal)
      if (!signal.aborted && sessionId === getSessionId())
        await cacheParking(userId, map, sessionId, isAdmin).catch(() => undefined)
      return map
    },
    refetchInterval: (query) =>
      connected !== true || query.state.status === 'error' ? fallbackInterval : false,
  })
  const parkingId = mapQuery.data?.parkingId

  useEffect(() => {
    const unavailable = offline || count > 0
    if (wasUnavailable.current && !unavailable)
      void queryClient.invalidateQueries({ queryKey: parkingMapKey }, { cancelRefetch: false })
    wasUnavailable.current = unavailable
  }, [offline, count, queryClient])

  useEffect(() => {
    if (!parkingId || offline) return
    function scheduleUpdate() {
      if (timer.current !== undefined) return
      timer.current = window.setTimeout(() => {
        timer.current = undefined
        if (queryClient.isFetching({ queryKey: parkingMapKey })) {
          scheduleUpdate()
          return
        }
        void queryClient.invalidateQueries({ queryKey: parkingMapKey })
      }, batchDelay)
    }

    const disconnect = subscribeToParking(parkingId, scheduleUpdate, setConnected)
    return () => {
      window.clearTimeout(timer.current)
      timer.current = undefined
      disconnect()
    }
  }, [parkingId, queryClient, offline])

  const warning = offline
    ? ''
    : mapQuery.isRefetchError || mapQuery.isPaused
      ? 'Не удалось обновить карту. Показаны последние полученные данные.'
      : connected === false
        ? 'Нет связи в реальном времени. Проверяем изменения каждые 30 секунд.'
        : ''

  return { mapQuery, warning }
}
