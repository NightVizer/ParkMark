import { useEffect, useRef, useState } from 'react'
import type { FormEvent } from 'react'
import { useNavigate } from 'react-router'
import { useMutation } from '@tanstack/react-query'
import { login } from '@/api/accounts'
import { apiErrorMessage } from '@/api/client'

type LoginField = 'userId' | 'password'

export function useLoginForm() {
  const navigate = useNavigate()
  const [values, setValues] = useState({ userId: '', password: '' })
  const [touched, setTouched] = useState({ userId: false, password: false })
  const mutation = useMutation({
    mutationFn: (input: { login: string; password: string; signal: AbortSignal }) =>
      login(input.login, input.password, input.signal),
  })
  const activeRequest = useRef<AbortController | null>(null)
  useEffect(() => () => activeRequest.current?.abort(), [])

  const errors = {
    userId: values.userId.trim() ? '' : 'Введите ID',
    password: values.password.length ? '' : 'Введите пароль',
  }
  const canSubmit = !errors.userId && !errors.password

  function changeField(field: LoginField, value: string) {
    if (activeRequest.current) return
    setValues((previous) => ({ ...previous, [field]: value }))
    mutation.reset()
  }

  function blurField(field: LoginField) {
    setTouched((previous) => ({ ...previous, [field]: true }))
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (activeRequest.current) return
    setTouched({ userId: true, password: true })
    if (!canSubmit) return
    const controller = new AbortController()
    activeRequest.current = controller
    try {
      await mutation.mutateAsync({
        login: values.userId.trim(),
        password: values.password,
        signal: controller.signal,
      })
      if (!controller.signal.aborted) {
        setValues({ userId: '', password: '' })
        void navigate('/profile')
      }
    } catch {
    } finally {
      activeRequest.current = null
    }
  }

  return {
    values,
    touched,
    errors,
    canSubmit,
    pending: mutation.isPending,
    serverError: mutation.isError ? apiErrorMessage(mutation.error) : '',
    changeField,
    blurField,
    handleSubmit,
  }
}
