import { useEffect, useRef, useState } from 'react'
import type { FormEvent } from 'react'
import { useNavigate } from 'react-router'
import { login } from '@/api/accounts'
import { apiErrorMessage } from '@/api/client'

type LoginField = 'userId' | 'password'

export function useLoginForm() {
  const navigate = useNavigate()
  const [values, setValues] = useState({ userId: '', password: '' })
  const [touched, setTouched] = useState({ userId: false, password: false })
  const [pending, setPending] = useState(false)
  const [serverError, setServerError] = useState('')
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
    setServerError('')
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
    setPending(true)
    setServerError('')
    try {
      await login(values.userId.trim(), values.password, controller.signal)
      if (!controller.signal.aborted) {
        setValues({ userId: '', password: '' })
        void navigate('/profile')
      }
    } catch (error) {
      if (!controller.signal.aborted) setServerError(apiErrorMessage(error))
    } finally {
      activeRequest.current = null
      if (!controller.signal.aborted) setPending(false)
    }
  }

  return {
    values,
    touched,
    errors,
    canSubmit,
    pending,
    serverError,
    changeField,
    blurField,
    handleSubmit,
  }
}
