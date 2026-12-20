import { useSyncExternalStore } from 'react'
import { Navigate, Outlet, useMatch } from 'react-router'
import { CachedParking, OfflineSection } from './CachedParking'
import { getSession, subscribeSession } from '@/api/session'
import { useProfile } from '@/hooks/useProfile'
import { OfflineContext, useOfflineSync } from '@/hooks/useOfflineSync'
import { SyncConflictDialog } from '@/components/SyncConflictDialog/SyncConflictDialog'

export function RequireAuth() {
  const session = useSyncExternalStore(subscribeSession, getSession, getSession)
  return session ? <AuthenticatedContent /> : <Navigate to="/login" replace />
}

function AuthenticatedContent() {
  const { profile } = useProfile()
  const sync = useOfflineSync(profile?.id)
  const parking = useMatch('/parking')
  if (sync.offline && !parking) return <OfflineSection />
  if (sync.offline && !profile) return <CachedParking />
  const issue = sync.local?.issues[0]
  return (
    <OfflineContext.Provider value={sync}>
      <Outlet />
      {issue && <SyncConflictDialog key={issue.clientEventId} issue={issue} />}
    </OfflineContext.Provider>
  )
}
