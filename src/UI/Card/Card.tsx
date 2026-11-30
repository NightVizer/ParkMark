import type { ComponentPropsWithoutRef } from 'react'
import styles from './Card.module.scss'

export function Card({ className = '', ...props }: ComponentPropsWithoutRef<'div'>) {
  return <div className={`${styles.card} ${className}`} {...props} />
}
