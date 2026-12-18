import { useEffect, useState } from 'react'
import { useInfiniteQuery } from '@tanstack/react-query'
import { searchEmployees } from '@/api/parking'

export function useEmployeeSearch(input: string, enabled: boolean) {
  const [search, setSearch] = useState('')
  const value = input.trim()
  useEffect(() => {
    const timer = window.setTimeout(() => setSearch(value), 300)
    return () => window.clearTimeout(timer)
  }, [value])

  const waiting = search !== value
  const query = useInfiniteQuery({
    queryKey: ['admin', 'employees', search],
    initialPageParam: null as string | null,
    queryFn: ({ pageParam, signal }) => searchEmployees(search, pageParam, signal),
    getNextPageParam: (page, _, __, cursors) =>
      cursors.includes(page.nextCursor) ? undefined : page.nextCursor,
    enabled: enabled && !waiting,
  })
  return {
    query,
    loading: waiting || query.isPending,
    items: waiting ? [] : (query.data?.pages.flatMap((page) => page.items) ?? []),
  }
}
