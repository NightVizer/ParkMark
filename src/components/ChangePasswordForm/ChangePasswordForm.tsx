import { Button } from '@/UI/Button/Button'
import { Card } from '@/UI/Card/Card'
import { TextField } from '@/UI/TextField/TextField'
import { useChangePasswordForm } from '@/hooks/useChangePasswordForm'
import styles from './ChangePasswordForm.module.scss'

export function ChangePasswordForm() {
  const { values, errors, touched, canSubmit, changeField, blurField, handleSubmit } =
    useChangePasswordForm()

  return (
    <Card>
      <form className={styles.form} aria-label="Смена пароля" onSubmit={handleSubmit} noValidate>
        <TextField
          label="Текущий пароль"
          name="currentPassword"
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
          type="password"
          placeholder="Повторите новый пароль"
          autoComplete="new-password"
          required
          value={values.confirmPassword}
          onChange={(event) => changeField('confirmPassword', event.target.value)}
          onBlur={() => blurField('confirmPassword')}
          error={touched.confirmPassword ? errors.confirmPassword : undefined}
        />
        <Button type="submit" disabled={!canSubmit}>
          Сменить пароль
        </Button>
      </form>
    </Card>
  )
}
