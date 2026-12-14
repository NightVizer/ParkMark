import { BrowserRouter, Navigate, Route, Routes } from 'react-router'
import { ChangePasswordPage } from '@/pages/ChangePasswordPage/ChangePasswordPage'
import { HistoryEventPage } from '@/pages/HistoryEventPage/HistoryEventPage'
import { HistoryPage } from '@/pages/HistoryPage/HistoryPage'
import { LoginPage } from '@/pages/LoginPage/LoginPage'
import { NotificationDetailPage } from '@/pages/NotificationDetailPage/NotificationDetailPage'
import { NotificationsPage } from '@/pages/NotificationsPage/NotificationsPage'
import { ProfilePage } from '@/pages/ProfilePage/ProfilePage'
import { ParkingPage } from '@/pages/ParkingPage/ParkingPage'

export default function App() {
  return (
    <BrowserRouter>
      <Routes>
        <Route path="/" element={<LoginPage />} />
        <Route path="/login" element={<LoginPage />} />
        <Route path="/parking" element={<ParkingPage />} />
        <Route path="/parking/demo" element={<ParkingPage demo />} />
        <Route path="/profile" element={<ProfilePage />} />
        <Route path="/profile/password" element={<ChangePasswordPage />} />
        <Route path="/history" element={<HistoryPage />} />
        <Route path="/history/:eventId" element={<HistoryEventPage />} />
        <Route path="/notifications" element={<NotificationsPage />} />
        <Route path="/notifications/:notificationId" element={<NotificationDetailPage />} />
        <Route path="*" element={<Navigate to="/" replace />} />
      </Routes>
    </BrowserRouter>
  )
}
