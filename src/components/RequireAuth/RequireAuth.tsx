import { useSyncExternalStore } from 'react'
import { Navigate, Outlet } from 'react-router'
import { getSession, subscribeSession } from '@/api/session'

export function RequireAuth() {
  const session = useSyncExternalStore(subscribeSession, getSession, getSession)
  return session ? <Outlet /> : <Navigate to="/login" replace />
}
