import styles from './Loader.module.scss'

type LoaderProps = {
  label: string
  fullScreen?: boolean
}

export function Loader({ label, fullScreen = false }: LoaderProps) {
  return (
    <div
      className={fullScreen ? styles.fullScreen : styles.loader}
      role="status"
      aria-label={label}
    />
  )
}
