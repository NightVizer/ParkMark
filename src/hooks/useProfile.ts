import { useSyncExternalStore } from 'react'
import { useQuery } from '@tanstack/react-query'
import { getProfile } from '@/api/profile'
import { apiErrorMessage } from '@/api/client'
import { getSession, subscribeSession } from '@/api/session'
import { useNetworkStatus } from './useNetworkStatus'
import { isAdministrator } from '@/entities/profile'

export function useProfile() {
  const session = useSyncExternalStore(subscribeSession, getSession, getSession)
  const offline = useNetworkStatus()
  const query = useQuery({
    queryKey: ['profile'],
    queryFn: ({ signal }) => getProfile(signal),
    enabled: Boolean(session),
    gcTime: Infinity,
  })
  const profile = session && (!query.isError || offline) ? (query.data ?? null) : null

  return {
    profile,
    loading: Boolean(session) && query.isPending,
    error: query.isError && !profile ? apiErrorMessage(query.error) : '',
    isAdmin: isAdministrator(profile),
    retry: () => {
      if (session) void query.refetch()
    },
  }
}
