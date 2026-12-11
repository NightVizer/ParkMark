import type { ComponentPropsWithoutRef } from 'react'
import styles from './Select.module.scss'

type SelectProps = ComponentPropsWithoutRef<'select'> & { label: string; hideLabel?: boolean }

export function Select({
  label,
  hideLabel = false,
  className = '',
  children,
  ...props
}: SelectProps) {
  return (
    <label className={styles.field}>
      <span className={hideLabel ? styles.hidden : styles.label}>{label}</span>
      <select className={`${styles.select} ${className}`} {...props}>
        {children}
      </select>
    </label>
  )
}
