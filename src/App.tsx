import { BrowserRouter, Navigate, Route, Routes } from 'react-router'
import { ChangePasswordPage } from '@/pages/ChangePasswordPage/ChangePasswordPage'
import { HistoryEventPage } from '@/pages/HistoryEventPage/HistoryEventPage'
import { HistoryPage } from '@/pages/HistoryPage/HistoryPage'
import { LoginPage } from '@/pages/LoginPage/LoginPage'
import { NotificationDetailPage } from '@/pages/NotificationDetailPage/NotificationDetailPage'
import { NotificationsPage } from '@/pages/NotificationsPage/NotificationsPage'
import { ProfilePage } from '@/pages/ProfilePage/ProfilePage'
import { ParkingPage } from '@/pages/ParkingPage/ParkingPage'
import { RequireAdmin } from '@/components/RequireAdmin/RequireAdmin'
import { RequireAuth } from '@/components/RequireAuth/RequireAuth'

export default function App() {
  return (
    <BrowserRouter>
      <Routes>
        <Route path="/" element={<LoginPage />} />
        <Route path="/login" element={<LoginPage />} />
        <Route element={<RequireAuth />}>
          <Route path="/parking" element={<ParkingPage />} />
          <Route path="/profile" element={<ProfilePage />} />
          <Route path="/profile/password" element={<ChangePasswordPage />} />
          <Route path="/notifications" element={<NotificationsPage />} />
          <Route path="/notifications/:notificationId" element={<NotificationDetailPage />} />
          <Route element={<RequireAdmin />}>
            <Route path="/history" element={<HistoryPage />} />
            <Route path="/history/:eventId" element={<HistoryEventPage />} />
            <Route path="/parking/demo" element={<ParkingPage demo />} />
          </Route>
        </Route>
        <Route path="*" element={<Navigate to="/" replace />} />
      </Routes>
    </BrowserRouter>
  )
}
