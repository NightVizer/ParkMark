import { useEffect, useState } from 'react'

export function useDataFreshness(updatedAt: number) {
  const [now, setNow] = useState(Date.now)
  useEffect(() => {
    const timer = window.setInterval(() => setNow(Date.now()), 30_000)
    return () => window.clearInterval(timer)
  }, [])
  const minutes = Math.max(0, Math.floor((now - updatedAt) / 60_000))
  const plural = new Intl.PluralRules('ru').select(minutes)
  const unit = plural === 'one' ? 'минуту' : plural === 'few' ? 'минуты' : 'минут'
  return minutes === 0 ? 'Обновлено только что' : `Обновлено ${minutes} ${unit} назад`
}
