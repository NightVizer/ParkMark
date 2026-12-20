import { useEffect, useSyncExternalStore } from 'react'
import { isOffline, subscribeNetwork } from '@/api/network'
import { getProfile } from '@/api/profile'
import { getSessionStatus, refreshSession } from '@/api/session'
import { queryClient } from '@/api/queryClient'

export function useNetworkStatus() {
  return useSyncExternalStore(subscribeNetwork, isOffline)
}

export function useReconnect(authenticated: boolean, failed: boolean) {
  const offline = useNetworkStatus()
  useEffect(() => {
    if (!offline && !failed) return
    let checking = false
    async function probe() {
      if (checking || !navigator.onLine) return
      checking = true
      try {
        if (getSessionStatus() === 'failed') await refreshSession()
        else if (authenticated)
          await queryClient.fetchQuery({
            queryKey: ['profile'],
            queryFn: ({ signal }) => getProfile(signal),
            staleTime: 0,
            networkMode: 'always',
          })
      } catch {
        return
      } finally {
        checking = false
      }
    }
    const interval = window.setInterval(probe, 10000)
    window.addEventListener('online', probe)
    return () => {
      window.clearInterval(interval)
      window.removeEventListener('online', probe)
    }
  }, [offline, authenticated, failed])
}
