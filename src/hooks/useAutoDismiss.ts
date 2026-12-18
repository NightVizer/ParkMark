import { useEffect, useEffectEvent, useRef } from 'react'

const NOTICE_DURATION_MS = 7_000
const FADE_DURATION_MS = 400

export function useAutoDismiss(trigger: unknown, onDismiss: () => void) {
  const noticeRef = useRef<HTMLDivElement>(null)
  const dismiss = useEffectEvent(onDismiss)

  useEffect(() => {
    if (!trigger) return
    const reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches
    const fade = reduceMotion
      ? undefined
      : noticeRef.current?.animate([{ opacity: 1 }, { opacity: 0 }], {
          delay: NOTICE_DURATION_MS - FADE_DURATION_MS,
          duration: FADE_DURATION_MS,
          easing: 'ease-in-out',
          fill: 'forwards',
        })
    const timer = window.setTimeout(() => dismiss(), NOTICE_DURATION_MS)
    return () => {
      window.clearTimeout(timer)
      fade?.cancel()
    }
  }, [trigger])

  return noticeRef
}
