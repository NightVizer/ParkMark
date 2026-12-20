import { useEffect, useRef, useState } from 'react'
import type { FormEvent } from 'react'
import { useMutation } from '@tanstack/react-query'
import { isOffline } from '@/api/network'
import { changePassword } from '@/api/accounts'
import { ApiError, apiErrorMessage } from '@/api/client'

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
  const mutation = useMutation({
    mutationFn: (input: { currentPassword: string; newPassword: string; signal: AbortSignal }) =>
      changePassword(input.currentPassword, input.newPassword, input.signal),
  })
  const wrongPassword =
    mutation.error instanceof ApiError && mutation.error.code === 'wrong_current_password'
  const passwordError = wrongPassword ? 'Неверный текущий пароль' : ''
  const activeRequest = useRef<AbortController | null>(null)
  useEffect(() => () => activeRequest.current?.abort(), [])

  const errors = {
    currentPassword: values.currentPassword ? passwordError : 'Введите текущий пароль',
    newPassword: values.newPassword ? '' : 'Введите новый пароль',
    confirmPassword: !values.confirmPassword
      ? 'Повторите новый пароль'
      : values.newPassword !== values.confirmPassword
        ? 'Пароли не совпадают'
        : '',
  }
  const canSubmit = Object.values(errors).every((error) => !error)

  function changeField(field: PasswordField, value: string) {
    if (activeRequest.current) return
    setValues((previous) => ({ ...previous, [field]: value }))
    mutation.reset()
  }

  function blurField(field: PasswordField) {
    setTouched((previous) => ({ ...previous, [field]: true }))
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (isOffline()) return
    if (activeRequest.current) return
    setTouched({ currentPassword: true, newPassword: true, confirmPassword: true })
    if (!canSubmit) {
      const firstInvalid = (Object.keys(errors) as PasswordField[]).find((field) => errors[field])
      if (firstInvalid) {
        const input = event.currentTarget.elements.namedItem(firstInvalid)
        if (input instanceof HTMLInputElement) input.focus()
      }
      return
    }
    const controller = new AbortController()
    activeRequest.current = controller
    try {
      await mutation.mutateAsync({
        currentPassword: values.currentPassword,
        newPassword: values.newPassword,
        signal: controller.signal,
      })
      if (controller.signal.aborted) return
      setValues({ currentPassword: '', newPassword: '', confirmPassword: '' })
      setTouched({ currentPassword: false, newPassword: false, confirmPassword: false })
    } catch {
      // Ошибки поля и формы вычисляются из mutation.error
    } finally {
      activeRequest.current = null
    }
  }

  return {
    values,
    errors,
    touched,
    canSubmit,
    submitted: mutation.isSuccess,
    clearNotice: mutation.reset,
    pending: mutation.isPending,
    serverError: mutation.isError && !wrongPassword ? apiErrorMessage(mutation.error) : '',
    changeField,
    blurField,
    handleSubmit,
  }
}
