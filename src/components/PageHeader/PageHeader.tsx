import styles from './PageHeader.module.scss'

type PageHeaderProps = {
  title: string
  onBack: () => void
}

export function PageHeader({ title, onBack }: PageHeaderProps) {
  return (
    <header className={styles.header}>
      <button className={styles.back} type="button" onClick={onBack} aria-label="Назад">
        <span aria-hidden="true">←</span>
      </button>
      <h1 className={styles.title}>{title}</h1>
    </header>
  )
}
