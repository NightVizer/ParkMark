import { BrowserRouter, Navigate, Route, Routes } from 'react-router'
import { ChangePasswordPage } from '@/pages/ChangePasswordPage/ChangePasswordPage'
import { LoginPage } from '@/pages/LoginPage/LoginPage'
import { ProfilePage } from '@/pages/ProfilePage/ProfilePage'
export default function App() {
  return (
    <BrowserRouter>
      <Routes>
        <Route path="/" element={<LoginPage />} />
        <Route path="/login" element={<LoginPage />} />
        <Route path="/profile" element={<ProfilePage />} />
        <Route path="/profile/password" element={<ChangePasswordPage />} />
        <Route path="*" element={<Navigate to="/" replace />} />
      </Routes>
    </BrowserRouter>
  )
}
