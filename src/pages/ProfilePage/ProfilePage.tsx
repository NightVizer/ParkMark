import { useMutation } from '@tanstack/react-query'
import { useLocation, useNavigate } from 'react-router'
import { Button } from '@/UI/Button/Button'
import { PageHeader } from '@/components/PageHeader/PageHeader'
import { ProfileInfo } from '@/components/ProfileInfo/ProfileInfo'
import styles from './ProfilePage.module.scss'
import { logout } from '@/api/accounts'
import { useProfile } from '@/hooks/useProfile'

export function ProfilePage() {
  const navigate = useNavigate()
  const location = useLocation()
  const { profile, loading, error, isAdmin, retry } = useProfile()
  const { mutate: signOut, isPending: signingOut } = useMutation({ mutationFn: logout })

  function handleBack() {
    if (location.key === 'default') {
      void navigate('/parking', { replace: true })
    } else {
      void navigate(-1)
    }
  }

  function handleChangePassword() {
    void navigate('/profile/password')
  }

  return (
    <main className={styles.page}>
      <PageHeader title="Профиль" onBack={handleBack} />
      {loading && <p role="status">Загружаем профиль…</p>}
      {error && (
        <div>
          <p role="alert">{error}</p>
          <Button onClick={retry}>Повторить</Button>
        </div>
      )}
      {profile && (
        <ProfileInfo
          fullName={[profile.lastName, profile.firstName, profile.middleName]
            .filter(Boolean)
            .join(' ')}
          id={profile.employeeId}
        />
      )}
      <div className={styles.actions}>
        {isAdmin && (
          <Button onClick={() => void navigate('/history')} disabled={signingOut}>
            История действий
          </Button>
        )}
        <Button onClick={handleChangePassword} disabled={signingOut}>
          Сменить пароль
        </Button>
        <Button className={styles.logout} onClick={() => signOut()} disabled={signingOut}>
          {signingOut ? 'Выходим…' : 'Выйти'}
        </Button>
      </div>
    </main>
  )
}
