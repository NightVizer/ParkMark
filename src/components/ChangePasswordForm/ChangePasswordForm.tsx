import { Button } from '@/UI/Button/Button'
import { Card } from '@/UI/Card/Card'
import { TextField } from '@/UI/TextField/TextField'
import { useChangePasswordForm } from '@/hooks/useChangePasswordForm'
import { useAutoDismiss } from '@/hooks/useAutoDismiss'
import { useNetworkStatus } from '@/hooks/useNetworkStatus'
import styles from './ChangePasswordForm.module.scss'

export function ChangePasswordForm() {
  const offline = useNetworkStatus()
  const {
    values,
    errors,
    touched,
    canSubmit,
    submitted,
    clearNotice,
    pending,
    serverError,
    changeField,
    blurField,
    handleSubmit,
  } = useChangePasswordForm()
  const noticeRef = useAutoDismiss(submitted, clearNotice)

  return (
    <Card>
      <form
        className={styles.form}
        aria-label="Смена пароля"
        aria-busy={pending}
        onSubmit={handleSubmit}
        noValidate
      >
        <TextField
          label="Текущий пароль"
          name="currentPassword"
          disabled={pending}
          type="password"
          placeholder="Введите текущий пароль"
          autoComplete="current-password"
          required
          value={values.currentPassword}
          onChange={(event) => changeField('currentPassword', event.target.value)}
          onBlur={() => blurField('currentPassword')}
          error={touched.currentPassword ? errors.currentPassword : undefined}
        />
        <TextField
          label="Новый пароль"
          name="newPassword"
          disabled={pending}
          type="password"
          placeholder="Введите новый пароль"
          autoComplete="new-password"
          required
          value={values.newPassword}
          onChange={(event) => changeField('newPassword', event.target.value)}
          onBlur={() => blurField('newPassword')}
          error={touched.newPassword ? errors.newPassword : undefined}
        />
        <TextField
          label="Повторите новый пароль"
          name="confirmPassword"
          disabled={pending}
          type="password"
          placeholder="Повторите новый пароль"
          autoComplete="new-password"
          required
          value={values.confirmPassword}
          onChange={(event) => changeField('confirmPassword', event.target.value)}
          onBlur={() => blurField('confirmPassword')}
          error={touched.confirmPassword ? errors.confirmPassword : undefined}
        />
        {offline && <p role="status">Сменить пароль можно после восстановления связи.</p>}
        <Button type="submit" disabled={offline || !canSubmit || pending}>
          {pending ? 'Сохраняем…' : 'Сменить пароль'}
        </Button>
        {serverError && (
          <p className={styles.status} role="alert">
            {serverError}
          </p>
        )}
        <div ref={noticeRef} role="status" aria-live="polite">
          {submitted && 'Пароль изменён'}
        </div>
      </form>
    </Card>
  )
}
