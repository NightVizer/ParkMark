import { useEffect, useSyncExternalStore } from 'react'
import { Navigate, Outlet } from 'react-router'
import { clearSession, getActiveSession, getSession, subscribeSession } from '@/api/session'

export function RequireAuth() {
  const session = useSyncExternalStore(subscribeSession, getActiveSession, getActiveSession)
  const expiresAt = session ? Date.parse(session.accessTokenExpiresAt) : 0

  useEffect(() => {
    if (!session) return
    let timer: ReturnType<typeof setTimeout>
    function checkExpiration() {
      if (getSession() !== session) return
      const remaining = expiresAt - Date.now()
      if (!Number.isFinite(remaining) || remaining <= 0) {
        clearSession()
        return
      }
      timer = setTimeout(checkExpiration, Math.min(remaining, 2_147_483_647))
    }
    checkExpiration()
    return () => clearTimeout(timer)
  }, [session, expiresAt])

  if (!session) return <Navigate to="/login" replace />

  return <Outlet />
}
