import { useEffect, useState } from 'react'
import { useOutletContext } from 'react-router'
import { useInfiniteQuery, useQuery } from '@tanstack/react-query'
import { getHistoryEvent, searchHistory } from '@/api/history'
import { getParkingFloors } from '@/api/parking'
import { historyPeriod, type HistoryFiltersValue } from '@/entities/history'

export function useHistoryList() {
  const { filters, setFilters } = useOutletContext<{
    filters: HistoryFiltersValue
    setFilters: (filters: HistoryFiltersValue) => void
  }>()
  const input = filters.search.trim()
  const [search, setSearch] = useState(input)
  useEffect(() => {
    const timer = setTimeout(() => setSearch(input), 300)
    return () => clearTimeout(timer)
  }, [input])

  const period = historyPeriod(filters)
  const criteria = { ...period, floorId: filters.floorId || undefined, search: search || undefined }
  const waiting = input !== search
  const query = useInfiniteQuery({
    queryKey: ['history', 'list', criteria],
    initialPageParam: null as string | null,
    queryFn: ({ pageParam, signal }) => searchHistory(criteria, pageParam, signal),
    getNextPageParam: (page, _, __, cursors) =>
      cursors.includes(page.nextCursor) ? undefined : page.nextCursor,
    enabled: !!period && !waiting,
  })
  return { filters, setFilters, query, waiting, valid: !!period }
}

export function useHistoryFloors() {
  return useQuery({
    queryKey: ['parking', 'floors'],
    queryFn: ({ signal }) => getParkingFloors(signal),
    staleTime: 5 * 60_000,
  })
}

export function useHistoryEvent(id: string) {
  return useQuery({
    queryKey: ['history', 'event', id],
    queryFn: ({ signal }) => getHistoryEvent(id, signal),
  })
}
