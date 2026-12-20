import { Link, Navigate, Outlet } from 'react-router'
import { Button } from '@/UI/Button/Button'
import { Loader } from '@/UI/Loader/Loader'
import { useProfile } from '@/hooks/useProfile'

export function RequireAdmin() {
  const { loading, error, isAdmin, retry } = useProfile()
  if (loading) return <Loader label="Проверка доступа" fullScreen />
  if (error)
    return (
      <section aria-label="Проверка доступа">
        <p role="alert">{error}</p>
        <Button onClick={retry}>Повторить</Button>
        <Link to="/profile">Вернуться в профиль</Link>
      </section>
    )
  return isAdmin ? <Outlet /> : <Navigate to="/profile" replace />
}
