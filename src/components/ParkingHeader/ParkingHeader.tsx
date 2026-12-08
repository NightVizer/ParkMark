import { Link } from 'react-router'
import bell from '@/UI/assets/parking/bell.svg'
import profile from '@/UI/assets/parking/profile.svg'
import logo from '@/UI/assets/parking/logo.svg'
import letter from '@/UI/assets/parking/logo-letter.svg'
import styles from './ParkingHeader.module.scss'

export function ParkingHeader({ hasUnread = false }: { hasUnread?: boolean }) {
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
          className={styles.link}
          aria-label={hasUnread ? 'Уведомления, есть непрочитанные' : 'Уведомления'}
        >
          <img src={bell} alt="" />
          {hasUnread && <span className={styles.badge} />}
        </Link>
        <Link to="/profile" className={styles.link} aria-label="Профиль">
          <img src={profile} alt="" />
        </Link>
      </nav>
    </header>
  )
}
