import { useNavigate } from 'react-router'
import styles from './PageHeader.module.scss'

type PageHeaderProps = {
  title: string
  backTo: string
}

export function PageHeader({ title, backTo }: PageHeaderProps) {
  const navigate = useNavigate()

  return (
    <header className={styles.header}>
      <button
        className={styles.back}
        type="button"
        onClick={() => void navigate(backTo, { replace: true })}
        aria-label="Назад"
      >
        <span aria-hidden="true">←</span>
      </button>
      <h1 className={styles.title}>{title}</h1>
    </header>
  )
}
