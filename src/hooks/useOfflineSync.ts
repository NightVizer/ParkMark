import { createContext, useContext, useEffect, useState } from 'react'
import { useLiveQuery } from 'dexie-react-hooks'
import { db, hasIndexedDB, pendingActions } from '@/storage/database'
import { flushActions } from '@/storage/pendingActions'
import { useNetworkStatus } from './useNetworkStatus'

function unavailable(userId: string) {
  return {
    userId,
    pending: [],
    issues: [],
    cached: undefined,
    cancellation: undefined,
    arrival: undefined,
    storageError: true,
  }
}

async function readLocal(userId: string) {
  try {
    return await db.transaction(
      'r',
      [
        db.pendingActions,
        db.syncResults,
        db.parkingCache,
        db.bookingCancellations,
        db.bookingArrivals,
      ],
      async () => ({
        userId,
        arrival: await db.bookingArrivals.get(userId),
        cancellation: await db.bookingCancellations.get(userId),
        pending: await pendingActions(userId),
        issues: await db.syncResults.where('userId').equals(userId).sortBy('sequence'),
        cached: (await db.parkingCache.get(userId))?.map,
        storageError: false,
      }),
    )
  } catch {
    return unavailable(userId)
  }
}

export function useOfflineSync(userId?: string, cacheOnly = false) {
  const offline = useNetworkStatus() || cacheOnly
  const saved = useLiveQuery(
    () => (userId && hasIndexedDB ? readLocal(userId) : undefined),
    [userId],
  )
  const local =
    userId && !hasIndexedDB ? unavailable(userId) : saved?.userId === userId ? saved : undefined
  const count =
    (local?.pending.length ?? 0) +
    Number(local?.cancellation?.status === 'pending') +
    Number(local?.arrival?.status === 'pending')
  const [failure, setFailure] = useState<string>()
  const [attempt, setAttempt] = useState(0)
  const retry = () => setAttempt((n) => n + 1)

  useEffect(() => {
    if (!userId || !count || offline) return
    let disposed = false
    let timeout: number
    async function send(owner: string) {
      try {
        await flushActions(owner)
        if (!disposed) setFailure(undefined)
      } catch {
        if (disposed) return
        setFailure(owner)
        timeout = window.setTimeout(() => void send(owner), 15000)
      }
    }
    void send(userId)
    return () => {
      disposed = true
      window.clearTimeout(timeout)
    }
  }, [userId, offline, count, attempt])

  return { offline, local, count, failed: count > 0 && failure === userId, retry }
}

export const OfflineContext = createContext<ReturnType<typeof useOfflineSync> | null>(null)

export function useOfflineParking() {
  const state = useContext(OfflineContext)
  if (!state) throw new Error('OfflineContext is missing')
  return state
}
