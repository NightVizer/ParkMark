import { useLocation, useNavigate } from 'react-router'
import { Button } from '@/UI/Button/Button'
import { PageHeader } from '@/components/PageHeader/PageHeader'
import { ProfileInfo } from '@/components/ProfileInfo/ProfileInfo'
import styles from './ProfilePage.module.scss'

const PROFILE = {
  fullName: 'Иванова Мария Сергеевна',
  id: '1002',
}

export function ProfilePage() {
  const navigate = useNavigate()
  const location = useLocation()

  function handleBack() {
    if (location.key === 'default') {
      void navigate('/login', { replace: true })
    } else {
      void navigate(-1)
    }
  }

  function handleChangePassword() {
    void navigate('/profile/password')
  }

  function handleLogout() {
    void navigate('/login', { replace: true })
  }

  return (
    <main className={styles.page}>
      <PageHeader title="Профиль" onBack={handleBack} />
      <ProfileInfo fullName={PROFILE.fullName} id={PROFILE.id} />
      <div className={styles.actions}>
        <Button onClick={handleChangePassword}>Сменить пароль</Button>
        <Button className={styles.logout} onClick={handleLogout}>
          Выйти
        </Button>
      </div>
    </main>
  )
}
