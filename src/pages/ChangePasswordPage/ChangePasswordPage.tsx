import { ChangePasswordForm } from '@/components/ChangePasswordForm/ChangePasswordForm'
import { PageHeader } from '@/components/PageHeader/PageHeader'
import { useBack } from '@/hooks/useBack'
import styles from './ChangePasswordPage.module.scss'

export function ChangePasswordPage() {
  const handleBack = useBack('/profile')

  return (
    <main className={styles.page}>
      <PageHeader title="Смена пароля" onBack={handleBack} />
      <ChangePasswordForm />
    </main>
  )
}
