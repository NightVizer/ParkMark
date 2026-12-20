import activeCar from '@/UI/assets/car-active.svg'
import leftCar from '@/UI/assets/car-left.svg'
import rightCar from '@/UI/assets/car-right.svg'
import styles from './SessionErrorPage.module.scss'

export function ConnectionIllustration() {
  return (
    <svg className={styles.illustration} viewBox="0 0 264 136" aria-hidden="true">
      <g fill="none" stroke="#e1e4e8" strokeWidth="2.5" strokeLinecap="round">
        <path d="M15 21h234M94 21v90m76-90v90" />
        <path d="M19 125h226" strokeDasharray="14 13" />
      </g>
      <image href={leftCar} width="72" height="35" transform="translate(39 102) rotate(-90)" />
      <image href={rightCar} width="72" height="35" transform="translate(190 102) rotate(-90)" />
      <image href={activeCar} width="82" height="40" transform="translate(112 107) rotate(-90)" />
      <g transform="translate(169 28)">
        <circle r="24" fill="var(--color-text)" stroke="white" strokeWidth="4" />
        <g fill="none" stroke="white" strokeWidth="2.2" strokeLinecap="round">
          <path d="M-12 -5q12-10 24 0M-8 0q8-7 16 0M-4 5q4-4 8 0M0 10v-.3" />
          <path d="M-10-10 10 10" stroke="var(--color-text)" strokeWidth="6" />
          <path d="M-10-10 10 10" />
        </g>
      </g>
    </svg>
  )
}
