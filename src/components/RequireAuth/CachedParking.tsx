import { useSyncExternalStore } from 'react'
import { useLiveQuery } from 'dexie-react-hooks'
import { Navigate, useLocation, useNavigate } from 'react-router'
import { clearSession, getSessionId, subscribeSession } from '@/api/session'
import { checkConnection } from '@/hooks/useNetworkStatus'
import { OfflineContext, useOfflineSync } from '@/hooks/useOfflineSync'
import { cachedOwner } from '@/storage/database'
import { ParkingPage } from '@/pages/ParkingPage/ParkingPage'
import { SessionErrorPage } from '@/pages/SessionErrorPage/SessionErrorPage'
import { Loader } from '@/UI/Loader/Loader'

export function OfflineSection() {
  const navigate = useNavigate()
  return (
    <SessionErrorPage
      onRetry={checkConnection}
      onHome={() => void navigate('/parking', { replace: true })}
    />
  )
}

export function CachedParking() {
  const sessionId = useSyncExternalStore(subscribeSession, getSessionId)
  const { pathname } = useLocation()
  const saved = useLiveQuery(
    async () => ({
      sessionId,
      owner: sessionId ? await cachedOwner(sessionId).catch(() => null) : null,
    }),
    [sessionId],
  )
  const owner = saved?.sessionId === sessionId ? saved?.owner : undefined
  const sync = useOfflineSync(owner?.id, true)

  if (pathname === '/' || pathname === '/login') return <Navigate to="/parking" replace />
  if (pathname !== '/parking') return <OfflineSection />
  if (owner === undefined || (owner && !sync.local))
    return <Loader label="Загрузка карты" fullScreen />
  if (!owner || !sync.local?.cached)
    return <SessionErrorPage onRetry={checkConnection} onLogin={clearSession} />

  return (
    <OfflineContext.Provider value={sync}>
      <ParkingPage key={sessionId} cachedOwner={owner} />
    </OfflineContext.Provider>
  )
}
