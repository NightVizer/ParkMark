import { useMutation } from '@tanstack/react-query'
import { useNavigate } from 'react-router'
import { Button } from '@/UI/Button/Button'
import { PageHeader } from '@/components/PageHeader/PageHeader'
import { ProfileInfo } from '@/components/ProfileInfo/ProfileInfo'
import styles from './ProfilePage.module.scss'
import { logout } from '@/api/accounts'
import { useBack } from '@/hooks/useBack'
import { useProfile } from '@/hooks/useProfile'

export function ProfilePage() {
  const navigate = useNavigate()
  const handleBack = useBack('/parking')
  const { profile, loading, error, isAdmin, retry } = useProfile()
  const { mutate: signOut, isPending: signingOut } = useMutation({ mutationFn: logout })

  function openPage(path: string) {
    void navigate(path, { state: { canGoBack: true } })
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
          <Button onClick={() => openPage('/history')} disabled={signingOut}>
            История действий
          </Button>
        )}
        <Button onClick={() => openPage('/profile/password')} disabled={signingOut}>
          Сменить пароль
        </Button>
        <Button className={styles.logout} onClick={() => signOut()} disabled={signingOut}>
          {signingOut ? 'Выходим…' : 'Выйти'}
        </Button>
      </div>
    </main>
  )
}
