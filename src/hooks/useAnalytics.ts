import { useQuery } from '@tanstack/react-query'
import { getBookingStats, getOccupancy } from '@/api/analytics'
import type { AnalyticsRange } from '@/entities/analytics'

export function useAnalytics(range: AnalyticsRange, current: boolean) {
  const options = {
    staleTime: 60_000,
    refetchInterval: current ? 5 * 60_000 : false,
  } as const
  const requests = useQuery({
    ...options,
    queryKey: ['analytics', 'requests', range],
    queryFn: ({ signal }) => getBookingStats(range, signal),
  })
  const occupancy = useQuery({
    ...options,
    queryKey: ['analytics', 'occupancy', range],
    queryFn: ({ signal }) => getOccupancy(range, signal),
  })
  return { requests, occupancy }
}
