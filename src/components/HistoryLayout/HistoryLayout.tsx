import { useState } from 'react'
import { Outlet } from 'react-router'
import { defaultFilters } from '@/entities/history'
import styles from './HistoryLayout.module.scss'

export function HistoryLayout() {
  const [filters, setFilters] = useState(defaultFilters)
  return (
    <main className={styles.page}>
      <Outlet context={{ filters, setFilters }} />
    </main>
  )
}
