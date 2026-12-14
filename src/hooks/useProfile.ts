import { useEffect, useState } from 'react'
import { getProfile } from '@/api/profile'
import { apiErrorMessage } from '@/api/client'
import { isAdministrator } from '@/entities/profile'
import type { Profile } from '@/entities/profile'

type ProfileState = { profile: Profile | null; loading: boolean; error: string }

export function useProfile() {
  const [attempt, setAttempt] = useState(0)
  const [state, setState] = useState<ProfileState>({ profile: null, loading: true, error: '' })

  useEffect(() => {
    const controller = new AbortController()
    void getProfile(controller.signal).then(
      (profile) => {
        if (!controller.signal.aborted) setState({ profile, loading: false, error: '' })
      },
      (error: unknown) => {
        if (!controller.signal.aborted)
          setState({ profile: null, loading: false, error: apiErrorMessage(error) })
      },
    )
    return () => controller.abort()
  }, [attempt])

  function retry() {
    setState({ profile: null, loading: true, error: '' })
    setAttempt((value) => value + 1)
  }

  return { ...state, isAdmin: isAdministrator(state.profile), retry }
}
