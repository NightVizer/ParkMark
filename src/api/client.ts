import { setUnavailable } from './network'

export class ApiError extends Error {
  readonly status: number
  readonly code: string
  readonly alternativeAddress?: string
  constructor(status: number, code: string, alternativeAddress?: string) {
    super(code)
    this.name = 'ApiError'
    this.status = status
    this.code = code
    this.alternativeAddress = alternativeAddress
  }
}

export async function request(
  path: string,
  body: unknown,
  options: { method?: string; accessToken?: string; signal?: AbortSignal } = {},
): Promise<unknown> {
  const baseUrl = (import.meta.env.VITE_API_URL || '/api/v1').replace(/\/$/, '')
  const timeout = AbortSignal.timeout(15000)
  const response = await fetch(`${baseUrl}${path}`, {
    method: options.method ?? 'POST',
    headers: {
      'Content-Type': 'application/json',
      ...(options.accessToken ? { Authorization: `Bearer ${options.accessToken}` } : {}),
    },
    body: JSON.stringify(body),
    signal: options.signal ? AbortSignal.any([options.signal, timeout]) : timeout,
  }).catch((error: unknown) => {
    if (!options.signal?.aborted || options.signal.reason?.name === 'TimeoutError')
      setUnavailable(true)
    throw error
  })
  setUnavailable(false)
  if (response.status === 204) return
  const data: unknown = await response.json().catch(() => null)
  if (!response.ok) {
    const code =
      data && typeof data === 'object' && 'code' in data && typeof data.code === 'string'
        ? data.code
        : 'unknown_error'
    const address =
      data &&
      typeof data === 'object' &&
      'alternativeAddress' in data &&
      typeof data.alternativeAddress === 'string'
        ? data.alternativeAddress.trim()
        : undefined
    throw new ApiError(response.status, code, address)
  }
  return data
}

export function apiErrorMessage(error: unknown): string {
  if (!(error instanceof ApiError))
    return 'Не удалось связаться с сервером. Проверьте соединение и попробуйте ещё раз.'
  if (error.status === 501) return 'Эта операция пока не реализована на сервере.'
  if (error.status >= 500) return 'Ошибка сервера. Попробуйте позже.'
  if (error.status === 429) return 'Слишком много попыток. Повторите позже.'
  if (error.code === 'wrong_current_password') return 'Неверный текущий пароль'
  if (error.code === 'invalid_credentials') return 'Неверный ID или пароль'
  if (error.status === 401) return 'Сессия завершена. Войдите снова.'
  if (error.status === 403) return 'Нет разрешения на выполнение операции.'
  if (error.status === 400) return 'Сервер отклонил данные. Проверьте введённые значения.'
  if (error.code === 'invalid_response')
    return 'Сервер вернул неожиданный ответ. Войдите снова перед повторной попыткой.'
  return 'Не удалось выполнить операцию. Попробуйте позже.'
}
