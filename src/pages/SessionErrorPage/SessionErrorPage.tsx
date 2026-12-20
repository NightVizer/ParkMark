import { Button } from '@/UI/Button/Button'
import { Card } from '@/UI/Card/Card'
import { Logo } from '@/UI/Logo/Logo'
import { ConnectionIllustration } from './ConnectionIllustration'
import styles from './SessionErrorPage.module.scss'
import { useState } from 'react'

type SessionErrorPageProps = {
  onRetry: () => Promise<unknown>
} & ({ onLogin: () => void; onHome?: never } | { onHome: () => void; onLogin?: never })

export function SessionErrorPage({ onRetry, onLogin, onHome }: SessionErrorPageProps) {
  const [retrying, setRetrying] = useState(false)
  const [attempts, setAttempts] = useState(0)

  async function retry() {
    setRetrying(true)
    try {
      await onRetry()
      setAttempts((n) => n + 1)
    } finally {
      setRetrying(false)
    }
  }
  return (
    <main className={styles.page}>
      <div className={styles.content}>
        <div className={styles.brand}>
          <Logo />
          ParkMark
        </div>
        <Card className={styles.card}>
          <ConnectionIllustration />
          <div role="alert">
            <h1>{onHome ? 'Раздел недоступен без интернета' : 'Не удалось восстановить сессию'}</h1>
            <p key={attempts}>
              {attempts > 0
                ? 'Связь пока не восстановлена. Попробуйте ещё раз позже.'
                : 'Проверьте подключение к интернету и попробуйте ещё раз.'}
            </p>
          </div>
          <div className={styles.actions}>
            <Button onClick={retry} disabled={retrying}>
              <svg
                width="20"
                height="20"
                viewBox="0 0 24 24"
                fill="none"
                stroke="currentColor"
                strokeWidth="2"
                strokeLinecap="round"
                strokeLinejoin="round"
                aria-hidden="true"
              >
                <path d="M20 5v5h-5M20 10a8 8 0 1 0-.5 5" />
              </svg>
              {retrying ? 'Проверяем связь…' : 'Повторить'}
            </Button>
            <Button variant="secondary" onClick={onHome ?? onLogin}>
              {onHome ? 'На главный экран' : 'Войти заново'}
            </Button>
          </div>
        </Card>
      </div>
    </main>
  )
}
