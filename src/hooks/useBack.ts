import { useLocation, useNavigate } from 'react-router'

export function useBack(fallback: string) {
  const navigate = useNavigate()
  const { state } = useLocation()

  return () => {
    if (state?.canGoBack) void navigate(-1)
    else void navigate(fallback, { replace: true })
  }
}
