import { useState } from 'react'
import type { FormEvent } from 'react'

type PasswordField = 'currentPassword' | 'newPassword' | 'confirmPassword'

export function useChangePasswordForm() {
  const [values, setValues] = useState({
    currentPassword: '',
    newPassword: '',
    confirmPassword: '',
  })
  const [touched, setTouched] = useState({
    currentPassword: false,
    newPassword: false,
    confirmPassword: false,
  })
  const [submitted, setSubmitted] = useState(false)

  const errors = {
    currentPassword: values.currentPassword ? '' : 'Введите текущий пароль',
    newPassword: values.newPassword ? '' : 'Введите новый пароль',
    confirmPassword: !values.confirmPassword
      ? 'Повторите новый пароль'
      : values.newPassword !== values.confirmPassword
        ? 'Пароли не совпадают'
        : '',
  }
  const canSubmit = Object.values(errors).every((error) => !error)

  function changeField(field: PasswordField, value: string) {
    setValues((previous) => ({ ...previous, [field]: value }))
    setSubmitted(false)
  }

  function blurField(field: PasswordField) {
    setTouched((previous) => ({ ...previous, [field]: true }))
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setTouched({ currentPassword: true, newPassword: true, confirmPassword: true })
    if (!canSubmit) {
      const firstInvalid = (Object.keys(errors) as PasswordField[]).find((field) => errors[field])
      if (firstInvalid) {
        const input = event.currentTarget.elements.namedItem(firstInvalid)
        if (input instanceof HTMLInputElement) input.focus()
      }
      return
    }
    setSubmitted(true)
  }

  return { values, errors, touched, canSubmit, submitted, changeField, blurField, handleSubmit }
}
