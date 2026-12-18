import { useEffect, useRef, useState } from 'react'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { getParkingMap, parkingMapKey } from '@/api/parking'
import { subscribeToParking } from '@/api/parkingHub'

const fallbackInterval = 30_000
const batchDelay = 200

export function useParkingRealtime() {
  const queryClient = useQueryClient()
  const timer = useRef<number | undefined>(undefined)
  const [connected, setConnected] = useState<boolean | null>(null)
  const mapQuery = useQuery({
    queryKey: parkingMapKey,
    queryFn: ({ signal }) => {
      window.clearTimeout(timer.current)
      timer.current = undefined
      return getParkingMap(signal)
    },
    refetchInterval: (query) =>
      connected !== true || query.state.status === 'error' ? fallbackInterval : false,
  })
  const parkingId = mapQuery.data?.parkingId

  useEffect(() => {
    if (!parkingId) return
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
  }, [parkingId, queryClient])

  const warning =
    mapQuery.isRefetchError || mapQuery.isPaused
      ? 'Не удалось обновить карту. Показаны последние полученные данные.'
      : connected === false
        ? 'Нет связи в реальном времени. Проверяем изменения каждые 30 секунд.'
        : ''

  return { mapQuery, warning }
}
