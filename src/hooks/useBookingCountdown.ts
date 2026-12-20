import { useEffect, useState } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { parkingMapKey } from '@/api/parking'

export function useBookingCountdown(deadline: number | null) {
  const client = useQueryClient()
  const [now, setNow] = useState(Date.now)
  const seconds = deadline === null ? null : Math.max(0, Math.ceil((deadline - now) / 1000))
  const due = seconds === 0

  useEffect(() => {
    if (deadline === null) return
    const tick = () => setNow(Date.now())
    const timer = window.setInterval(tick, 1000)
    document.addEventListener('visibilitychange', tick)
    return () => {
      window.clearInterval(timer)
      document.removeEventListener('visibilitychange', tick)
    }
  }, [deadline])

  useEffect(() => {
    if (!due) return
    const refresh = () => {
      if (document.hidden) return
      void client.invalidateQueries({ queryKey: parkingMapKey }, { cancelRefetch: false })
    }
    refresh()
    const retry = window.setInterval(refresh, 5000)
    document.addEventListener('visibilitychange', refresh)
    return () => {
      window.clearInterval(retry)
      document.removeEventListener('visibilitychange', refresh)
    }
  }, [client, due])

  return seconds
}
