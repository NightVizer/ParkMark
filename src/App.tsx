import { useEffect, useSyncExternalStore } from 'react'
import {
  clearSession,
  getSession,
  getSessionStatus,
  refreshSession,
  subscribeSession,
} from '@/api/session'
import { subscribeToNotifications } from '@/api/notificationsHub'
import { queryClient } from '@/api/queryClient'
import { Loader } from '@/UI/Loader/Loader'
import { BrowserRouter, Navigate, Route, Routes } from 'react-router'
import { ChangePasswordPage } from '@/pages/ChangePasswordPage/ChangePasswordPage'
import { AnalyticsPage } from '@/pages/AnalyticsPage/AnalyticsPage'
import { HistoryEventPage } from '@/pages/HistoryEventPage/HistoryEventPage'
import { HistoryPage } from '@/pages/HistoryPage/HistoryPage'
import { HistoryLayout } from '@/components/HistoryLayout/HistoryLayout'
import { LoginPage } from '@/pages/LoginPage/LoginPage'
import { SessionErrorPage } from '@/pages/SessionErrorPage/SessionErrorPage'
import { NotificationDetailPage } from '@/pages/NotificationDetailPage/NotificationDetailPage'
import { NotificationsPage } from '@/pages/NotificationsPage/NotificationsPage'
import { ProfilePage } from '@/pages/ProfilePage/ProfilePage'
import { ParkingPage } from '@/pages/ParkingPage/ParkingPage'
import { RequireAdmin } from '@/components/RequireAdmin/RequireAdmin'
import { RequireAuth } from '@/components/RequireAuth/RequireAuth'
import { checkConnection, useNetworkStatus, useReconnect } from '@/hooks/useNetworkStatus'
import { CachedParking } from '@/components/RequireAuth/CachedParking'

export default function App() {
  const status = useSyncExternalStore(subscribeSession, getSessionStatus)
  const session = useSyncExternalStore(subscribeSession, getSession)
  const authenticated = status === 'ready' && session !== null
  const offline = useNetworkStatus()
  useReconnect(authenticated, status === 'failed')
  useEffect(() => {
    if (status === 'restoring') void refreshSession().catch(() => undefined)
  }, [status])
  useEffect(() => {
    if (!authenticated) return
    return subscribeToNotifications(() => {
      void queryClient.invalidateQueries({ queryKey: ['notifications'] })
    })
  }, [authenticated])

  if (status === 'restoring') return <Loader label="Восстановление сессии" fullScreen />
  if (status === 'failed' && offline)
    return (
      <BrowserRouter>
        <CachedParking />
      </BrowserRouter>
    )
  if (status === 'failed')
    return <SessionErrorPage onRetry={checkConnection} onLogin={clearSession} />
  const entry = session ? <Navigate to="/parking" replace /> : <LoginPage />
  return (
    <BrowserRouter>
      <Routes>
        <Route path="/" element={entry} />
        <Route path="/login" element={entry} />
        <Route element={<RequireAuth />}>
          <Route path="/parking" element={<ParkingPage />} />
          <Route path="/profile" element={<ProfilePage />} />
          <Route path="/profile/password" element={<ChangePasswordPage />} />
          <Route path="/notifications" element={<NotificationsPage />} />
          <Route path="/notifications/:notificationId" element={<NotificationDetailPage />} />
          <Route element={<RequireAdmin />}>
            <Route path="/analytics" element={<AnalyticsPage />} />
            <Route path="/history" element={<HistoryLayout />}>
              <Route index element={<HistoryPage />} />
              <Route path=":eventId" element={<HistoryEventPage />} />
            </Route>
          </Route>
        </Route>
        <Route path="*" element={<Navigate to="/" replace />} />
      </Routes>
    </BrowserRouter>
  )
}
