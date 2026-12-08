import type { ComponentPropsWithoutRef } from 'react'

import styles from './Button.module.scss'

type ButtonProps = ComponentPropsWithoutRef<'button'> & {
  variant?: 'primary' | 'secondary' | 'danger'
}

export function Button({
  className = '',
  type = 'button',
  variant = 'primary',
  ...props
}: ButtonProps) {
  return (
    <button className={`${styles.button} ${styles[variant]} ${className}`} type={type} {...props} />
  )
}
