import { ChangePasswordForm } from '@/components/ChangePasswordForm/ChangePasswordForm'
import { PageHeader } from '@/components/PageHeader/PageHeader'
import styles from './ChangePasswordPage.module.scss'

export function ChangePasswordPage() {
  const navigate = useNavigate()
  const location = useLocation()

  function handleBack() {
    if (location.key === 'default') {
      void navigate('/profile', { replace: true })
    } else {
      void navigate(-1)
    }
  }

  return (
    <main className={styles.page}>
      <PageHeader title="Смена пароля" onBack={handleBack} />
      <ChangePasswordForm />
    </main>
  )
}
import { useLocation, useNavigate } from 'react-router'
