import { useMutation } from '@tanstack/react-query'
import { useNavigate } from 'react-router'
import { Button } from '@/UI/Button/Button'
import { PageHeader } from '@/components/PageHeader/PageHeader'
import { ProfileInfo, ProfileInfoLoader } from '@/components/ProfileInfo/ProfileInfo'
import styles from './ProfilePage.module.scss'
import { logout } from '@/api/accounts'
import { useProfile } from '@/hooks/useProfile'

export function ProfilePage() {
  const navigate = useNavigate()
  const { profile, loading, error, isAdmin, retry } = useProfile()
  const { mutate: signOut, isPending: signingOut } = useMutation({ mutationFn: logout })

  return (
    <main className={styles.page}>
      <PageHeader title="Профиль" backTo="/parking" />
      {loading && <ProfileInfoLoader />}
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
          <>
            <h2>Управление парковкой</h2>
            <Button onClick={() => void navigate('/analytics')} disabled={signingOut}>
              Аналитика парковки
            </Button>
            <Button onClick={() => void navigate('/history')} disabled={signingOut}>
              История действий
            </Button>
            <h2>Личный кабинет</h2>
          </>
        )}
        <Button onClick={() => void navigate('/profile/password')} disabled={signingOut}>
          Сменить пароль
        </Button>
        <Button className={styles.logout} onClick={() => signOut()} disabled={signingOut}>
          {signingOut ? 'Выходим…' : 'Выйти'}
        </Button>
      </div>
    </main>
  )
}
