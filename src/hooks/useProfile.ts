import { useSyncExternalStore } from 'react'
import { useQuery } from '@tanstack/react-query'
import { getProfile } from '@/api/profile'
import { apiErrorMessage } from '@/api/client'
import { getActiveSession, subscribeSession } from '@/api/session'
import { isAdministrator } from '@/entities/profile'

export function useProfile() {
  const session = useSyncExternalStore(subscribeSession, getActiveSession, getActiveSession)
  const query = useQuery({
    queryKey: ['profile'],
    queryFn: ({ signal }) => getProfile(signal),
    enabled: Boolean(session),
  })
  const profile = session && !query.isError ? (query.data ?? null) : null

  return {
    profile,
    loading: Boolean(session) && query.isPending,
    error: query.isError ? apiErrorMessage(query.error) : '',
    isAdmin: isAdministrator(profile),
    retry: () => {
      if (session) void query.refetch()
    },
  }
}
