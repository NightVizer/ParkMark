import { Link } from 'react-router'
import { useUnreadCount } from '@/hooks/useNotifications'
import bell from '@/UI/assets/parking/bell.svg'
import profile from '@/UI/assets/parking/profile.svg'
import logo from '@/UI/assets/parking/logo.svg'
import letter from '@/UI/assets/parking/logo-letter.svg'
import styles from './ParkingHeader.module.scss'

export function ParkingHeader() {
  const { data: count } = useUnreadCount()
  const hasUnread = (count ?? 0) > 0
  return (
    <header className={styles.header}>
      <span className={styles.logo} role="img" aria-label="Т-Банк">
        <img src={logo} alt="" />
        <img className={styles.letter} src={letter} alt="" />
      </span>
      <h1>ParkMark</h1>
      <nav aria-label="Личный кабинет">
        <Link
          to="/notifications"
          state={{ canGoBack: true }}
          className={styles.link}
          aria-label={hasUnread ? `Уведомления, непрочитанных: ${count}` : 'Уведомления'}
        >
          <img src={bell} alt="" />
          {hasUnread && <span className={styles.badge} />}
        </Link>
        <Link
          to="/profile"
          state={{ canGoBack: true }}
          className={styles.link}
          aria-label="Профиль"
        >
          <img src={profile} alt="" />
        </Link>
      </nav>
    </header>
  )
}
