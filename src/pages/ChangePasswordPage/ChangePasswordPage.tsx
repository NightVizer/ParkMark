import { ChangePasswordForm } from '@/components/ChangePasswordForm/ChangePasswordForm'
import { PageHeader } from '@/components/PageHeader/PageHeader'
import styles from './ChangePasswordPage.module.scss'

export function ChangePasswordPage() {
  return (
    <main className={styles.page}>
      <PageHeader title="Смена пароля" backTo="/profile" />
      <ChangePasswordForm />
    </main>
  )
}
