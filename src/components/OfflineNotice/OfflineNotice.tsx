import { useOfflineParking } from '@/hooks/useOfflineSync'
import styles from './OfflineNotice.module.scss'

export function OfflineNotice() {
  const { offline, count, failed, retry, local } = useOfflineParking()
  if (!offline && !count && !local?.storageError) return null
  return (
    <div className={styles.notice} role="status">
      {offline && <strong>Нет связи с сервером</strong>}
      {offline && <span>Показана последняя сохранённая карта.</span>}
      {local?.storageError && (
        <span>Хранилище недоступно. Без связи нельзя сохранить отметки и отменить бронь.</span>
      )}
      {count > 0 && (
        <span>
          {offline || failed ? 'Ожидают синхронизации' : 'Синхронизация'} · {count}
        </span>
      )}
      {!offline && failed && (
        <button className={styles.retry} onClick={retry}>
          Повторить отправку
        </button>
      )}
    </div>
  )
}
